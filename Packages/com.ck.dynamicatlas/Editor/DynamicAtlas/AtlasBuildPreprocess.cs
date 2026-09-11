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

            if (report.summary.platform == BuildTarget.Android)
                ConvertToAndroidManagedData(atlasPath);
        }

        /// <summary>
        /// C4 Android：按本次生成的清单（AtlasManifest.txt）增量转换 SASManaged——
        /// 只同步本次生成的图集文件（内容一致跳过、多余的旧条目删除），
        /// 不整体删建 SASManaged，不清理非本次生成的文件（如其他工具链产物）。
        /// </summary>
        private static void ConvertToAndroidManagedData(string atlasPath)
        {
            string managedPath = Path.Combine(Application.streamingAssetsPath,
                StreamingAssetStream.ManagedDirectoryName);
            Directory.CreateDirectory(managedPath);

            string streamingRoot = Application.streamingAssetsPath.Replace("\\", "/").TrimEnd('/');
            var generatedDestinations = new List<string>();

            // CO-02：支持版本目录——若存在 .current 指针，则解析到版本目录读取产物
            string sourceAtlasDir = atlasPath;
            string pointerPath = Path.Combine(atlasPath, ".current");
            if (File.Exists(pointerPath))
            {
                string versionId = File.ReadAllText(pointerPath).Trim();
                string versionDir = Path.Combine(atlasPath, ".versions", versionId);
                if (Directory.Exists(versionDir))
                    sourceAtlasDir = versionDir;
            }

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
            // 追踪文件记录上一次生成的完整路径列表，避免按后缀匹配误删非管线产物。
            string trackingFile = Path.Combine(managedPath, ".ck_last_generated.txt");
            var lastGenerated = File.Exists(trackingFile)
                ? new HashSet<string>(File.ReadAllLines(trackingFile), StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string prevPath in lastGenerated)
            {
                // 删除前验证路径仍在声明的 managed 目录内（防路径逃逸）
                string fullPrev = Path.GetFullPath(prevPath);
                string fullManaged = Path.GetFullPath(managedPath);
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

        /// <summary>读取本次压缩生成的图集清单；缺失或为空直接中止构建。</summary>
        private static List<string> ReadCurrentAtlasManifest()
        {
            var names = new List<string>();
            string manifestPath = Path.Combine(Application.streamingAssetsPath,
                DynamicAtlasEditorConfig.Default.manifestFileName);

            // CO-02：支持版本目录——若存在 .current 指针，则解析到版本目录读取清单
            string atlasDir = Path.Combine(Application.streamingAssetsPath,
                DynamicAtlasConfig.Default.compressionOutputDirectory);
            string pointerPath = Path.Combine(atlasDir, ".current");
            if (File.Exists(pointerPath))
            {
                string versionId = File.ReadAllText(pointerPath).Trim();
                string versionManifest = Path.Combine(atlasDir, ".versions", versionId,
                    DynamicAtlasEditorConfig.Default.manifestFileName);
                if (File.Exists(versionManifest))
                    manifestPath = versionManifest;
            }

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
    }
}