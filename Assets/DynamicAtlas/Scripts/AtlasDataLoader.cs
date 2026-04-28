using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEngine;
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

    static AsyncPaddedStreamer streamer;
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

        string atlasBaseDir = "Atlas";
        string txtPath = Path.Combine(atlasBaseDir, atlasName + ".txt");

        if (!StreamingAssetFile.Exists(txtPath))
        {
            Debug.LogError($"Manifest not found: {txtPath}");
            return null;
        }

        manifest = new Dictionary<string, SpriteInfo>();
        string[] lines = StreamingAssetFile.ReadAllLines(txtPath);
        long currentOffset = 0;
        
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] parts = line.Split(',');
            if (parts.Length < 3) continue;

            string sName = parts[0];
            if (int.TryParse(parts[1], out int w) && int.TryParse(parts[2], out int h))
            {
                // DXT5 Size calc
                int bw = (w + 3) / 4 + 2 * AtlasManager.PADDING;
                int bh = (h + 3) / 4 + 2 * AtlasManager.PADDING;
                int len = bw * bh * 16;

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

        string atlasBaseDir = "Atlas";

        List<AsyncPaddedStreamer.IORequest> ioRequests = new List<AsyncPaddedStreamer.IORequest>();
        Dictionary<int, AtlasLoadContext> reqIdToContext = new Dictionary<int, AtlasLoadContext>();
        int reqIdCounter = 0;

        // Group by atlas to minimize lookup
        var groups = contexts.GroupBy(c => c.atlasName);

        foreach (var group in groups)
        {
            string atlasName = group.Key;
            string dataPath = Path.Combine(atlasBaseDir, atlasName);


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
                        FilePath = dataPath,
                        Offset = (int)info.Offset,
                        CompressedSize = info.Length,
                        Width = info.Width + 4 * 2 * AtlasManager.PADDING,
                        Height = info.Height + 4 * 2 * AtlasManager.PADDING,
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

        string dataRelativePath = $"Atlas/{atlasName}";
        string txtRelativePath = $"Atlas/{atlasName}.txt";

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
        
        // We'll calculate offsets from the txt
        // Needs parallel list or careful parsing
        string[] txtLines = StreamingAssetFile.ReadAllLines(txtRelativePath);
        long currentOffset = 0;
        int reqId = 0;

        foreach (string line in txtLines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            string[] parts = line.Split(',');
            if (parts.Length < 3) continue;

            string fileName = parts[0];
            int width = int.Parse(parts[1]);
            int height = int.Parse(parts[2]);
            // TextureFormat format = (TextureFormat)int.Parse(parts[3]); // If txt has format. Assuming DXT5 for now as streamer is DXT5.
            
            // Calculate DXT5 data length
            int blockWidth = (width + 3) / 4 + AtlasManager.PADDING * 2;
            int blockHeight = (height + 3) / 4 + AtlasManager.PADDING * 2;
            int dataLength = blockWidth * blockHeight * 16;
            
            // Note: If txt had explicit length, use it. But we trust calculation matches binary layout.
            // If the compressor wrote something else, we might be off.
            // Previous compressor code used calculated dataLength for DXT5 if buffer was large enough.

            requests.Add(new AsyncPaddedStreamer.IORequest
            {
                Id = reqId,
                FilePath = dataRelativePath,
                Offset = (int)currentOffset,
                CompressedSize = dataLength,
                Width = blockWidth * 4,
                Height = blockHeight * 4,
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
                // On Texture Ready (Main Thread)
                if (idToName.TryGetValue(id, out string fName))
                {
                    // Look up request to get original size (container might be padded)
                    // We can find it in requests list, or cache it.
                    // But wait, the callback signature I added is Action<int, Texture2D>.
                    // I don't have width/height in the callback arguments easily unless I look up the request.
                    // Fortunately I have the 'requests' list here in closure.
                    var req = requests.First(r => r.Id == id); // Performance: O(N) inside loop, maybe optimize with dict?
                    
                    // Create standalone texture
                    Texture2D finalTex = new Texture2D(req.Width, req.Height, TextureFormat.DXT5, false);
                    
                    // Copy from container (which contains padded data) to finalTex
                    // Container size >= req size
                    Graphics.CopyTexture(container, 0, 0, 0, 0, req.Width, req.Height, finalTex, 0, 0, 0, 0);
                    
                    atlas.Textures[fName] = finalTex;
                }
            },
            () => 
            {
                // On Batch Complete
                onComplete?.Invoke(atlas);
            }
        );
    }
}