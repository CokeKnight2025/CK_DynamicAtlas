using CK.DynamicAtlas.Editor;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using CK.SAS;
using CK.SAS.Editor;

namespace CK.DynamicAtlas.Demo.Editor
{
public class AtlasPreBuildProcess : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    // 确保在打包极早期执行
    public int callbackOrder => -10;

    private string AtlasPath => Path.Combine(Application.streamingAssetsPath, CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default.atlasBaseDirectory);
    private string ManifestPath => Path.Combine(Application.streamingAssetsPath, CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default.manifestFileName);

    /// <summary>
    /// 打包前执行：生成最新图集 -> 导出总表 -> 处理/清理 SASData
    /// </summary>
    public void OnPreprocessBuild(BuildReport report)
    {
        // 构建预处理默认关闭：不使用动态图集的工程打包时完全无感。
        // 需要时请在 DynamicAtlasEditorConfig 中开启 enableBuildPreprocess。
        if (!CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default.enableBuildPreprocess)
            return;

        Debug.Log("[AtlasPreBuildProcess] 1. 开始自动生成压缩图集数据及总表...");

        // 强制重新生成所有数据（包括 AtlasManifest.txt 和 Atlas/*.sasdata）
        AtlasDataCompression.Execute();

        if (!Directory.Exists(AtlasPath))
        {
            // 源缺失时不中断打包，仅警告，避免打出"悄悄为空"的包
            Debug.LogWarning("[AtlasPreBuildProcess] 未发现 Atlas 数据目录（源图缺失或压缩未执行），已跳过图集数据注入。" +
                             "如需打包动态图集，请确认源图路径并开启构建预处理。");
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

                // 删除原始文件及 Meta
                //file.Delete();
                //DeleteMeta(file.FullName);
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
        return;
        Debug.Log("[AtlasPreBuildProcess] 3. 打包完成，执行最后清理...");

        // 清理目录
        if (Directory.Exists(AtlasPath))
        {
            Directory.Delete(AtlasPath, true);
            DeleteMeta(AtlasPath);
        }

        // 清理总表
        if (File.Exists(ManifestPath))
        {
            File.Delete(ManifestPath);
            DeleteMeta(ManifestPath);
        }

        AssetDatabase.Refresh();
        Debug.Log("[AtlasPreBuildProcess] 清理完成：StreamingAssets 目录已恢复整洁。");

        // 如果是测试模式（非出包），你可以根据需要在这里重新调用 Execute() 恢复 Editor 环境数据
        // AtlasDataCompression.Execute();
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