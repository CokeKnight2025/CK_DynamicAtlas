using CK.Helper;
using CK.SAS;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;
namespace CK.DynamicAtlas.Runtime
{
    public class AtlasLoadContext
    {
        public string atlasName;
        public string spriteName;
        public int Width;
        public int Height;
        public int Padding;
        public Action<Texture2D> callBack;
    }

    public class AtlasManifest
    {
        public long TotalSizeBytes;
        public Dictionary<string, AtlasDataLoader.SpriteInfo> Sprites = new Dictionary<string, AtlasDataLoader.SpriteInfo>();
    }

    public class AtlasDataLoader
    {
        private AsyncPaddedStreamer _ioStreamer;
        private ResidentBytesStreamer _residentStreamer;
        private Dictionary<string, AtlasManifest> _manifestCache = new Dictionary<string, AtlasManifest>();

        // R-02 修复：Init 时由 AtlasManager 传入的不可变快照；
        // 为 null 时回退 DynamicAtlasConfig.Default（仅兼容旧构造，正常路径不会走到）。
        private DynamicAtlasConfig _cfgSnapshot;
        private DynamicAtlasConfig Cfg => _cfgSnapshot != null ? _cfgSnapshot : DynamicAtlasConfig.Default;

        // 常驻内存阈值：优先读 Init 快照，而不是每次现读 Default（R-02）
        private long ResidentThresholdBytes => Cfg.residentThresholdBytes;

        private Dictionary<int, Stack<Texture2D>> _containerPools = new Dictionary<int, Stack<Texture2D>>();
        private HashSet<Texture2D> _poolOwnership = new HashSet<Texture2D>();

        public struct SpriteInfo
        {
            public int Width;
            public int Height;
            public long Offset;
            public int Length;
        }

        public AtlasDataLoader(AsyncPaddedStreamer ioStreamer, ResidentBytesStreamer residentStreamer)
            : this(ioStreamer, residentStreamer, null)
        {
        }

        public AtlasDataLoader(AsyncPaddedStreamer ioStreamer, ResidentBytesStreamer residentStreamer, DynamicAtlasConfig cfgSnapshot)
        {
            _ioStreamer = ioStreamer;
            _residentStreamer = residentStreamer;
            _cfgSnapshot = cfgSnapshot;
        }

        private AtlasManifest GetOrLoadManifest(string atlasName)
        {
            if (_manifestCache.TryGetValue(atlasName, out var manifest)) return manifest;

            // R-02 修复：读 Init 快照，不再现读 Default
            var cfg = Cfg;
            string txtRelativePath = $"{cfg.atlasBaseDirectory}/{atlasName}.txt";

            manifest = new AtlasManifest();
            string[] lines = StreamingAssetFile.ReadAllLines(txtRelativePath);

            long currentOffset = 0;
            long totalSize = 0;
            int paddingBlocks = cfg.padding / 4;
            const int BYTES_PER_BLOCK = 16;
            const int BLOCK_SIZE = 4;

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split(',');
                if (parts.Length < 3) continue;

                string sName = parts[0];
                if (int.TryParse(parts[1], out int w) && int.TryParse(parts[2], out int h))
                {
                    int len = 0;
                    if (cfg.useLZ4Compression && parts.Length >= 4 && int.TryParse(parts[3], out int compressedLen))
                    {
                        len = compressedLen;
                    }
                    else
                    {
                        int bw = (w + BLOCK_SIZE - 1) / BLOCK_SIZE + 2 * paddingBlocks;
                        int bh = (h + BLOCK_SIZE - 1) / BLOCK_SIZE + 2 * paddingBlocks;
                        len = bw * bh * BYTES_PER_BLOCK;
                    }

                    manifest.Sprites[sName] = new SpriteInfo
                    {
                        Width = w,
                        Height = h,
                        Offset = currentOffset,
                        Length = len
                    };
                    currentOffset += len;
                    totalSize += len;
                }
            }

            manifest.TotalSizeBytes = totalSize;
            _manifestCache[atlasName] = manifest;
            return manifest;
        }

        public bool GetSpriteInfo(string atlasName, string spriteName, out SpriteInfo info)
        {
            info = default;
            var manifest = GetOrLoadManifest(atlasName);
            return manifest != null && manifest.Sprites.TryGetValue(spriteName, out info);
        }

