using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using CK.DynamicAtlas.Runtime;

namespace CK.DynamicAtlas.Editor
{
    /// <summary>
    /// Editor-only pipeline: compresses raw source textures into padded binary SAS data
    /// for efficient StreamingAsset loading at runtime. All paths and limits are driven
    /// by <see cref="DynamicAtlasConfig"/>.
    /// </summary>
    public static class AtlasDataCompression
    {
        // Padding 从 Editor 配置读取（默认值 4，必须为 4 的倍数）
        private static int Padding => DynamicAtlasEditorConfig.Default.compressionPadding;

        // --- 强制指定无 BOM 的 UTF-8 编码 ---
        private static readonly Encoding UTF8NoBOM = new UTF8Encoding(false);

        /// <summary>
        /// 解析源图根目录：优先 Editor 配置覆盖，其次 DynamicAtlasConfig，最后回退自动定位 Sample 图集。
        /// 返回 null 表示找不到任何有效源目录。
        /// </summary>
        private static string ResolveSourceDir()
        {
            var ecfg = DynamicAtlasEditorConfig.Default;
            if (!string.IsNullOrEmpty(ecfg.atlasSourceDirectoryOverride))
                return ecfg.atlasSourceDirectoryOverride;

            string configured = DynamicAtlasConfig.Default.atlasSourceDirectory;
            if (!string.IsNullOrEmpty(configured) && Directory.Exists(configured))
                return configured;

            // 回退：自动定位已导入 Sample 的 Atlas 目录（按约定的 marker 文件识别）
            string marker = DynamicAtlasEditorConfig.AtlasFolderMarker;
            string[] guids = AssetDatabase.FindAssets(System.IO.Path.GetFileNameWithoutExtension(marker));
            foreach (var guid in guids)
            {
                string markerPath = AssetDatabase.GUIDToAssetPath(guid);
                if (markerPath.EndsWith("/" + marker, System.StringComparison.OrdinalIgnoreCase))
                {
                    string atlasRoot = System.IO.Path.GetDirectoryName(markerPath).Replace("\\", "/");
                    if (Directory.Exists(atlasRoot))
                    {
                        Debug.Log($"[AtlasDataCompression] 自动定位到 Sample 图集目录: {atlasRoot}");
                        return atlasRoot;
                    }
                }
            }
            return configured; // 让上层统一报“找不到”
        }

        [MenuItem("Tools/CK/DynamicAtlas/Compress Atlas Data (Fast GPU)")]
        public static void Execute()
        {
            var cfg = DynamicAtlasConfig.Default;

            string sourceDir = ResolveSourceDir();
            string outputSubDir = cfg.compressionOutputDirectory;
            string outputDir = Path.Combine(Application.streamingAssetsPath, outputSubDir);

            if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                Debug.LogError(LocalizationText.Instance.GetFormat(LogKeys.TargetFolderNotFound, sourceDir));
                return;
            }

            DirectoryInfo rootDir = new DirectoryInfo(sourceDir);
            DirectoryInfo[] subDirs = rootDir.GetDirectories();

            List<string> atlasNames = new List<string>();

            foreach (DirectoryInfo subDir in subDirs)
            {
                if (HasTextures(subDir))
                {
                    ProcessSubFolder(subDir, outputDir, cfg.compressionMaxTextureSize);
                    atlasNames.Add(subDir.Name);
                }
            }

            string manifestPath = Path.Combine(Application.streamingAssetsPath, DynamicAtlasEditorConfig.Default.manifestFileName);

            // UTF-8 without BOM
            File.WriteAllLines(manifestPath, atlasNames, UTF8NoBOM);

            Debug.Log(LocalizationText.Instance.GetFormat(LogKeys.AtlasManifestGenerated, manifestPath));

            AssetDatabase.Refresh();
            Debug.Log(LocalizationText.Instance.Get(LogKeys.CompressionCompleted));
        }

        private static bool HasTextures(DirectoryInfo dir)
        {
            string relativePath = GetRelativeAssetPath(dir.FullName);
            return AssetDatabase.FindAssets("t:Texture", new[] { relativePath }).Length > 0;
        }

        private static void ProcessSubFolder(DirectoryInfo subDir, string outputDir, int maxTextureSize)
        {
            var cfg = DynamicAtlasConfig.Default;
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

            using (FileStream fs = new FileStream(binPath, FileMode.Create))
            using (StreamWriter sw = new StreamWriter(txtPath, false, UTF8NoBOM))
            {
                foreach (string path in assetPaths)
                {
                    Texture2D sourceTex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (sourceTex == null) continue;

                    if (!IsSupportedFormat(sourceTex.format))
                    {
                        Debug.LogWarning(LocalizationText.Instance.GetFormat(LogKeys.UnsupportedFormat, sourceTex.name, sourceTex.format));
                        continue;
                    }

                    if (sourceTex.width > maxTextureSize - Padding * 2 || sourceTex.height > maxTextureSize - Padding * 2)
                    {
                        Debug.LogWarning(LocalizationText.Instance.GetFormat(LogKeys.SizeTooLarge, sourceTex.name, sourceTex.width, sourceTex.height));
                        continue;
                    }

                    byte[] paddedData = GetPaddedCompressedDataCPU(sourceTex);

                    if (paddedData != null && paddedData.Length > 0)
                    {
                        if (cfg.useLZ4Compression)
                        {
                            // 使用 K4os.Compression.LZ4 压缩 paddedData
                            int maxTargetSize = K4os.Compression.LZ4.LZ4Codec.MaximumOutputSize(paddedData.Length);
                            byte[] lz4Buffer = new byte[maxTargetSize];
                            int compressedLength = K4os.Compression.LZ4.LZ4Codec.Encode(
                                paddedData, 0, paddedData.Length,
                                lz4Buffer, 0, lz4Buffer.Length,
                                K4os.Compression.LZ4.LZ4Level.L00_FAST
                            );

                            fs.Write(lz4Buffer, 0, compressedLength);
                            // 格式扩展：在末尾追加压缩后的尺寸
                            sw.WriteLine($"{Path.GetFileNameWithoutExtension(path)},{sourceTex.width},{sourceTex.height},{compressedLength}");
                        }
                        else
                        {
                            // 原始未压缩路径
                            fs.Write(paddedData, 0, paddedData.Length);
                            sw.WriteLine($"{Path.GetFileNameWithoutExtension(path)},{sourceTex.width},{sourceTex.height}");
                        }
                    }
                }
            }
        }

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
                Debug.LogError(LocalizationText.Instance.GetFormat(LogKeys.FormatNotSupported, source.name, source.format));
                return null;
            }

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
                Debug.LogError(LocalizationText.Instance.GetFormat(LogKeys.DataSizeMismatch, source.name, srcData.Length, expectedSrcBytes));
                return null;
            }

            byte[] destData = new byte[destBlocksPerRow * (destH / BlockSize) * BlockBytes];

            byte[] transparentBlock = null;

            switch (source.format)
            {
                case TextureFormat.DXT5:
                    transparentBlock = new byte[] {
                        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                    };
                    break;

                case TextureFormat.ETC2_RGBA8:
                    transparentBlock = new byte[] {
                        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                    };
                    break;

                case TextureFormat.BC7:
                    transparentBlock = new byte[] {
                        0x40, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                    };
                    break;

                case TextureFormat.ASTC_4x4:
                    transparentBlock = new byte[] {
                        0xFC, 0xFD, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
                        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                    };
                    break;
            }

            for (int i = 0; i < destData.Length; i += BlockBytes)
            {
                System.Buffer.BlockCopy(transparentBlock, 0, destData, i, BlockBytes);
            }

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
}