using System;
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

        /// <summary>
        /// 最近一次执行的失败原因（成功时为 null），供构建钩子输出结构化失败信息。
        /// </summary>
        public static string LastError { get; private set; }

        [MenuItem("Tools/CK/DynamicAtlas/Compress Atlas Data (Fast GPU)")]
        public static bool Execute()
        {
            LastError = null;
            var cfg = DynamicAtlasConfig.Default;

            // R-08 修复：构建前校验——运行时配置合法 + Editor compressionPadding 与运行时 padding 一致。
            // 不一致会让 .sasdata 的 padding 布局与运行时读取期望错位，像素被错误裁剪。
            try
            {
                DynamicAtlasConfig.Validate(cfg, "AtlasDataCompression.Execute");
            }
            catch (System.Exception e)
            {
                return Fail($"运行时配置校验失败：{e.Message}");
            }

            int editorPadding = DynamicAtlasEditorConfig.Default.compressionPadding;
            if (editorPadding != cfg.padding)
            {
                return Fail($"Padding 不一致：Editor compressionPadding={editorPadding}，" +
                    $"运行时 padding={cfg.padding}。两者必须一致（均为 4 的倍数），否则读取错位。");
            }

            string sourceDir = ResolveSourceDir();
            string outputSubDir = cfg.compressionOutputDirectory;
            string outputDir = Path.Combine(Application.streamingAssetsPath, outputSubDir);
            string finalManifestPath = Path.Combine(Application.streamingAssetsPath,
                DynamicAtlasEditorConfig.Default.manifestFileName);

            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                LastError = LocalizationText.Instance.GetFormat(LogKeys.TargetFolderNotFound, sourceDir);
                Debug.LogError(LastError);
                return false;
            }

            // C3 原子性：先写入 Temp 暂存目录，全部产物逐条核验通过后才替换 StreamingAssets 目标；
            // 任何失败都不触碰旧产物。
            string stagingDir = Path.Combine(Directory.GetCurrentDirectory(),
                "Temp", "DynamicAtlasBuild_" + Guid.NewGuid().ToString("N"));
            string stagedAtlasDir = Path.Combine(stagingDir, outputSubDir);
            string stagedManifestPath = Path.Combine(stagingDir,
                DynamicAtlasEditorConfig.Default.manifestFileName);

            try
            {
                Directory.CreateDirectory(stagedAtlasDir);

                DirectoryInfo rootDir = new DirectoryInfo(sourceDir);
                DirectoryInfo[] subDirs = rootDir.GetDirectories();

                List<string> atlasNames = new List<string>();

                foreach (DirectoryInfo subDir in subDirs)
                {
                    if (!HasTextures(subDir)) continue;

                    int entries = ProcessSubFolder(subDir, stagedAtlasDir, cfg.compressionMaxTextureSize);
                    if (entries > 0)
                    {
                        atlasNames.Add(subDir.Name);
                    }
                    else
                    {
                        Debug.LogWarning($"[AtlasDataCompression] 图集 {subDir.Name} 没有可导出的纹理，已跳过。");
                    }
                }

                if (atlasNames.Count == 0)
                    return Fail("源目录中没有可导出的图集纹理，已中止（旧产物保持不变）。");

                // UTF-8 without BOM
                File.WriteAllLines(stagedManifestPath, atlasNames, UTF8NoBOM);

                // 逐条核验：offset/length 合法、文件非空。任一失败即中止，不触碰旧产物。
                foreach (string atlasName in atlasNames)
                {
                    string error;
                    if (!ValidateStagedAtlas(stagedAtlasDir, atlasName, cfg.useLZ4Compression, out error))
                        return Fail(error);
                }

                // 核验通过：原子替换 StreamingAssets 目标（内容一致的文件跳过覆盖，保留时间戳供增量流程复用）。
                CommitStagedOutput(stagedAtlasDir, outputDir);
                CommitStagedFile(stagedManifestPath, finalManifestPath);

                Debug.Log(LocalizationText.Instance.GetFormat(LogKeys.AtlasManifestGenerated, finalManifestPath));

                AssetDatabase.Refresh();
                Debug.Log(LocalizationText.Instance.Get(LogKeys.CompressionCompleted));
                return true;
            }
            catch (Exception e)
            {
                return Fail($"压缩流程异常，已中止（旧产物保持不变）: {e.Message}");
            }
            finally
            {
                TryDeleteDirectory(stagingDir);
            }
        }

        private static bool Fail(string message)
        {
            LastError = message;
            Debug.LogError("[AtlasDataCompression] " + message);
            return false;
        }

        /// <summary>
        /// 逐条核验暂存产物：清单每条目的 offset/length 必须落在 .sasdata 文件范围内，
        /// 且条目长度总和必须与文件长度一致；文件必须非空。
        /// </summary>
        private static bool ValidateStagedAtlas(string stagedAtlasDir, string atlasName, bool useLZ4, out string error)
        {
            string binPath = Path.Combine(stagedAtlasDir, atlasName + ".sasdata");
            string txtPath = Path.Combine(stagedAtlasDir, atlasName + ".txt");

            if (!File.Exists(binPath) || !File.Exists(txtPath))
            {
                error = $"核验失败：图集 {atlasName} 输出文件缺失（旧产物保持不变）。";
                return false;
            }

            var binInfo = new FileInfo(binPath);
            if (binInfo.Length == 0)
            {
                error = $"核验失败：图集 {atlasName}.sasdata 为空文件（旧产物保持不变）。";
                return false;
            }

            string[] lines = File.ReadAllLines(txtPath);
            if (lines.Length == 0)
            {
                error = $"核验失败：图集 {atlasName}.txt 没有任何条目（旧产物保持不变）。";
                return false;
            }

            long offset = 0;
            int entryCount = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("#")) continue; // 跳过 R-04 清单头（元数据行）

                string[] parts = lines[i].Split(',');
                if (parts.Length < 3 ||
                    !int.TryParse(parts[1], out int width) || width <= 0 ||
                    !int.TryParse(parts[2], out int height) || height <= 0)
                {
                    error = $"核验失败：图集 {atlasName}.txt 第 {i + 1} 行格式非法: {lines[i]}";
                    return false;
                }
                entryCount++;

                long length;
                if (useLZ4)
                {
                    if (parts.Length < 4 || !long.TryParse(parts[3], out length) || length <= 0)
                    {
                        error = $"核验失败：图集 {atlasName}.txt 第 {i + 1} 行压缩长度非法: {lines[i]}";
                        return false;
                    }
                }
                else
                {
                    length = ComputePaddedLength(width, height);
                }

                if (offset + length > binInfo.Length)
                {
                    error = $"核验失败：图集 {atlasName} 条目 {parts[0]} 越界（offset={offset}, length={length}, 文件={binInfo.Length}）。";
                    return false;
                }
                offset += length;
            }

            if (offset != binInfo.Length)
            {
                error = $"核验失败：图集 {atlasName}.sasdata 长度与条目总和不一致（条目合计={offset}, 文件={binInfo.Length}）。";
                return false;
            }

            if (entryCount == 0)
            {
                error = $"核验失败：图集 {atlasName}.txt 没有任何有效条目（旧产物保持不变）。";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>与 GetPaddedCompressedDataCPU 一致的 padded 数据长度计算。</summary>
        private static long ComputePaddedLength(int width, int height)
        {
            const int BlockBytes = 16;
            const int BlockSize = 4;

            int srcBlocksPerRow = (width + BlockSize - 1) / BlockSize;
            int srcBlockRows = (height + BlockSize - 1) / BlockSize;
            int destW = srcBlocksPerRow * BlockSize + Padding * 2;
            int destH = srcBlockRows * BlockSize + Padding * 2;
            return (long)(destW / BlockSize) * (destH / BlockSize) * BlockBytes;
        }

        /// <summary>
        /// 将核验通过的暂存产物提交到 StreamingAssets 目标目录：
        /// 内容一致的文件跳过覆盖（保留时间戳）；不再生成的旧产物（仅限本管线拥有的
        /// .sasdata/.txt 及其 .meta）被移除。
        /// </summary>
        private static void CommitStagedOutput(string stagedAtlasDir, string outputDir)
        {
            if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

            var stagedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string stagedFile in Directory.GetFiles(stagedAtlasDir))
            {
                string fileName = Path.GetFileName(stagedFile);
                stagedFileNames.Add(fileName);
                CommitStagedFile(stagedFile, Path.Combine(outputDir, fileName));
            }

            foreach (string existing in Directory.GetFiles(outputDir, "*.sasdata")
                         .Concat(Directory.GetFiles(outputDir, "*.txt")))
            {
                if (stagedFileNames.Contains(Path.GetFileName(existing))) continue;
                File.Delete(existing);
                string meta = existing + ".meta";
                if (File.Exists(meta)) File.Delete(meta);
            }
        }

        /// <summary>单文件原子提交：先写目标旁的 .tmp，再 Replace/Move 覆盖，避免半截文件。</summary>
        private static void CommitStagedFile(string stagedFile, string targetFile)
        {
            string targetDir = Path.GetDirectoryName(targetFile);
            if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

            if (File.Exists(targetFile) && FilesEqual(stagedFile, targetFile))
                return; // 内容一致：保留旧文件（含 .meta 与时间戳）

            string tempTarget = targetFile + ".tmp";
            File.Copy(stagedFile, tempTarget, true);
            if (File.Exists(targetFile))
                File.Replace(tempTarget, targetFile, null);
            else
                File.Move(tempTarget, targetFile);
        }

        private static bool FilesEqual(string a, string b)
        {
            var ia = new FileInfo(a);
            var ib = new FileInfo(b);
            if (ia.Length != ib.Length) return false;

            const int BufSize = 64 * 1024;
            byte[] ba = new byte[BufSize];
            byte[] bb = new byte[BufSize];
            using (var fa = new FileStream(a, FileMode.Open, FileAccess.Read))
            using (var fb = new FileStream(b, FileMode.Open, FileAccess.Read))
            {
                while (true)
                {
                    int ra = fa.Read(ba, 0, BufSize);
                    int rb = fb.Read(bb, 0, BufSize);
                    if (ra != rb) return false;
                    if (ra == 0) return true;
                    for (int i = 0; i < ra; i++)
                        if (ba[i] != bb[i]) return false;
                }
            }
        }

        private static void TryDeleteDirectory(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AtlasDataCompression] 清理暂存目录失败: {dir} ({e.Message})");
            }
        }

        private static bool HasTextures(DirectoryInfo dir)
        {
            string relativePath = GetRelativeAssetPath(dir.FullName);
            return AssetDatabase.FindAssets("t:Texture", new[] { relativePath }).Length > 0;
        }

        /// <summary>处理一个图集子目录，返回实际写入的纹理条目数（0 表示全部跳过）。</summary>
        private static int ProcessSubFolder(DirectoryInfo subDir, string outputDir, int maxTextureSize)
        {
            var cfg = DynamicAtlasConfig.Default;
            string relativePath = GetRelativeAssetPath(subDir.FullName);
            string[] guids = AssetDatabase.FindAssets("t:Texture", new[] { relativePath });

            var assetPaths = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .OrderBy(p => p)
                .ToList();

            if (assetPaths.Count == 0) return 0;

            string binPath = Path.Combine(outputDir, subDir.Name + ".sasdata");
            string txtPath = Path.Combine(outputDir, subDir.Name + ".txt");

            int entries = 0;
            using (FileStream fs = new FileStream(binPath, FileMode.Create))
            using (StreamWriter sw = new StreamWriter(txtPath, false, UTF8NoBOM))
            {
                // R-04 收尾：清单头记录 schema 版本与构建参数，运行时校验一致性。
                // 旧清单无此行时读取端按字段数自适应（保持向后兼容）。
                sw.WriteLine($"#v2,1,{(int)cfg.GetPlatformTextureFormat()},{cfg.padding},{(cfg.useLZ4Compression ? 1 : 0)}");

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
                        entries++;
                    }
                }
            }

            if (entries == 0)
            {
                // 没有任何条目：不留空壳产物
                if (File.Exists(binPath)) File.Delete(binPath);
                if (File.Exists(txtPath)) File.Delete(txtPath);
            }
            return entries;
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