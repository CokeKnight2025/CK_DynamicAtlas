using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using CK.SAS;
using CK.DynamicAtlas.Runtime;

namespace CK.DynamicAtlas.Editor
{
    /// <summary>
    /// Production build hook for dynamic atlas data. This belongs to the core package
    /// so projects can build without importing a demo sample.
    /// </summary>
    public sealed class AtlasBuildPreprocess : IPreprocessBuildWithReport
    {
        public int callbackOrder => -10;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!DynamicAtlasEditorConfig.Default.enableBuildPreprocess)
                return;

            if (!AtlasDataCompression.Execute())
                throw new BuildFailedException("Dynamic Atlas 数据生成失败，已停止构建。原因: "
                    + (AtlasDataCompression.LastError ?? "未知"));

            string atlasPath = Path.Combine(Application.streamingAssetsPath,
                DynamicAtlasConfig.Default.compressionOutputDirectory);
            if (!Directory.Exists(atlasPath))
                throw new BuildFailedException($"Dynamic Atlas 输出目录不存在: {atlasPath}");

            // 固定覆盖方案：未完成标记存在 → 上次输出不完整，拒绝构建
            if (File.Exists(Path.Combine(atlasPath, AtlasDataLayout.IncompleteMarkerFileName)))
                throw new BuildFailedException(
                    $"Dynamic Atlas 数据集 {atlasPath} 存在未完成标记（{AtlasDataLayout.IncompleteMarkerFileName}）：上次生成未完整提交，请重新完整生成后再构建。");

