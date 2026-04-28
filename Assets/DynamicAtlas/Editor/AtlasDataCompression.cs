using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class AtlasDataCompression
{
    private const int Padding = 4; // 必须是 4 的倍数

    private const string TargetFolder = "Assets/Atlas";

    // --- 强制指定无 BOM 的 UTF-8 编码 ---
    private static readonly Encoding UTF8NoBOM = new UTF8Encoding(false);

    [MenuItem("Tools/Compress Atlas Data (Fast GPU)")]
    public static void Execute()
    {
        string outputDir = Path.Combine(Application.streamingAssetsPath, "Atlas");
        if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

        if (!Directory.Exists(TargetFolder))
        {
            Debug.LogError($"Target folder not found: {TargetFolder}");
            return;
        }

        DirectoryInfo rootDir = new DirectoryInfo(TargetFolder);
        DirectoryInfo[] subDirs = rootDir.GetDirectories();

        List<string> atlasNames = new List<string>();

        foreach (DirectoryInfo subDir in subDirs)
        {
            if (HasTextures(subDir))
            {
                ProcessSubFolder(subDir, outputDir);
                atlasNames.Add(subDir.Name);
            }
        }

        string manifestPath = Path.Combine(Application.streamingAssetsPath, "AtlasManifest.txt");

        // 使用 UTF8NoBOM 写入总表
        File.WriteAllLines(manifestPath, atlasNames, UTF8NoBOM);

        Debug.Log($"[Atlas] 总表已生成: {manifestPath}");

        AssetDatabase.Refresh();
        Debug.Log("Atlas Data Compression Completed.");
    }

    private static bool HasTextures(DirectoryInfo dir)
    {
        string relativePath = GetRelativeAssetPath(dir.FullName);
        return AssetDatabase.FindAssets("t:Texture", new[] { relativePath }).Length > 0;
    }

    private static void ProcessSubFolder(DirectoryInfo subDir, string outputDir)
    {
        string relativePath = GetRelativeAssetPath(subDir.FullName);
        string[] guids = AssetDatabase.FindAssets("t:Texture", new[] { relativePath });

        var assetPaths = guids
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .OrderBy(p => p)
            .ToList();

        if (assetPaths.Count == 0) return;

        string binPath = Path.Combine(outputDir, subDir.Name + ".sasdata");
        string txtPath = Path.Combine(outputDir, subDir.Name + ".txt");

        // 使用 UTF8NoBOM 写入分表
        using (FileStream fs = new FileStream(binPath, FileMode.Create))
        using (StreamWriter sw = new StreamWriter(txtPath, false, UTF8NoBOM))
        {
            foreach (string path in assetPaths)
            {
                Texture2D sourceTex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (sourceTex == null) continue;

                if (!IsSupportedFormat(sourceTex.format))
                {
                    Debug.LogWarning($"图片 {sourceTex.name} 格式为 {sourceTex.format}，仅支持 DXT5, ASTC_4x4, ETC2_RGBA8 或 BC7，跳过。");
                    continue;
                }

                if (sourceTex.width > 512 - Padding * 2 || sourceTex.height > 512 - Padding * 2)
                {
                    Debug.LogWarning($"图片 {sourceTex.name} 尺寸过大 ({sourceTex.width}x{sourceTex.height})，跳过。");
                    continue;
                }

                byte[] paddedData = GetPaddedCompressedDataCPU(sourceTex);

                if (paddedData != null && paddedData.Length > 0)
                {
                    fs.Write(paddedData, 0, paddedData.Length);
                    sw.WriteLine($"{Path.GetFileName(path)},{sourceTex.width},{sourceTex.height}");
                }
            }
        }
    }

    // --- 修改：使用 Switch 扩展支持 ETC2_RGBA8 和 BC7 ---
    private static bool IsSupportedFormat(TextureFormat format)
    {
        switch (format)
        {
            case TextureFormat.DXT5:
            case TextureFormat.ETC2_RGBA8:
            case TextureFormat.BC7:
            case TextureFormat.ASTC_4x4:
                return true;
            default:
                return false;
        }
    }

    private static byte[] GetPaddedCompressedDataCPU(Texture2D source)
    {
        if (!IsSupportedFormat(source.format))
        {
            Debug.LogError($"图片 {source.name} 格式不支持 ({source.format})！");
            return null;
        }

        // 以上四种格式全部满足：每 4x4 像素的 Block 占用 16 Bytes
        const int BlockBytes = 16;
        const int BlockSize = 4;

        int logicalSrcW = source.width;
        int logicalSrcH = source.height;

        int srcBlocksPerRow = (logicalSrcW + BlockSize - 1) / BlockSize;
        int srcBlockRows = (logicalSrcH + BlockSize - 1) / BlockSize;

        int physicalSrcW = srcBlocksPerRow * BlockSize;
        int physicalSrcH = srcBlockRows * BlockSize;

        int padBlocks = Padding / BlockSize;

        int destW = physicalSrcW + Padding * 2;
        int destH = physicalSrcH + Padding * 2;
        int destBlocksPerRow = destW / BlockSize;

        byte[] srcData = source.GetRawTextureData();

        int expectedSrcBytes = srcBlocksPerRow * srcBlockRows * BlockBytes;
        if (srcData.Length != expectedSrcBytes)
        {
            Debug.LogError($"图片 {source.name} 的底层数据长度({srcData.Length})与预期({expectedSrcBytes})不符，可能包含 Mipmap 或其他异常！");
            return null;
        }

        byte[] destData = new byte[destBlocksPerRow * (destH / BlockSize) * BlockBytes];

        // --- 修改：通过 Switch 明确标注所有格式的 Padding 透明块（Transparent Block）构造方式 ---
        byte[] transparentBlock = null;

        switch (source.format)
        {
            case TextureFormat.DXT5:
                // DXT5 (BC3): 前8字节为Alpha块，后8字节为Color块。
                // 全0代表 Alpha为0，RGB为0（即完美的透明黑）。
                transparentBlock = new byte[] {
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                };
                break;

            case TextureFormat.ETC2_RGBA8:
                // ETC2_RGBA8: 前8字节为EAC Alpha块，后8字节为ETC1 Color块。
                // 基础乘数和索引全为0时，解析结果为透明黑。
                transparentBlock = new byte[] {
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                };
                break;

            case TextureFormat.BC7:
                // BC7: 编码非常严格，不能简单传全0（全0是未定义或非法Mode，会引起GPU警告或黑块）。
                // 这里使用合法的 Mode 6 (0x40)。当第一个字节指定了Mode 6，且后续端点和索引均为0时，结果为透明黑。
                transparentBlock = new byte[] {
                    0x40, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                };
                break;

            case TextureFormat.ASTC_4x4:
                // ASTC 4x4: 拥有固定的透明块编码。
                transparentBlock = new byte[] {
                    0xFC, 0xFD, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
                    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                };
                break;
        }

        // 统一操作：将对应的透明块数据填充满整个 destData，打好 Padding 的底色
        for (int i = 0; i < destData.Length; i += BlockBytes)
        {
            System.Buffer.BlockCopy(transparentBlock, 0, destData, i, BlockBytes);
        }

        // 然后将源图有效数据拷贝到中心位置
        int srcRowBytes = srcBlocksPerRow * BlockBytes;
        int destRowBytes = destBlocksPerRow * BlockBytes;

        for (int row = 0; row < srcBlockRows; row++)
        {
            int srcOffset = row * srcRowBytes;
            int destOffset = ((row + padBlocks) * destRowBytes) + (padBlocks * BlockBytes);

            System.Buffer.BlockCopy(srcData, srcOffset, destData, destOffset, srcRowBytes);
        }

        return destData;
    }

    private static string GetRelativeAssetPath(string fullPath)
    {
        fullPath = fullPath.Replace("\\", "/");
        int index = fullPath.IndexOf("Assets/");
        if (index != -1) return fullPath.Substring(index);
        return "Assets";
    }
}