using CK.DynamicAtlas.Runtime.Streaming;
using CK.Helper;
using System;
using System.Collections.Generic;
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

    public class AtlasDataLoader : System.IDisposable
    {
        private AsyncPaddedStreamer _ioStreamer;
        private ResidentBytesStreamer _residentStreamer;
        private Dictionary<string, AtlasManifest> _manifestCache = new Dictionary<string, AtlasManifest>();

        private DynamicAtlasConfig _config;
        private Dictionary<int, Stack<Texture2D>> _containerPools = new Dictionary<int, Stack<Texture2D>>();
        private HashSet<Texture2D> _poolOwnership = new HashSet<Texture2D>();
        private long _pooledTextureBytes;

        public struct SpriteInfo
        {
            public int Width;
            public int Height;
            public long Offset;
            public int Length;
        }

        public AtlasDataLoader(DynamicAtlasConfig config, AsyncPaddedStreamer ioStreamer, ResidentBytesStreamer residentStreamer)
        {
            _config = config;
            _ioStreamer = ioStreamer;
            _residentStreamer = residentStreamer;

            if (config.memory.prewarmTexturePools)
            {
                PrewarmTexturePools(config.GetPlatformTextureFormat());
            }
        }

        private AtlasManifest GetOrLoadManifest(string atlasName)
        {
            if (_manifestCache.TryGetValue(atlasName, out var manifest)) return manifest;

            string txtRelativePath = $"{_config.streaming.atlasBaseDirectory}/{atlasName}.txt";

            manifest = new AtlasManifest();
            string[] lines = StreamingAssetFile.ReadAllLines(txtRelativePath);

            // 文件缺失时 ReadAllLines 返回空数组，manifest.Sprites 为空，后续查找会静默失败。
            // 在这里给出一次性显式警告，帮助用户定位问题。
            if (lines == null || lines.Length == 0)
            {
                Debug.LogWarning($"[AtlasDataLoader] Atlas manifest not found or empty: '{txtRelativePath}'. " +
                    $"All sprites in atlas '{atlasName}' will fail to load. " +
                    $"Please run 'Tools/CK/DynamicAtlas/Compress Atlas Data' to generate the data files.");
            }

            long currentOffset = 0;
            long totalSize = 0;
            int paddingBlocks = _config.core.paddingPixels / 4;
            int BYTES_PER_BLOCK = _config.core.bytesPerBlock;
            int BLOCK_SIZE = _config.core.blockSize;

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (TryParseManifestLine(line, out string sName, out int w, out int h, out int compressedLen))
                {
                    int len = 0;
                    if (_config.streaming.useLZ4Compression && compressedLen > 0)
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

        internal static bool TryParseManifestLine(string line, out string spriteName, out int width, out int height, out int compressedLength)
        {
            spriteName = null;
            width = 0;
            height = 0;
            compressedLength = 0;

            int firstComma = line.IndexOf(',');
            if (firstComma <= 0) return false;

            int secondComma = line.IndexOf(',', firstComma + 1);
            if (secondComma <= firstComma + 1) return false;

            int thirdComma = line.IndexOf(',', secondComma + 1);
            int heightEnd = thirdComma < 0 ? line.Length : thirdComma;
            if (heightEnd <= secondComma + 1) return false;

            if (!TryParsePositiveInt(line, firstComma + 1, secondComma, out width)) return false;
            if (!TryParsePositiveInt(line, secondComma + 1, heightEnd, out height)) return false;

            if (thirdComma >= 0 && thirdComma + 1 < line.Length)
            {
                TryParsePositiveInt(line, thirdComma + 1, line.Length, out compressedLength);
            }

            spriteName = line.Substring(0, firstComma);
            return true;
        }

        internal static bool TryParsePositiveInt(string value, int start, int end, out int result)
        {
            result = 0;
            if (start >= end) return false;

            for (int i = start; i < end; i++)
            {
                int digit = value[i] - '0';
                if (digit < 0 || digit > 9) return false;
                result = result * 10 + digit;
            }

            return true;
        }

        private Texture2D GetContainerFromPool(int size, TextureFormat format)
        {
            if (!_containerPools.TryGetValue(size, out var pool))
            {
                pool = new Stack<Texture2D>();
                _containerPools[size] = pool;
            }

            Texture2D tex;
            if (pool.Count > 0)
            {
                tex = pool.Pop();
                _pooledTextureBytes -= EstimateTextureBytes(size);
            }
            else
            {
                tex = new Texture2D(size, size, format, false);
            }

            _poolOwnership.Add(tex);
            return tex;
        }

        private void PrewarmTexturePools(TextureFormat format)
        {
            int[] sizes = _config.memory.texturePoolSizes;
            int[] counts = _config.memory.texturePoolPrewarmCounts;
            if (sizes == null || counts == null) return;

            int pairCount = Math.Min(sizes.Length, counts.Length);
            for (int i = 0; i < pairCount; i++)
            {
                int size = sizes[i];
                int count = counts[i];
                if (size <= 0 || count <= 0) continue;

                if (!_containerPools.TryGetValue(size, out var pool))
                {
                    pool = new Stack<Texture2D>(count);
                    _containerPools[size] = pool;
                }

                for (int j = 0; j < count; j++)
                {
                    if (!CanPoolTexture(size, pool.Count)) break;
                    pool.Push(new Texture2D(size, size, format, false));
                    _pooledTextureBytes += EstimateTextureBytes(size);
                }
            }
        }

        public void Load(List<AtlasLoadContext> contexts, Action onComplete)
        {
            if (contexts == null || contexts.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            string atlasRelativeDir = _config.streaming.atlasBaseDirectory;
            TextureFormat texFormat = _config.GetPlatformTextureFormat();

            // 每批次独立创建请求列表与上下文映射，杜绝跨批次串线。
            // 之前复用实例字段的写法依赖 AtlasManager._isIoCollecting 串行化，属于脆弱隐式契约。
            var ioRequests = new List<AsyncPaddedStreamer.IORequest>(contexts.Count);
            var residentRequests = new List<AsyncPaddedStreamer.IORequest>(contexts.Count);
            var reqIdToContext = new Dictionary<int, AtlasLoadContext>(contexts.Count);

            int reqIdCounter = 0;
            int pixelPadding = (_config.core.paddingPixels / 4) * 4;

            for (int i = 0; i < contexts.Count; i++)
            {
                AtlasLoadContext ctx = contexts[i];
                string atlasName = ctx.atlasName;
                string dataRelativePath = $"{atlasRelativeDir}/{atlasName}";

                var manifest = GetOrLoadManifest(atlasName);
                // GetOrLoadManifest 不会返回 null（文件缺失时返回空 manifest，上面已警告）

                bool isResident = manifest.TotalSizeBytes <= _config.streaming.residentThresholdBytes;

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
                            container.Apply(false, _config.memory.makeContainerNoLongerReadable);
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

                if (!CanPoolTexture(sizeKey, pool.Count))
                {
                    _poolOwnership.Remove(container);
                    UnityEngine.Object.Destroy(container);
                    return;
                }

                pool.Push(container);
                _pooledTextureBytes += EstimateTextureBytes(sizeKey);
            }
            else
            {
                UnityEngine.Object.Destroy(container);
            }
        }

        /// <summary>
        /// 释放容器池中的所有 Texture2D，在 AtlasManager.OnDestroy 时调用，防止纹理泄漏。
        /// </summary>
        public void Dispose()
        {
            foreach (var pool in _containerPools.Values)
            {
                while (pool.Count > 0)
                {
                    var tex = pool.Pop();
                    if (tex != null) UnityEngine.Object.Destroy(tex);
                }
            }
            _containerPools.Clear();
            _poolOwnership.Clear();
            _pooledTextureBytes = 0;
        }

        private bool CanPoolTexture(int size, int currentCount)
        {
            int maxCount = GetMaxPoolCount(size);
            if (maxCount >= 0 && currentCount >= maxCount) return false;

            long maxBytes = _config.memory.maxTexturePoolBytes;
            if (maxBytes > 0 && _pooledTextureBytes + EstimateTextureBytes(size) > maxBytes) return false;

            return true;
        }

        private long EstimateTextureBytes(int size)
        {
            int blockSize = _config.core.blockSize;
            int bytesPerBlock = _config.core.bytesPerBlock;
            int blocks = (size + blockSize - 1) / blockSize;
            return (long)blocks * blocks * bytesPerBlock;
        }

        private int GetMaxPoolCount(int size)
        {
            int[] sizes = _config.memory.texturePoolSizes;
            int[] maxCounts = _config.memory.texturePoolMaxCounts;
            if (sizes == null || maxCounts == null) return -1;

            int count = Math.Min(sizes.Length, maxCounts.Length);
            for (int i = 0; i < count; i++)
            {
                if (sizes[i] == size) return maxCounts[i];
            }

            return -1;
        }
    }
}