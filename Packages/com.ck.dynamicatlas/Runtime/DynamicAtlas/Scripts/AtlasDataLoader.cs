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
        internal AtlasRegionRecord Record;
        internal AssemblyTask Task;
        internal bool ResultReceived;
        internal AtlasLoadProfile.Load Trace => Record?.Trace;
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

            // 固定目录布局：数据集目录直接持有索引与数据文件，无版本指针
            string atlasBaseDir = cfg.atlasBaseDirectory;

            // 固定覆盖方案：未完成标记存在 → 本次输出不完整，拒绝当完整数据加载
            if (StreamingAssetFile.Exists($"{atlasBaseDir}/{AtlasDataLayout.IncompleteMarkerFileName}"))
            {
                Debug.LogError($"[AtlasDataLoader] 图集数据集 {atlasBaseDir} 存在未完成标记（.incomplete）：上次生成未完整提交，请重新完整生成后再加载。");
                return null;
            }

            string txtRelativePath = $"{atlasBaseDir}/{atlasName}.txt";

            manifest = new AtlasManifest();
            string[] lines = StreamingAssetFile.ReadAllLines(txtRelativePath);

            // 清单头校验：与配置不匹配或头部损坏/不受支持时整体失败，不缓存半份 manifest。
            // 严格区分「无头旧格式」与「有头但损坏/不支持」：
            // #v 开头 → 必须是完整可解析的 v2 头；其他 # 行 → 注释跳过。
            bool lz4ByHeader = cfg.useLZ4Compression;
            string headerError = null;
            foreach (var raw in lines)
            {
                // 空白行跳过而非终止扫描：空行不应使后续版本头被略过。
                if (string.IsNullOrWhiteSpace(raw)) continue;
                if (!raw.StartsWith("#")) break;
                if (!raw.StartsWith("#v")) continue; // 非版本注释行：跳过

                var parts = raw.Substring(1).Split(',');
                if (parts.Length < 5 || parts[0] != "v2")
                {
                    headerError = $"不支持或损坏的清单头：{raw}（仅支持 #v2 五字段头）";
                    break;
                }
                if (!int.TryParse(parts[1], out int schemaVersion) || schemaVersion != 2)
                {
                    headerError = $"不支持的清单 schema 版本：{parts[1]}（仅支持 v2）";
                    break;
                }
                if (!int.TryParse(parts[2], out int manifestFormat))
                {
                    headerError = $"清单头纹理格式字段不可解析：{parts[2]}";
                    break;
                }
                if (manifestFormat != (int)cfg.GetPlatformTextureFormat())
                {
                    headerError = $"纹理格式不匹配：清单={(TextureFormat)manifestFormat}，配置={cfg.GetPlatformTextureFormat()}";
                    break;
                }
                if (!int.TryParse(parts[3], out int manifestPadding))
                {
                    headerError = $"清单头 padding 字段不可解析：{parts[3]}";
                    break;
                }
                if (manifestPadding != cfg.padding)
                {
                    headerError = $"padding 不匹配：清单={manifestPadding}，配置={cfg.padding}";
                    break;
                }
                if (!int.TryParse(parts[4], out int manifestLz4))
                {
                    headerError = $"清单头 LZ4 标志字段不可解析：{parts[4]}";
                    break;
                }
                bool manifestUseLz4 = manifestLz4 != 0;
                if (manifestUseLz4 != cfg.useLZ4Compression)
                {
                    headerError = $"LZ4 压缩标志不匹配：清单={manifestUseLz4}，配置={cfg.useLZ4Compression}";
                    break;
                }
                lz4ByHeader = manifestUseLz4;
            }

            if (headerError != null)
            {
                Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 清单校验失败：{headerError}。请用当前配置重新生成图集数据。");
                return null;
            }

            long currentOffset = 0;
            long totalSize = 0;

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("#")) continue; // 跳过清单头
                string[] parts = line.Split(',');
                if (parts.Length < 3)
                {
                    Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目字段不足（需 ≥3）：{line}，清单整体失败。");
                    return null;
                }

                string sName = parts[0];
                if (string.IsNullOrWhiteSpace(sName))
                {
                    Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 存在空名条目，清单整体失败。");
                    return null;
                }
                if (manifest.Sprites.ContainsKey(sName))
                {
                    Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目重名：{sName}，清单整体失败。");
                    return null;
                }
                if (!int.TryParse(parts[1], out int w) || !int.TryParse(parts[2], out int h) || w <= 0 || h <= 0)
                {
                    Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目 {sName} 尺寸非法（w={parts[1]}, h={parts[2]}，必须为正整数），清单整体失败。");
                    return null;
                }

                if (!AtlasDataLayout.TryGetPaddedDimensions(w, h, cfg.padding, cfg.atlasSize,
                    out int paddedWidth, out int paddedHeight))
                {
                    Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目 {sName} 尺寸或计算长度溢出或超出支持范围，清单整体失败。");
                    return null;
                }

                int decodedBytes = AtlasDataLayout.SpriteBytes(paddedWidth, paddedHeight);
                int len = decodedBytes;
                if (lz4ByHeader && (parts.Length < 4 || !int.TryParse(parts[3], out len) ||
                    !AtlasDataLayout.IsValidPayloadLength(len, decodedBytes, true)))
                {
                    Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目 {sName} 压缩长度缺失或非正数，或超出支持范围，清单整体失败。");
                    return null;
                }

                // 累计偏移溢出防护
                if (currentOffset > long.MaxValue - len)
                {
                    Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 累计偏移溢出（条目 {sName}），清单整体失败。");
                    return null;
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

            if (manifest.Sprites.Count == 0)
            {
                Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 清单没有任何有效条目，清单整体失败。");
                return null;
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

        // Ownership of Data passes from the streamer to the consumer exactly once.
        internal struct DecodedSprite
        {
            internal AtlasLoadContext Context;
            internal NativeArray<byte> Data;
            internal int Size;
            internal TextureFormat Format;
        }

        public void Load(List<AtlasLoadContext> contexts, Action onComplete)
            => Load(contexts, onComplete, Upload);

        // For AtlasManager, onComplete means both streamers handed off every result.
        // Public Load still uploads synchronously before reporting batch completion.
        internal void Load(List<AtlasLoadContext> contexts, Action onComplete, Action<DecodedSprite> consume)
        {
            if (contexts == null || contexts.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            var cfg = Cfg;
            // 固定目录布局：数据文件与清单同目录，无版本指针
            string atlasRelativeDir = cfg.atlasBaseDirectory;
            TextureFormat texFormat = cfg.GetPlatformTextureFormat();

            var ioRequests = new List<AsyncPaddedStreamer.IORequest>();
            var residentRequests = new List<AsyncPaddedStreamer.IORequest>();

            var reqIdToContext = new Dictionary<int, AtlasLoadContext>();
            int reqIdCounter = 0;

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
                        if (info.Offset > int.MaxValue)
                        {
                            Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目 {ctx.spriteName} 偏移超出支持范围（offset={info.Offset} > int.MaxValue），跳过该条目。");
                            continue;
                        }
                        if (!AtlasDataLayout.TryGetPaddedDimensions(info.Width, info.Height, cfg.padding, cfg.atlasSize,
                            out int paddedWidth, out int paddedHeight))
                        {
                            Debug.LogError($"[AtlasDataLoader] 图集 {atlasName} 条目 {ctx.spriteName} 填充尺寸超出支持范围。");
                            continue;
                        }
                        ctx.Width = info.Width;
                        ctx.Height = info.Height;

                        var req = new AsyncPaddedStreamer.IORequest
                        {
                            Trace = ctx.Trace,
                            Id = reqIdCounter,
                            FilePath = dataRelativePath,
                            Offset = (int)info.Offset,
                            CompressedSize = info.Length,
                            Width = paddedWidth,
                            Height = paddedHeight,
                            TotalFileSize = manifest.TotalSizeBytes
                        };

                        ctx.Trace?.SetSource(isResident, AtlasDataLayout.SpriteBytes(paddedWidth, paddedHeight));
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
                if (!reqIdToContext.TryGetValue(id, out var ctx))
                {
                    if (paddedData.IsCreated) paddedData.Dispose();
                    return;
                }
                ctx.ResultReceived = true;
                consume(new DecodedSprite { Context = ctx, Size = containerSize, Format = texFormat, Data = paddedData });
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

        internal void Upload(DecodedSprite sprite)
        {
            var ctx = sprite.Context;
            Texture2D container = null;
            try
            {
                if (sprite.Data.IsCreated)
                {
                    container = GetContainerFromPool(sprite.Size, sprite.Format);
                    container.LoadRawTextureData(sprite.Data);
                    ctx.Trace?.BeginApply();
                    container.Apply(false, false);
                    ctx.Trace?.EndApply(sprite.Data.Length);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AtlasDataLoader] Texture upload error for {ctx.atlasName}/{ctx.spriteName}: {ex}");
                if (container != null) UnloadContainer(container);
                container = null;
            }
            finally
            {
                if (sprite.Data.IsCreated) sprite.Data.Dispose();
            }
            try { ctx.callBack?.Invoke(container); }
            catch (Exception ex) { Debug.LogError($"[AtlasDataLoader] Upstream callback error: {ex}"); }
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