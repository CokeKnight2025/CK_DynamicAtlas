using CK.StreamingAssetStream;
using CK.StreamingAssetStream.Editor;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CK.DynamicAtlas.Editor
{
    public class AtlasPreBuildProcess : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        // 确保在打包极早期执行
        public int callbackOrder => -10;

        private string AtlasPath => Path.Combine(Application.streamingAssetsPath, "Atlas");
        private string ManifestPath => Path.Combine(Application.streamingAssetsPath, "AtlasManifest.txt");

        /// <summary>
        /// 打包前执行：生成最新图集 -> 导出总表 -> 处理/清理 SASData
        /// </summary>
        public void OnPreprocessBuild(BuildReport report)
        {
            Debug.Log("[AtlasPreBuildProcess] 1. 开始自动生成压缩图集数据及总表...");

            // 强制重新生成所有数据（包括 AtlasManifest.txt 和 Atlas/*.sasdata）
            AtlasDataCompression.Execute();

            if (!Directory.Exists(AtlasPath))
            {
                Debug.LogWarning("[AtlasPreBuildProcess] 未发现 Atlas 目录，跳过后续处理。");
                return;
            }

            // Android 平台特殊处理：将 StreamingAssets 下的文件转存并剔除
            if (report.summary.platform == BuildTarget.Android)
            {
                Debug.Log("[AtlasPreBuildProcess] 2. 检测到 Android 平台，开始执行文件转换与剔除...");

                // --- A. 处理图集子文件 ---
                DirectoryInfo info = new DirectoryInfo(AtlasPath);
                // 这里使用你定义的 GameIO.Extension (假设为 .sasdata)
                FileInfo[] files = info.GetFiles("*" + StreamingAssetStream.Extension, SearchOption.AllDirectories);

                string streamingPathStr = Application.streamingAssetsPath.Replace("\\", "/");

                foreach (var file in files)
                {
                    string fullPath = file.FullName.Replace("\\", "/");
                    string relativePath = fullPath.Replace(streamingPathStr, "");
                    if (relativePath.StartsWith("/")) relativePath = relativePath.Substring(1);

                    // 去掉后缀作为标识符
                    string dataKey = relativePath.Replace(StreamingAssetStream.Extension, "");

                    byte[] data = File.ReadAllBytes(file.FullName);
                    SASDataBuilder.CreateSASData(dataKey, data);

                    // 删除原始文件及 Meta，避免 .sasdata 与 SASManaged 中的 .mp4 双份数据同时进入 APK
                    file.Delete();
                    DeleteMeta(file.FullName);
                }

                // 刷新数据库，确保 Unity 打包时不会包含已删除的文件
                AssetDatabase.Refresh();
            }
            else
            {
                Debug.Log("[AtlasPreBuildProcess] 非 Android 平台，保留原始文件用于测试/运行。");
            }
        }

        /// <summary>
        /// 打包后执行：清理构建现场
        /// </summary>
        public void OnPostprocessBuild(BuildReport report)
        {
            // Android 的原始 .sasdata 已在 Preprocess 中转存并删除；此处保留钩子用于后续清理策略扩展。
        }

        private void DeleteMeta(string assetPath)
        {
            string metaPath = assetPath + ".meta";
            if (File.Exists(metaPath))
            {
                File.Delete(metaPath);
            }
        }
    }
}
