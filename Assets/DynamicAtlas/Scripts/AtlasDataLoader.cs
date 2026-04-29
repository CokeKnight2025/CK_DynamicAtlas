using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using CK.DynamicAtlas.Runtime;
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
                    int bw = (w + BLOCK_SIZE - 1) / BLOCK_SIZE + 2 * paddingBlocks;
                    int bh = (h + BLOCK_SIZE - 1) / BLOCK_SIZE + 2 * paddingBlocks;
                    int len = bw * bh * BYTES_PER_BLOCK;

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

        public static void Load(string atlasName, Action<Atlas> onComplete)
        {
            var cfg = DynamicAtlasConfig.Default;
            string atlasRelativeDir = cfg.atlasBaseDirectory;
            string dataRelativePath = $"{atlasRelativeDir}/{atlasName}";
            string txtRelativePath = $"{atlasRelativeDir}/{atlasName}.txt";

            if (!StreamingAssetFile.Exists(txtRelativePath))
            {
                Debug.LogError($"Atlas files not found: {atlasName}");
                onComplete?.Invoke(null);
                return;
            }

            Atlas atlas = new Atlas { Name = atlasName };

            // 1. Prepare requests
            List<AsyncPaddedStreamer.IORequest> requests = new List<AsyncPaddedStreamer.IORequest>();
            Dictionary<int, string> idToName = new Dictionary<int, string>();

            string[] txtLines = StreamingAssetFile.ReadAllLines(txtRelativePath);
            long currentOffset = 0;
            int reqId = 0;

            int paddingBlocks = cfg.padding / 4;
            const int BLOCK_SIZE = 4;
            const int BYTES_PER_BLOCK = 16;
            TextureFormat platformFormat = cfg.GetPlatformTextureFormat();

            foreach (string line in txtLines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                string[] parts = line.Split(',');
                if (parts.Length < 3) continue;

                string fileName = parts[0];
                int width = int.Parse(parts[1]);
                int height = int.Parse(parts[2]);

                int blockWidth = (width + BLOCK_SIZE - 1) / BLOCK_SIZE + paddingBlocks * 2;
                int blockHeight = (height + BLOCK_SIZE - 1) / BLOCK_SIZE + paddingBlocks * 2;
                int dataLength = blockWidth * blockHeight * BYTES_PER_BLOCK;

                requests.Add(new AsyncPaddedStreamer.IORequest
                {
                    Id = reqId,
                    FilePath = dataRelativePath,
                    Offset = (int)currentOffset,
                    CompressedSize = dataLength,
                    Width = blockWidth * BLOCK_SIZE,
                    Height = blockHeight * BLOCK_SIZE,
                });

                idToName[reqId] = fileName;

                currentOffset += dataLength;
                reqId++;
            }

            if (requests.Count == 0)
            {
                onComplete?.Invoke(atlas);
                return;
            }

            // 2. Process Batch
            streamer.ProcessBatch(requests,
                (id, container) =>
                {
                    if (idToName.TryGetValue(id, out string fName))
                    {
                        var req = requests.First(r => r.Id == id);

                        Texture2D finalTex = new Texture2D(req.Width, req.Height, platformFormat, false);

                        Graphics.CopyTexture(container, 0, 0, 0, 0, req.Width, req.Height, finalTex, 0, 0, 0, 0);

                        atlas.Textures[fName] = finalTex;
                    }
                },
                () =>
                {
                    onComplete?.Invoke(atlas);
                }
            );
        }
    }
}