        private Texture2D GetContainerFromPool(int size, TextureFormat format)
        {
            if (!_containerPools.TryGetValue(size, out var pool))
            {
                pool = new Stack<Texture2D>();
                _containerPools[size] = pool;
            }

            Texture2D tex = pool.Count > 0 ? pool.Pop() : new Texture2D(size, size, format, false);
            _poolOwnership.Add(tex);
            return tex;
        }

        public void Load(List<AtlasLoadContext> contexts, Action onComplete)
        {
            if (contexts == null || contexts.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            var cfg = Cfg;
            string atlasRelativeDir = cfg.atlasBaseDirectory;
            TextureFormat texFormat = cfg.GetPlatformTextureFormat();

            var ioRequests = new List<AsyncPaddedStreamer.IORequest>();
            var residentRequests = new List<AsyncPaddedStreamer.IORequest>();

            var reqIdToContext = new Dictionary<int, AtlasLoadContext>();
            int reqIdCounter = 0;
            int pixelPadding = (cfg.padding / 4) * 4;

            var groups = contexts.GroupBy(c => c.atlasName);

            foreach (var group in groups)
            {
                string atlasName = group.Key;
                string dataRelativePath = $"{atlasRelativeDir}/{atlasName}";

                var manifest = GetOrLoadManifest(atlasName);
                if (manifest == null) continue;

                bool isResident = manifest.TotalSizeBytes <= ResidentThresholdBytes;

                foreach (var ctx in group)
                {
                    if (manifest.Sprites.TryGetValue(ctx.spriteName, out var info))
                    {
                        ctx.Width = info.Width;
                        ctx.Height = info.Height;

                        var req = new AsyncPaddedStreamer.IORequest
                        {
                            Id = reqIdCounter,
                            FilePath = dataRelativePath,
                            Offset = (int)info.Offset,
                            CompressedSize = info.Length,
                            Width = info.Width + pixelPadding * 2,
                            Height = info.Height + pixelPadding * 2,
                            TotalFileSize = manifest.TotalSizeBytes
                        };

                        if (isResident) residentRequests.Add(req);
                        else ioRequests.Add(req);

                        reqIdToContext[reqIdCounter] = ctx;
                        reqIdCounter++;
                    }
                }
            }

            int pendingBatches = 0;
            Action checkAllComplete = () =>
            {
                pendingBatches--;
                if (pendingBatches <= 0) onComplete?.Invoke();
            };

            Action<int, int, NativeArray<byte>> sharedCallback = (id, containerSize, paddedData) =>
            {
                Texture2D container = null;
                AtlasLoadContext ctx = null;
                reqIdToContext.TryGetValue(id, out ctx);

                try
                {
                    if (ctx != null && paddedData.IsCreated)
                    {
                        container = GetContainerFromPool(containerSize, texFormat);
                        if (container != null)
                        {
                            container.LoadRawTextureData(paddedData);
                            container.Apply(false, false);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[AtlasDataLoader] Texture upload error for ID {id}: {ex}");
                    container = null;
                }
                finally
                {
                    if (paddedData.IsCreated)
                    {
                        paddedData.Dispose();
                    }

                    if (ctx != null)
                    {
                        try
                        {
                            ctx.callBack?.Invoke(container);
                        }
                        catch (Exception cbEx)
                        {
                            Debug.LogError($"[AtlasDataLoader] Upstream callback error: {cbEx}");
                        }
                    }
                }
            };

            if (ioRequests.Count > 0)
            {
                pendingBatches++;
                _ioStreamer.ProcessBatch(ioRequests, sharedCallback, checkAllComplete);
            }

            if (residentRequests.Count > 0)
            {
                pendingBatches++;
                _residentStreamer.ProcessBatch(residentRequests, sharedCallback, checkAllComplete);
            }

            if (pendingBatches == 0) onComplete?.Invoke();
        }

        public void UnloadContainer(Texture2D container)
        {
            if (container == null) return;

            if (_poolOwnership.Contains(container))
            {
                int sizeKey = container.width;
                if (!_containerPools.TryGetValue(sizeKey, out var pool))
                {
                    pool = new Stack<Texture2D>();
                    _containerPools[sizeKey] = pool;
                }
                pool.Push(container);
            }
            else
            {
                UnityEngine.Object.Destroy(container);
            }
        }
    }
}