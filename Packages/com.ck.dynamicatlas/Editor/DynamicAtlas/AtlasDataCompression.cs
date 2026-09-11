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

        // CO-02/CO-03：版本目录切换常量
        private const string VersionsDirName = ".versions";
        private const string CurrentPointerFileName = ".current";
        private const int MaxRetainedVersions = 3;

        [MenuItem("Tools/CK/DynamicAtlas/Compress Atlas Data (Fast GPU)")]
        public static bool Execute()
        {
            LastError = null;
            var cfg = DynamicAtlasConfig.Default;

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

            // CO-02/CO-03 原子提交：先写入版本子目录，核验通过后原子切换指针；
            // 任何失败都不触碰旧版本，也不按扩展名删除目标目录中的非管线文件。
            string versionId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string versionDir = Path.Combine(outputDir, VersionsDirName, versionId);

            try
            {
                Directory.CreateDirectory(versionDir);

                DirectoryInfo rootDir = new DirectoryInfo(sourceDir);
                DirectoryInfo[] subDirs = rootDir.GetDirectories();

                List<string> atlasNames = new List<string>();

                foreach (DirectoryInfo subDir in subDirs)
                {
                    if (!HasTextures(subDir)) continue;

                    int entries = ProcessSubFolder(subDir, versionDir, cfg.compressionMaxTextureSize);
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
                    return FailAndCleanupVersion("源目录中没有可导出的图集纹理，已中止（旧产物保持不变）。", versionDir);

                // 清单写入版本目录内（与产物同目录，不覆盖 StreamingAssets 根 manifest）
                string versionManifestPath = Path.Combine(versionDir,
                    DynamicAtlasEditorConfig.Default.manifestFileName);

                // CO-06：写入清单头（#v2,schemaVersion,textureFormat,padding,useLZ4），
                // 供运行时 AtlasDataLoader 校验清单与配置一致性。
                TextureFormat targetFormat = cfg.GetPlatformTextureFormat();
                string headerLine = $"#v2,2,{(int)targetFormat},{cfg.padding},{(cfg.useLZ4Compression ? 1 : 0)}";

                var manifestLines = new List<string> { headerLine };
                manifestLines.AddRange(atlasNames);
                File.WriteAllLines(versionManifestPath, manifestLines.ToArray(), UTF8NoBOM);

                // 逐条核验：offset/length 合法、文件非空。任一失败即中止，不触碰旧版本。
                foreach (string atlasName in atlasNames)
                {
                    string error;
                    if (!ValidateStagedAtlas(versionDir, atlasName, cfg.useLZ4Compression, out error))
                        return FailAndCleanupVersion(error, versionDir);
                }

                // 核验通过：原子切换版本指针，回收超出保留数的旧版本。
                CommitVersion(outputDir, versionDir, versionId);

                // 兼容：同步根 manifest 供旧路径消费（内容从版本目录复制）
                CommitStagedFile(versionManifestPath, finalManifestPath);

                Debug.Log(LocalizationText.Instance.GetFormat(LogKeys.AtlasManifestGenerated, finalManifestPath));

                AssetDatabase.Refresh();
                Debug.Log(LocalizationText.Instance.Get(LogKeys.CompressionCompleted));
                return true;
            }
            catch (Exception e)
            {
                return FailAndCleanupVersion($"压缩流程异常，已中止（旧产物保持不变）: {e.Message}", versionDir);
            }
        }

        private static bool Fail(string message)
        {
            LastError = message;
            Debug.LogError("[AtlasDataCompression] " + message);
            return false;
        }

        /// <summary>失败时清理未提交的新版本目录，不触碰旧版本与非管线文件。</summary>
        private static bool FailAndCleanupVersion(string message, string versionDir)
        {
            TryDeleteDirectory(versionDir);
            return Fail(message);
        }

        /// <summary>
        /// CO-02/CO-03：原子提交——写入版本指针文件，回收超出保留数的旧版本目录。
        /// 指针文件写入是最后一步：之前的所有产物已在版本目录内核验通过。
        /// 任何失败都不会出现新旧混合——旧版本目录仍完整，新版本目录整体删除。
        /// </summary>
        private static void CommitVersion(string outputDir, string versionDir, string versionId)
        {
            string pointerPath = Path.Combine(outputDir, CurrentPointerFileName);

            // 1. 写指针文件（原子：先写临时文件再替换）
            string tempPointer = pointerPath + ".tmp";
            File.WriteAllText(tempPointer, versionId, UTF8NoBOM);
            if (File.Exists(pointerPath))
                File.Replace(tempPointer, pointerPath, null);
            else
                File.Move(tempPointer, pointerPath);

            // 2. 回收旧版本（只保留最近 N 个，含当前）
            string versionsRoot = Path.Combine(outputDir, VersionsDirName);
            if (!Directory.Exists(versionsRoot)) return;

            var versionDirs = Directory.GetDirectories(versionsRoot)
                .OrderByDescending(d => Directory.GetCreationTimeUtc(d))
                .ToList();

            for (int i = MaxRetainedVersions; i < versionDirs.Count; i++)
            {
                TryDeleteDirectory(versionDirs[i]);
                Debug.Log($"[AtlasDataCompression] 回收旧版本: {Path.GetFileName(versionDirs[i])}");
            }
        }

        /// <summary>获取当前版本目录（运行时 AtlasDataLoader 使用）。</summary>
        public static string ResolveCurrentVersionDir(string outputDir)
        {
            string pointerPath = Path.Combine(outputDir, CurrentPointerFileName);
            if (!File.Exists(pointerPath)) return outputDir; // 无版本目录：兼容旧布局

            string versionId = File.ReadAllText(pointerPath).Trim();
            string versionDir = Path.Combine(outputDir, VersionsDirName, versionId);
            return Directory.Exists(versionDir) ? versionDir : outputDir;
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
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split(',');
                if (parts.Length < 3 ||
                    !int.TryParse(parts[1], out int width) || width <= 0 ||
                    !int.TryParse(parts[2], out int height) || height <= 0)
                {
                    error = $"核验失败：图集 {atlasName}.txt 第 {i + 1} 行格式非法: {lines[i]}";
                    return false;
                }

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
        /// CO-02/CO-03 废弃：版本目录切换后不再逐文件替换+按扩展名清理。
        /// 旧版本目录由 CommitVersion 整体回收，目标目录中的非管线文件不受影响。
        /// 保留此方法仅为兼容，新代码不再调用。
        /// </summary>
        [System.Obsolete("版本目录切换后不再使用，由 CommitVersion 替代")]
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

            // CO-03 修复：不再按扩展名删除非管线文件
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
                foreach (string path in assetPaths)
                {
                    Texture2D sourceTex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (sourceTex == null) continue;

                    if (!IsSupportedFormat(sourceTex.format))
                    {
                        Debug.LogWarning(LocalizationText.Instance.GetFormat(LogKeys.UnsupportedFormat, sourceTex.name, sourceTex.format));
                        continue;
                    }

                    // CO-06：源纹理真实格式必须与目标平台格式一致，否则打包后像素错误。
                    // 不实施转码——要求源纹理已导入为目标格式。
                    TextureFormat targetFormat = cfg.GetPlatformTextureFormat();
                    if (sourceTex.format != targetFormat)
                    {
                        Debug.LogWarning($"[AtlasDataCompression] 跳过 {sourceTex.name}：" +
                            $"源格式 {sourceTex.format} ≠ 目标格式 {targetFormat}。" +
                            "请将纹理导入设置改为目标格式后重试。");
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