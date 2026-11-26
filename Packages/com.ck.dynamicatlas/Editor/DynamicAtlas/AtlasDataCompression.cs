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

        /// <summary>未完成标记文件名（定义见 Runtime 共享常量 <see cref="AtlasDataLayout.IncompleteMarkerFileName"/>）。</summary>
        public const string IncompleteMarkerFileName = AtlasDataLayout.IncompleteMarkerFileName;

        [MenuItem("Tools/CK/DynamicAtlas/Compress Atlas Data (Fast GPU)")]
        public static bool Execute()
        {
            string sourceDir = ResolveSourceDir();
            string outputSubDir = DynamicAtlasConfig.Default.compressionOutputDirectory;
            return Execute(sourceDir, outputSubDir);
        }

        /// <summary>
        /// 固定目录覆盖生成：源目录 → StreamingAssets/&lt;outputSubDir&gt;/ 固定布局
        /// （AtlasManifest.txt + &lt;atlas&gt;.txt + &lt;atlas&gt;.sasdata，各数据集持有自己的索引）。
        /// 流程：暂存生成 → 全量输入/产物校验 → 覆盖前标未完成 → 逐文件原子覆盖 →
        /// 按旧索引清理本工具上一轮生成但本轮不再需要的条目 → 最后写索引并删除未完成标记。
        /// 校验失败不动正式产物；覆盖阶段 IO 失败明确返回 false（LastError），
        /// 保留未完成标记，要求重新完整生成。不支持活跃加载期间覆盖。
        /// </summary>
        public static bool Execute(string sourceDir, string outputSubDir)
        {
            LastError = null;
            var cfg = DynamicAtlasConfig.Default;

            // 生成是离线/构建前操作：Play 或进入 Play 期间拒绝
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return Fail("Play 模式下禁止生成图集数据：请先退出 Play，停止并释放 Loader/Manager 后再生成。");

            if (string.IsNullOrEmpty(outputSubDir))
                return Fail("输出子目录为空（compressionOutputDirectory 未配置）。");

            string outputDir = Path.Combine(Application.streamingAssetsPath, outputSubDir);

            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                LastError = LocalizationText.Instance.GetFormat(LogKeys.TargetFolderNotFound, sourceDir);
                Debug.LogError(LastError);
                return false;
            }

            // 一次性暂存目录（同卷，结束后清理，不保留历史副本）
            string stagingDir = Path.Combine(Application.streamingAssetsPath,
                ".DAStaging_" + Guid.NewGuid().ToString("N").Substring(0, 8));

            try
            {
                Directory.CreateDirectory(stagingDir);

                DirectoryInfo rootDir = new DirectoryInfo(sourceDir);
                DirectoryInfo[] subDirs = rootDir.GetDirectories();

                List<string> atlasNames = new List<string>();
                List<string> errors = new List<string>();

                foreach (DirectoryInfo subDir in subDirs)
                {
                    if (!HasTextures(subDir)) continue;

                    int entries = ProcessSubFolder(subDir, stagingDir, cfg.compressionMaxTextureSize, errors);
                    if (entries > 0)
                        atlasNames.Add(subDir.Name);
                }

                // R17-09：任一输入未通过完整性与格式校验 → 覆盖前整批拒绝，正式产物不动
                if (errors.Count > 0)
                    return Fail("输入校验失败，已中止本次生成（正式产物保持不变）：\n - " + string.Join("\n - ", errors));

                if (atlasNames.Count == 0)
                    return Fail("源目录中没有可导出的图集纹理，已中止（正式产物保持不变）。");

                // 清单写入暂存目录内（与产物同目录；各数据集持有自己的索引，不再覆写根总表）
                string stagedManifestPath = Path.Combine(stagingDir,
                    DynamicAtlasEditorConfig.Default.manifestFileName);

                // 清单头（#v2,schemaVersion,textureFormat,padding,useLZ4），供运行时校验一致性
                TextureFormat targetFormat = cfg.GetPlatformTextureFormat();
                string headerLine = $"#v2,2,{(int)targetFormat},{cfg.padding},{(cfg.useLZ4Compression ? 1 : 0)}";

                var manifestLines = new List<string> { headerLine };
                manifestLines.AddRange(atlasNames);
                File.WriteAllLines(stagedManifestPath, manifestLines.ToArray(), UTF8NoBOM);

                // 逐条核验：offset/length 合法、文件非空。任一失败即中止，不触碰正式产物。
                foreach (string atlasName in atlasNames)
                {
                    string error;
                    if (!ValidateStagedAtlas(stagingDir, atlasName, cfg.useLZ4Compression, out error))
                        return Fail(error);
                }

                // ── 覆盖阶段：先标未完成，全部成功后才删除标记 ──
                Directory.CreateDirectory(outputDir);
                string markerPath = Path.Combine(outputDir, IncompleteMarkerFileName);
                File.WriteAllText(markerPath,
                    $"incomplete since {DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}Z；本次输出未完整提交，请重新完整生成。", UTF8NoBOM);

                // 读取本数据集旧索引（覆盖前），用于只清理本工具上一轮生成的条目
                string datasetManifestPath = Path.Combine(outputDir,
                    DynamicAtlasEditorConfig.Default.manifestFileName);
                var previousAtlases = ReadManifestAtlasNames(datasetManifestPath);

                try
                {
                    // 1. 逐文件原子覆盖数据产物（内容一致跳过，保留 .meta 与时间戳）
                    foreach (string stagedFile in Directory.GetFiles(stagingDir))
                    {
                        string fileName = Path.GetFileName(stagedFile);
                        if (fileName == DynamicAtlasEditorConfig.Default.manifestFileName) continue; // 索引最后提交
                        CommitStagedFile(stagedFile, Path.Combine(outputDir, fileName));
                    }

                    // 2. 清理本工具上一轮生成、本轮不再需要的条目（仅按旧索引列出的自有文件）
                    PruneStaleOutputs(outputDir, previousAtlases, atlasNames);

                    // 3. 最后提交本数据集索引
                    CommitStagedFile(stagedManifestPath, datasetManifestPath);
                }
                catch (Exception e)
                {
                    // 覆盖未完成：保留未完成标记，要求重新完整生成；不宣称旧产物完整不变
                    return Fail($"覆盖阶段 IO 失败，本次输出未完成（已保留未完成标记，请重新完整生成）: {e.Message}");
                }

                File.Delete(markerPath);

                Debug.Log(LocalizationText.Instance.GetFormat(LogKeys.AtlasManifestGenerated, datasetManifestPath));

                AssetDatabase.Refresh();
                Debug.Log(LocalizationText.Instance.Get(LogKeys.CompressionCompleted));
                return true;
            }
            catch (Exception e)
            {
                return Fail($"压缩流程异常，已中止: {e.Message}");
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

        /// <summary>读取本数据集索引中的图集名（跳过清单头与注释）；文件缺失时返回空列表。</summary>
        private static List<string> ReadManifestAtlasNames(string manifestPath)
        {
            var names = new List<string>();
            if (!File.Exists(manifestPath)) return names;
            foreach (string line in File.ReadAllLines(manifestPath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                names.Add(line.Trim());
            }
            return names;
        }

        /// <summary>
        /// 只删除本工具上一轮生成（旧索引列出）而本轮不再需要的条目文件及其 .meta；
        /// 不按扩展名扫描，不触碰用户文件与其他数据集产物。
        /// 防护：旧索引可能被手工改坏——只接受生成器可产生的单级图集名
        /// （不含目录分隔符、不含 ".."），且删除前确认规范化路径仍位于本数据集目录内，
        /// "../sentinel" 之类的条目一律跳过并告警。
        /// </summary>
        private static void PruneStaleOutputs(string outputDir, List<string> previousAtlases, List<string> currentAtlases)
        {
            var current = new HashSet<string>(currentAtlases, StringComparer.OrdinalIgnoreCase);
            // 补尾部目录分隔符，避免 "AtlasBackup" 等同前缀目录被误匹配。
            string fullOutputRoot = Path.GetFullPath(outputDir).Replace("\\", "/").TrimEnd('/') + "/";

            foreach (string atlasName in previousAtlases)
            {
                if (current.Contains(atlasName)) continue;

                if (!IsGeneratorProducedAtlasName(atlasName))
                {
                    Debug.LogWarning($"[AtlasDataCompression] 跳过非法旧索引条目（非单级图集名，可能越出数据集）: {atlasName}");
                    continue;
                }

                foreach (string ext in new[] { ".txt", ".sasdata" })
                {
                    string path = Path.Combine(outputDir, atlasName + ext);
                    string fullPath = Path.GetFullPath(path).Replace("\\", "/");
                    if (!fullPath.StartsWith(fullOutputRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogWarning($"[AtlasDataCompression] 跳过路径逃逸的旧条目: {path}");
                        continue;
                    }
                    if (File.Exists(path)) File.Delete(path);
                    string meta = path + ".meta";
                    if (File.Exists(meta)) File.Delete(meta);
                }
                Debug.Log($"[AtlasDataCompression] 清理本工具过期条目: {atlasName}");
            }
        }

        /// <summary>只接受生成器可产生的单级图集名：非空、无目录分隔符、无 ".."，且不含非法文件名字符。</summary>
        private static bool IsGeneratorProducedAtlasName(string atlasName)
        {
            if (string.IsNullOrWhiteSpace(atlasName)) return false;
            if (atlasName.IndexOf('/') >= 0 || atlasName.IndexOf('\\') >= 0) return false;
            if (atlasName.Contains("..")) return false;
            return atlasName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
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

        /// <summary>
        /// 处理一个图集子目录，返回实际写入的纹理条目数（0 表示全部跳过）。
        /// R17-09：任何输入未通过校验（格式不支持/与目标平台格式不匹配/超尺寸）
        /// 不再静默剔除——统一追加到 errors，由 Execute 在覆盖前整批拒绝。
        /// </summary>
        private static int ProcessSubFolder(DirectoryInfo subDir, string outputDir, int maxTextureSize, List<string> errors)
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

                    if (sourceTex.width > maxTextureSize - Padding * 2 || sourceTex.height > maxTextureSize - Padding * 2)
                    {
                        errors.Add($"{subDir.Name}/{sourceTex.name}: 尺寸 {sourceTex.width}x{sourceTex.height} 超过限制（最大 {maxTextureSize - Padding * 2}，含 padding {Padding * 2}）");
                        continue;
                    }

                    TextureFormat targetFormat = cfg.GetPlatformTextureFormat();
                    byte[] blocks = ReadCompressedBlocks(sourceTex, path, targetFormat);
                    if (blocks == null)
                    {
                        errors.Add($"{subDir.Name}/{sourceTex.name}: 无法从源格式 {sourceTex.format} 生成目标格式 {targetFormat}，请检查平台导入设置");
                        continue;
                    }
                    byte[] paddedData = GetPaddedCompressedDataCPU(sourceTex, targetFormat, blocks);
                    if (paddedData == null)
                    {
                        errors.Add($"{subDir.Name}/{sourceTex.name}: 压缩数据长度与纹理尺寸不匹配");
                        continue;
                    }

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

        private static byte[] ReadCompressedBlocks(Texture2D source, string path, TextureFormat targetFormat)
        {
            if (!IsSupportedFormat(targetFormat)) return null;
            if (source.format == targetFormat) return source.GetRawTextureData();

            // Unity may fall back to RGB(A) for a Sprite whose dimensions are not block-aligned.
            // Preserve the Sprite subasset and its logical dimensions; align only the export buffer.
            if ((source.width % 4 == 0 && source.height % 4 == 0) ||
                (source.format != TextureFormat.RGBA32 && source.format != TextureFormat.RGB24 &&
                 source.format != TextureFormat.ARGB32))
                return null;

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || importer.textureType != TextureImporterType.Sprite) return null;
            var group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
            string platform = group == BuildTargetGroup.iOS ? "iPhone" : group.ToString();
            var settings = importer.GetPlatformTextureSettings(platform);
            if (!settings.overridden || (int)settings.format != (int)targetFormat) return null;

            int width = (source.width + 3) & ~3;
            int height = (source.height + 3) & ~3;
            // Read the imported mip-zero bytes just as for the compressed fast path.
            // This avoids enabling Read/Write on the user's Sprite or reimporting it.
            byte[] raw = source.GetRawTextureData();
            int bytesPerPixel = source.format == TextureFormat.RGB24 ? 3 : 4;
            int rowBytes = source.width * bytesPerPixel;
            if (raw.Length < rowBytes * source.height) return null;
            var aligned = new Texture2D(width, height, source.format, false);
            try
            {
                var alignedPixels = new byte[width * height * bytesPerPixel];
                for (int y = 0; y < source.height; y++)
                    Buffer.BlockCopy(raw, y * rowBytes, alignedPixels, y * width * bytesPerPixel, rowBytes);
                aligned.LoadRawTextureData(alignedPixels);
                aligned.Apply(false);
                EditorUtility.CompressTexture(aligned, targetFormat, TextureCompressionQuality.Normal);
                return aligned.format == targetFormat ? aligned.GetRawTextureData() : null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(aligned);
            }
        }

        private static byte[] GetPaddedCompressedDataCPU(Texture2D source, TextureFormat format, byte[] srcData)
        {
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

            int expectedSrcBytes = srcBlocksPerRow * srcBlockRows * BlockBytes;
            if (srcData.Length != expectedSrcBytes)
            {
                Debug.LogError(LocalizationText.Instance.GetFormat(LogKeys.DataSizeMismatch, source.name, srcData.Length, expectedSrcBytes));
                return null;
            }

            byte[] destData = new byte[destBlocksPerRow * (destH / BlockSize) * BlockBytes];

            byte[] transparentBlock = null;

            switch (format)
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
