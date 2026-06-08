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

    // 移除 MonoBehaviour，不再作为组件挂载
    public class AtlasDataLoader
    {
        // 移除 static，作为实例状态存储
        private AsyncPaddedStreamer _streamer;
        private Dictionary<string, Dictionary<string, SpriteInfo>> _manifestCache = new Dictionary<string, Dictionary<string, SpriteInfo>>();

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

        // 构造函数注入 Streamer
        public AtlasDataLoader(AsyncPaddedStreamer streamer)
        {
            _streamer = streamer;
            StreamingAssetStream.InitializeOnMainThread();
        }

        private Dictionary<string, SpriteInfo> GetOrLoadManifest(string atlasName)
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

        public bool GetSpriteInfo(string atlasName, string spriteName, out SpriteInfo info)
        {
            info = default;
            var manifest = GetOrLoadManifest(atlasName);
            return manifest != null && manifest.TryGetValue(spriteName, out info);
        }

        public void Load(List<AtlasLoadContext> contexts, Action onComplete)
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

            var groups = contexts.GroupBy(c => c.atlasName);

            foreach (var group in groups)
            {
                string atlasName = group.Key;
                string dataRelativePath = $"{atlasRelativeDir}/{atlasName}";

                var manifest = GetOrLoadManifest(atlasName);
                if (manifest == null) continue;

                foreach (var ctx in group)
                {
                    if (manifest.TryGetValue(ctx.spriteName, out var info))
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

            // 使用实例变量 _streamer 调用
            _streamer.ProcessBatch(ioRequests,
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

        // 供 AtlasManager 完成 Copy，或者取消任务时安全调用
        public void UnloadContainer(Texture2D container)
        {
            if (container != null)
            {
                // 归还至对象池，杜绝了每帧创建和销毁产生的巨大内存碎片
                _streamer.ReleaseContainer(container);
            }
        }
    }
}