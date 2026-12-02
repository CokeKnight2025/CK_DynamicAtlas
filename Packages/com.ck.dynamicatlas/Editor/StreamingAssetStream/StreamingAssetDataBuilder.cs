#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using CK.SAS;

namespace CK.SAS.Editor
{
/// <summary>
/// SASData 统一构建管线。所有流加载数据的生成必须从此接口“过一手”。
/// </summary>
public static class SASDataBuilder
{
    // 强制把所有流数据固定在一个统一的隔离文件夹中，方便管理和清理
    

    /// <summary>
    /// 创建或覆盖一个流加载数据文件
    /// </summary>
    /// <param name="relativePathWithoutExt">相对 Managed 目录的路径（不带后缀），例如 "Maps/Level1"</param>
    /// <param name="data">二进制数据</param>
    public static void CreateSASData(string relativePathWithoutExt, byte[] data)
    {
        if (string.IsNullOrEmpty(relativePathWithoutExt))
        {
            Debug.LogError("[SASDataBuilder] 路径不能为空！");
            return;
        }

        string baseDir = Path.Combine(Application.streamingAssetsPath, StreamingAssetStream.ManagedDirectoryName);

        // 核心逻辑：自动嗅探当前是否正在打包 Android
        bool isBuildingAndroid = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;

        // 组装后缀：Android 打包时强制带上 .mp4 防压缩
        string extension = StreamingAssetStream.Extension; // ".sasdata"
        if (isBuildingAndroid)
        {
            extension += ".mp4";
        }

        string fullPath = ResolveOutputPath(baseDir, relativePathWithoutExt + extension);

        // 确保父级目录存在
        string dirName = Path.GetDirectoryName(fullPath);
        if (!Directory.Exists(dirName))
        {
            Directory.CreateDirectory(dirName);
        }

        // 写入数据
        File.WriteAllBytes(fullPath, data);

        // 如果是在编辑器平时操作而非静默打包期，可能需要刷新
        // 注意：如果在批处理打包循环中频繁调用，可由外部统一调用 AssetDatabase.Refresh()
        AssetDatabase.ImportAsset(GetAssetPath(fullPath), ImportAssetOptions.ForceUpdate);
    }

    /// <summary>
    /// 辅助方法：如果业务端已经有了一个生成好的文件，只做拷贝收口
    /// </summary>
    public static void CopyToSASData(string sourceFilePath, string relativePathWithoutExt)
    {
        if (File.Exists(sourceFilePath))
        {
            byte[] data = File.ReadAllBytes(sourceFilePath);
            CreateSASData(relativePathWithoutExt, data);
        }
    }

    /// <summary>
    /// 辅助方法：清理所有生成的管线数据（可在打包结束后调用）
    /// </summary>
    public static void CleanAllManagedData()
    {
        string baseDir = Path.Combine(Application.streamingAssetsPath, StreamingAssetStream.ManagedDirectoryName);
        if (Directory.Exists(baseDir))
        {
            Directory.Delete(baseDir, true);
            string metaFile = baseDir + ".meta";
            if (File.Exists(metaFile)) File.Delete(metaFile);
            AssetDatabase.Refresh();
        }
    }

    private static string ResolveOutputPath(string baseDir, string relativePath)
    {
        if (Path.IsPathRooted(relativePath))
            throw new ArgumentException("SAS output requires a relative path.", nameof(relativePath));

        string root = Path.GetFullPath(baseDir) + Path.DirectorySeparatorChar;
        string assetRoot = Path.GetFullPath(Application.dataPath);
        string fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var comparison = Application.platform == RuntimePlatform.WindowsEditor
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!fullPath.StartsWith(root, comparison))
            throw new ArgumentException("SAS output must stay inside the managed directory.", nameof(relativePath));

        for (string path = fullPath; !string.Equals(path, assetRoot, comparison); path = Path.GetDirectoryName(path))
        {
            if (string.IsNullOrEmpty(path))
                throw new IOException("The SAS output directory must be inside Assets.");
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("SAS output paths cannot contain symbolic links or junctions.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        return fullPath;
    }

    private static string GetAssetPath(string fullPath)
    {
        return "Assets/" + fullPath.Substring(Path.GetFullPath(Application.dataPath).Length + 1).Replace('\\', '/');
    }
}
}
#endif