            if (report.summary.platform == BuildTarget.Android)
                ConvertToAndroidManagedData(atlasPath);
        }

        /// <summary>
        /// C4 Android：按本次生成的清单（数据集目录内 AtlasManifest.txt）增量转换 SASManaged——
        /// 只同步本次生成的图集文件（内容一致跳过、多余的旧条目删除），
        /// 不整体删建 SASManaged，不清理非本次生成的文件（如其他工具链产物）。
        /// 固定目录布局：源为 <数据集>/<atlas>.sasdata，目标 SASManaged/<数据集>/<atlas>.sasdata.mp4。
        /// </summary>
        private static void ConvertToAndroidManagedData(string atlasPath)
        {
            string managedPath = Path.Combine(Application.streamingAssetsPath,
                StreamingAssetStream.ManagedDirectoryName);
            Directory.CreateDirectory(managedPath);

            string streamingRoot = Application.streamingAssetsPath.Replace("\\", "/").TrimEnd('/');
            var generatedDestinations = new List<string>();

            // 固定目录布局：数据集目录直接持有产物，无版本指针
            string sourceAtlasDir = atlasPath;

            foreach (string atlasName in ReadCurrentAtlasManifest())
            {
                string sourcePath = Path.Combine(sourceAtlasDir, atlasName + StreamingAssetStream.Extension);
                if (!File.Exists(sourcePath))
                    throw new BuildFailedException(
                        $"Android SAS 转换失败：清单条目 {atlasName} 对应的 .sasdata 文件缺失: {sourcePath}");

                string relativePath = sourcePath.Replace("\\", "/").Substring(streamingRoot.Length).TrimStart('/');
                string key = relativePath.Substring(0,
                    relativePath.Length - StreamingAssetStream.Extension.Length);
                string destinationPath = Path.Combine(managedPath,
                    key + StreamingAssetStream.Extension + ".mp4");

                if (!IsUpToDate(sourcePath, destinationPath))
                {
                    string destinationDir = Path.GetDirectoryName(destinationPath);
                    if (!Directory.Exists(destinationDir))
                        Directory.CreateDirectory(destinationDir);
                    File.Copy(sourcePath, destinationPath, true);
                }
                generatedDestinations.Add(destinationPath.Replace("\\", "/"));
            }

            if (generatedDestinations.Count == 0)
                throw new BuildFailedException("Android SAS 转换失败：本次没有生成任何图集数据。");

            // CO-03 修复：只回收「本工具上一次生成的、但本次未生成」的文件。
            // 追踪文件按数据集隔离（文件名带数据集目录名），避免 A/B 数据集依次生成时
            // 把另一数据集的产物误判为过期。追踪文件记录上一次生成的完整路径列表，
            // 避免按后缀匹配误删非管线产物。
            // 迁移说明：旧版共享追踪文件 .ck_last_generated.txt 可能误伤其他数据集产物；
            // 升级后请对每个数据集各执行一次完整生成，旧的共享追踪文件可人工删除。
            string datasetKey = SanitizeDatasetKey(DynamicAtlasConfig.Default.compressionOutputDirectory);
            string trackingFile = Path.Combine(managedPath, $".ck_last_generated_{datasetKey}.txt");
            var lastGenerated = File.Exists(trackingFile)
                ? new HashSet<string>(File.ReadAllLines(trackingFile), StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string prevPath in lastGenerated)
            {
                // 删除前验证路径仍在声明的 managed 目录内（防路径逃逸）。
                // 补尾部目录分隔符后再比较，避免 SASManagedBackup 等同前缀目录被误匹配。
                string fullPrev = Path.GetFullPath(prevPath).Replace("\\", "/").TrimEnd('/');
                string fullManaged = Path.GetFullPath(managedPath).Replace("\\", "/").TrimEnd('/') + "/";
                if (!fullPrev.StartsWith(fullManaged, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning($"[AtlasBuildPreprocess] 跳过路径逃逸的旧条目: {prevPath}");
                    continue;
                }

                if (!generatedDestinations.Contains(prevPath.Replace("\\", "/"))
                    && File.Exists(prevPath))
                {
                    File.Delete(prevPath);
                    string meta = prevPath + ".meta";
                    if (File.Exists(meta)) File.Delete(meta);
                }
            }

            // 更新追踪文件
            File.WriteAllLines(trackingFile, generatedDestinations);

            AssetDatabase.Refresh();
            Debug.Log($"[AtlasBuildPreprocess] Android SAS 数据已增量同步（{generatedDestinations.Count} 项）: {managedPath}");
        }

        /// <summary>读取本次压缩生成的图集清单（数据集固定目录内）；缺失或为空直接中止构建。</summary>
        private static List<string> ReadCurrentAtlasManifest()
        {
            var names = new List<string>();

            // 固定目录布局：清单位于数据集目录内，无版本指针
            string manifestPath = Path.Combine(Application.streamingAssetsPath,
                DynamicAtlasConfig.Default.compressionOutputDirectory,
                DynamicAtlasEditorConfig.Default.manifestFileName);

            if (!File.Exists(manifestPath))
                throw new BuildFailedException($"Android SAS 转换失败：图集清单不存在: {manifestPath}");

            foreach (string rawLine in File.ReadAllLines(manifestPath))
            {
                string line = rawLine.Trim();
                // 跳过清单头（#v2,...）
                if (line.Length > 0 && !line.StartsWith("#")) names.Add(line);
            }
            if (names.Count == 0)
                throw new BuildFailedException($"Android SAS 转换失败：图集清单为空: {manifestPath}");
            return names;
        }

        /// <summary>目标已存在且长度/时间与源一致时跳过拷贝（增量）。</summary>
        private static bool IsUpToDate(string sourcePath, string destinationPath)
        {
            if (!File.Exists(destinationPath)) return false;
            var src = new FileInfo(sourcePath);
            var dst = new FileInfo(destinationPath);
            return src.Length == dst.Length
                && src.LastWriteTimeUtc == dst.LastWriteTimeUtc;
        }

        /// <summary>
        /// 把数据集输出目录（如 "Atlas"、"QuickStartAtlas"）转成追踪文件名可用的稳定键：
        /// 目录分隔符与非法文件名字符替换为 '_'，保证每个数据集一份独立追踪文件。
        /// </summary>
        private static string SanitizeDatasetKey(string outputSubDir)
        {
            if (string.IsNullOrEmpty(outputSubDir)) return "default";
            var chars = outputSubDir.Replace('\\', '/').ToCharArray();
            var invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < chars.Length; i++)
                if (chars[i] == '/' || Array.IndexOf(invalid, chars[i]) >= 0)
                    chars[i] = '_';
            return new string(chars);
        }
    }
}