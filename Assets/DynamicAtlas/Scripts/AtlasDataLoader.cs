using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CK.DynamicAtlas.Runtime.Streaming;

namespace CK.DynamicAtlas.Runtime
{
    public class AtlasLoadContext
    {
        public string atlasName;
        public string spriteName;
        // Added dimensions to context so receiver knows the valid size in the padded container
        public int Width;
        public int Height;
        public int Padding;
        public Action<Texture2D> callBack;
    }

    public class AtlasDataLoader : MonoBehaviour
    {
        private static AsyncPaddedStreamer streamer;

        public class Atlas
        {
            public string Name;
            public Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        }

        public struct SpriteInfo
        {
            public int Width;
            public int Height;
            public long Offset;
            public int Length;
        }

        private static Dictionary<string, Dictionary<string, SpriteInfo>> _manifestCache = new Dictionary<string, Dictionary<string, SpriteInfo>>();

        private static Dictionary<string, SpriteInfo> GetOrLoadManifest(string atlasName)
        {
            if (_manifestCache.TryGetValue(atlasName, out var manifest)) return manifest;

            var cfg = DynamicAtlasConfig.Default;
            string atlasRelativeDir = cfg.atlasBaseDirectory;
            string txtRelativePath = $"{atlasRelativeDir}/{atlasName}.txt";

            if (!StreamingAssetFile.Exists(txtRelativePath))
            {
                Debug.LogError($"Manifest not found: {txtRelativePath}");
                return null;
            }

            manifest = new Dictionary<string, SpriteInfo>();
            string[] lines = StreamingAssetFile.ReadAllLines(txtRelativePath);
            long currentOffset = 0;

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
                    // 如果配置开启了 LZ4，且清单中确实存有第 4 列压缩大小，则直接使用它
                    if (cfg.useLZ4Compression && parts.Length >= 4 && int.TryParse(parts[3], out int compressedLen))
                    {
                        len = compressedLen;
                    }
                    else
                    {
                        // 否则（未开启LZ4，或读取老旧3列文本配置）退回到原生大小计算公式
                        int bw = (w + BLOCK_SIZE - 1) / BLOCK_SIZE + 2 * paddingBlocks;
                        int bh = (h + BLOCK_SIZE - 1) / BLOCK_SIZE + 2 * paddingBlocks;
                        len = bw * bh * BYTES_PER_BLOCK;
                    }

                    manifest[sName] = new SpriteInfo
                    {
                        Width = w,
                        Height = h,
                        Offset = currentOffset,
                        Length = len
                    };
                    currentOffset += len;
                }
            }

            _manifestCache[atlasName] = manifest;
            return manifest;
        }

        public static bool GetSpriteInfo(string atlasName, string spriteName, out SpriteInfo info)
        {
            info = default;
            var manifest = GetOrLoadManifest(atlasName);
            return manifest != null && manifest.TryGetValue(spriteName, out info);
        }

        public static void Init()
        {
            streamer = FindObjectOfType<AsyncPaddedStreamer>();
            if (streamer == null)
            {
                GameObject go = new GameObject("AsyncPaddedStreamer_Auto");
                streamer = go.AddComponent<AsyncPaddedStreamer>();
            }
            streamer.Init();

            StreamingAssetStream.InitializeOnMainThread();
        }

        public static void Load(List<AtlasLoadContext> contexts, Action onComplete)
        {
            if (contexts == null || contexts.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            var cfg = DynamicAtlasConfig.Default;
            string atlasRelativeDir = cfg.atlasBaseDirectory;

            List<AsyncPaddedStreamer.IORequest> ioRequests = new List<AsyncPaddedStreamer.IORequest>();
            Dictionary<int, AtlasLoadContext> reqIdToContext = new Dictionary<int, AtlasLoadContext>();
            int reqIdCounter = 0;

            int paddingBlocks = cfg.padding / 4;
            int pixelPadding = paddingBlocks * 4;

            // Group by atlas to minimize lookup
            var groups = contexts.GroupBy(c => c.atlasName);

            foreach (var group in groups)
            {
                string atlasName = group.Key;
                string dataRelativePath = $"{atlasRelativeDir}/{atlasName}";

                var manifest = GetOrLoadManifest(atlasName);
                if (manifest == null) continue;

                // Create Requests for this group
                foreach (var ctx in group)
                {
                    if (manifest.TryGetValue(ctx.spriteName, out var info))
                    {
                        // Update context with size info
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
                        };

                        ioRequests.Add(req);
                        reqIdToContext[reqIdCounter] = ctx;
                        reqIdCounter++;
                    }
                    else
                    {
                        Debug.LogError($"Sprite {ctx.spriteName} not found in atlas {atlasName}");
                    }
                }
            }

            if (ioRequests.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            // Process Batch
            streamer.ProcessBatch(ioRequests,
                (id, container) =>
                {
                    if (reqIdToContext.TryGetValue(id, out var ctx))
                    {
                        try
                        {
                            ctx.callBack?.Invoke(container);
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"Error in AtlasDataLoader callback: {ex}");
                        }
                    }
                },
                () =>
                {
                    onComplete?.Invoke();
                }
            );
        }
    }
}