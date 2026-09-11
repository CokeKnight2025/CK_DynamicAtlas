using CK.Helper;
using CK.SAS;
using System;
using System.Collections.Generic;
using System.IO;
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

            // CO-02：支持版本目录——若存在 .current 指针文件，则解析到对应版本子目录
            string atlasBaseDir = ResolveVersionedAtlasDirectory(cfg.atlasBaseDirectory);
            string txtRelativePath = $"{atlasBaseDir}/{atlasName}.txt";

            manifest = new AtlasManifest();
            string[] lines = StreamingAssetFile.ReadAllLines(txtRelativePath);

            // CO-04 修复：清单头与配置不匹配时整体失败，不缓存半份 manifest。
            // 旧清单无此行时按字段数自适应（保持向后兼容）；有头则校验与当前配置一致。
            bool lz4ByHeader = cfg.useLZ4Compression;
            bool headerValid = true;
            string headerError = null;
            foreach (var raw in lines)
            {
                if (!raw.StartsWith("#")) break;
                var parts = raw.Substring(1).Split(',');
                if (parts.Length >= 5 && parts[0] == "v2")
                {
                    // schemaVersion 校验：目前仅支持 v2
                    if (!int.TryParse(parts[1], out int schemaVersion) || schemaVersion != 2)
                    {
                        headerValid = false;
                        headerError = $"不支持的清单 schema 版本：{(parts.Length > 1 ? parts[1] : "missing")}（仅支持 v2）";
                        break;
                    }
                    if (int.TryParse(parts[2], out int manifestFormat) &&
                        manifestFormat != (int)cfg.GetPlatformTextureFormat())
                    {
                        headerValid = false;
                        headerError = $"纹理格式不匹配：清单={(TextureFormat)manifestFormat}，配置={cfg.GetPlatformTextureFormat()}";
                        break;
                    }
                    if (int.TryParse(parts[3], out int manifestPadding) && manifestPadding != cfg.padding)
                    {
                        headerValid = false;
                        headerError = $"padding 不匹配：清单={manifestPadding}，配置={cfg.padding}";
                        break;
                    }
                    if (int.TryParse(parts[4], out int manifestLz4))
                    {
                        bool manifestUseLz4 = manifestLz4 != 0;
                        if (manifestUseLz4 != cfg.useLZ4Compression)
                        {
                            headerValid = false;
                            headerError = $"LZ4 压缩标志不匹配：清单={manifestUseLz4}，配置={cfg.useLZ4Compression}";
                            break;
                        }
                        lz4ByHeader = manifestUseLz4;
                    }
                }
            }

            if (!headerValid)
            {
                Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 清单校验失败：{headerError}。请用当前配置重新生成图集数据。");
                return null;
            }

            long currentOffset = 0;
            long totalSize = 0;
            int paddingBlocks = cfg.padding / 4;
            const int BYTES_PER_BLOCK = 16;
            const int BLOCK_SIZE = 4;

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("#")) continue; // 跳过清单头
                string[] parts = line.Split(',');
                if (parts.Length < 3) continue;

                string sName = parts[0];
                if (int.TryParse(parts[1], out int w) && int.TryParse(parts[2], out int h))
                {
                    int len = 0;
                    if (lz4ByHeader && parts.Length >= 4 && int.TryParse(parts[3], out int compressedLen))
                    {
                        len = compressedLen;
                    }
                    else if (lz4ByHeader)
                    {
                        // CO-04：缺压缩长度字段 → 无法推进偏移 → 整份清单失败
                        Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目 {sName} 缺少压缩长度字段，清单整体失败。");
                        return null;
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

        /// <summary>
        /// CO-02：解析版本目录。若 atlasBaseDirectory 下存在 .current 指针文件，
        /// 则返回 .versions/&lt;versionId&gt;/ 路径；否则返回原路径（兼容旧布局）。
        /// </summary>
        private static string ResolveVersionedAtlasDirectory(string atlasBaseDirectory)
        {
            // StreamingAssets 路径处理：atlasBaseDirectory 可能是相对路径（如 "Atlas"）
            string fullBaseDir = atlasBaseDirectory;
            if (!Path.IsPathRooted(atlasBaseDirectory))
            {
                fullBaseDir = Path.Combine(Application.streamingAssetsPath, atlasBaseDirectory);
            }

            string pointerPath = Path.Combine(fullBaseDir, ".current");
            if (!File.Exists(pointerPath)) return atlasBaseDirectory;

            string versionId = File.ReadAllText(pointerPath).Trim();
            string versionDir = Path.Combine(fullBaseDir, ".versions", versionId);
            if (!Directory.Exists(versionDir)) return atlasBaseDirectory;

            // 返回相对路径供 StreamingAssetFile 使用
            return Path.Combine(atlasBaseDirectory, ".versions", versionId).Replace("\\", "/");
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
            // CO-02 修复补全：数据文件路径必须与清单一致走版本目录解析，
            // 否则清单读到 .versions/<id>/ 而数据文件找旧根目录 → FileNotFoundException。
            string atlasRelativeDir = ResolveVersionedAtlasDirectory(cfg.atlasBaseDirectory);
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

        /// <summary>R-03：测试/诊断用——当前池内仍存活的容器数量。</summary>
        public int GetAliveContainerCount()
        {
            int count = 0;
            foreach (var kvp in _containerPools) count += kvp.Value.Count;
            return count;
        }

        /// <summary>
        /// R-03 修复：销毁纹理池内全部容器并清空所有权表。
        /// 由 AtlasManager.OnDestroy/FreeAll 调用，防止切场景/销毁时 Texture2D 遗留。
        /// 重复调用安全。EditMode 下用 DestroyImmediate，PlayMode 用 Destroy。
        /// </summary>
        public void DisposeContainers()
        {
            foreach (var kvp in _containerPools)
            {
                var pool = kvp.Value;
                while (pool.Count > 0)
                {
                    var tex = pool.Pop();
                    if (tex == null) continue;
#if UNITY_EDITOR
                    if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                        UnityEngine.Object.DestroyImmediate(tex);
                    else
                        UnityEngine.Object.Destroy(tex);
#else
                    UnityEngine.Object.Destroy(tex);
#endif
                }
            }
            _containerPools.Clear();
            _poolOwnership.Clear();
        }
    }
}