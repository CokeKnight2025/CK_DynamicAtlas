using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace CK.DynamicAtlas.Demo.Editor
{
public class TraditionalAtlasTool
{
    private static string OutputABPath => CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default.testAssetBundleOutputPath;

    /// <summary>
    /// 功能1：以所选文件夹的子文件夹为单位搜集深层图片，同时把根目录的散图也打进单独图集
    /// </summary>
    [MenuItem("Assets/TestTools/1. 制作测试图集(包含子文件夹与根目录散图)", false, 1)]
    public static void PrepareTestAtlasForSubFolders()
    {
        string rootPath = GetSelectedFolderPath();
        if (string.IsNullOrEmpty(rootPath))
        {
            Debug.LogWarning("请先在 Project 窗口中选中一个目标根文件夹！");
            return;
        }

        rootPath = rootPath.Replace("\\", "/");
        Debug.Log($"[AtlasTest] 开始扫描根目录: {rootPath}");

        // 1. 获取所有的直接子文件夹
        string[] subDirs = Directory.GetDirectories(rootPath, "*", SearchOption.TopDirectoryOnly);
        int total = subDirs.Length;

        // 2. 遍历处理每个子文件夹模块（递归搜集内部所有深层图片）
        for (int i = 0; i < total; i++)
        {
            string modulePath = subDirs[i].Replace("\\", "/");
            EditorUtility.DisplayProgressBar("处理图集中", $"正在处理模块: {modulePath}", (float)i / (total + 1));

            // 传入 true，表示递归处理子文件夹里的深层图片
            ProcessModuleFolder(modulePath, true);
        }

        // 3. 处理根目录自身的散图（也就是没有放在次级目录里的图片）
        EditorUtility.DisplayProgressBar("处理图集中", $"正在处理根目录散落图片: {rootPath}", 1f);
        // 传入 false，表示只拿根目录第一层的图片，不去碰子目录里的图
        ProcessModuleFolder(rootPath, false);

        EditorUtility.ClearProgressBar();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[AtlasTest] 批量处理完毕！处理了 {total} 个子模块，并检查了根目录的散落图集。");
    }

    /// <summary>
    /// 功能2：打包测试 AssetBundle
    /// </summary>
    [MenuItem("Tools/Test/2. 打包所有测试 AssetBundle 与内存分析")]
    public static void BuildTestAssetBundles()
    {
        if (!Directory.Exists(OutputABPath))
        {
            Directory.CreateDirectory(OutputABPath);
        }
        else
        {
            Directory.Delete(OutputABPath, true);
            Directory.CreateDirectory(OutputABPath);
        }

        System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
        sw.Start();

        BuildPipeline.BuildAssetBundles(OutputABPath,
                                        BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
                                        EditorUserBuildSettings.activeBuildTarget);

        sw.Stop();
        AssetDatabase.Refresh();

        Debug.Log($"<color=green><b>[AtlasTest] 测试AB打包完成！耗时: {sw.ElapsedMilliseconds}ms</b></color>");

        DirectoryInfo dir = new DirectoryInfo(OutputABPath);
        FileInfo[] files = dir.GetFiles("*.bundle");
        long totalBytes = 0;

        foreach (FileInfo file in files)
        {
            totalBytes += file.Length;
            Debug.Log($"[AtlasTest] 图集包体: <b>{file.Name}</b> | 磁盘大小: <b>{(file.Length / 1024f):F2} KB</b>");
        }

        Debug.Log($"<color=yellow><b>[AtlasTest] 当前所有图集包总计磁盘占用: {(totalBytes / (1024f * 1024f)):F2} MB</b></color>");

        EditorUtility.RevealInFinder(OutputABPath);
    }

    // ==========================================
    // 核心处理逻辑
    // ==========================================

    /// <summary>
    /// 处理文件夹
    /// </summary>
    /// <param name="folderPath">目标文件夹路径</param>
    /// <param name="includeSubFolders">是否包含其内部子文件夹的文件。false用于提取根目录散图防止重复打包</param>
    private static void ProcessModuleFolder(string folderPath, bool includeSubFolders)
    {
        string[] imageGuids = AssetDatabase.FindAssets("t:Texture", new[] { folderPath });
        if (imageGuids.Length == 0) return;

        List<Object> spritesToPack = new List<Object>();

        foreach (string guid in imageGuids)
        {
            string imgPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");

            // ★ 核心改造：如果是处理根目录散图（includeSubFolders为false），则严格过滤，只打包直接在该目录下的图片
            if (!includeSubFolders)
            {
                string parentDir = Path.GetDirectoryName(imgPath).Replace("\\", "/");
                if (parentDir != folderPath) continue;
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(imgPath);
            if (tex == null) continue;

            TextureImporter importer = AssetImporter.GetAtPath(imgPath) as TextureImporter;

            if (importer != null)
            {
                bool needReimport = false;

                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.maxTextureSize = CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default.testAtlasMaxTextureSize;
                    needReimport = true;
                }

                needReimport |= SetPlatformFormat(importer, "Standalone", TextureImporterFormat.DXT5);
                needReimport |= SetPlatformFormat(importer, "Android", TextureImporterFormat.ASTC_4x4);
                needReimport |= SetPlatformFormat(importer, "iPhone", TextureImporterFormat.ASTC_4x4);

                if (needReimport) importer.SaveAndReimport();
            }

            Sprite spriteObj = AssetDatabase.LoadAssetAtPath<Sprite>(imgPath);
            if (spriteObj != null)
            {
                spritesToPack.Add(spriteObj);
            }
        }

        // 如果经过过滤后，这个目录下实际上没有任何 Sprite 需要打包，直接返回，不创建空图集
        if (spritesToPack.Count == 0) return;

        string folderName = Path.GetFileName(folderPath);
        string atlasPath = $"{folderPath}/{TraditionalAtlasManager.TestAtlasFileName}";
        SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
        if (atlas == null)
        {
            string existingPath = $"{folderPath}/{folderName}_TestAtlas.spriteatlas";
            atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(existingPath);
            if (atlas != null) atlasPath = existingPath;
        }

        if (atlas == null)
        {
            atlas = new SpriteAtlas();
            var ecfg = CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default;
            SpriteAtlasPackingSettings packingSettings = new SpriteAtlasPackingSettings()
            {
                blockOffset = ecfg.testAtlasBlockOffset,
                enableRotation = ecfg.testAtlasEnableRotation,
                enableTightPacking = ecfg.testAtlasEnableTightPacking,
                padding = ecfg.testAtlasPadding
            };
            atlas.SetPackingSettings(packingSettings);

            SpriteAtlasTextureSettings textureSettings = new SpriteAtlasTextureSettings()
            {
                readable = ecfg.testAtlasReadable,
                generateMipMaps = ecfg.testAtlasGenerateMipMaps,
                sRGB = ecfg.testAtlasSRGB,
                filterMode = ecfg.testAtlasFilterMode
            };
            atlas.SetTextureSettings(textureSettings);

            AssetDatabase.CreateAsset(atlas, atlasPath);
        }

        SpriteAtlasExtensions.Remove(atlas, atlas.GetPackables());
        SpriteAtlasExtensions.Add(atlas, spritesToPack.ToArray());

        SpriteAtlasUtility.PackAtlases(new SpriteAtlas[] { atlas }, EditorUserBuildSettings.activeBuildTarget);

        AssetImporter atlasImporter = AssetImporter.GetAtPath(atlasPath);
        if (atlasImporter != null)
        {
            string abName = $"test_atlas_atlas_{folderName.ToLowerInvariant()}";

            atlasImporter.assetBundleName = abName;
            atlasImporter.assetBundleVariant = "bundle";
        }
    }

    // ==========================================
    // 辅助方法
    // ==========================================

    private static bool SetPlatformFormat(TextureImporter importer, string platformName, TextureImporterFormat targetFormat)
    {
        TextureImporterPlatformSettings platformSettings = importer.GetPlatformTextureSettings(platformName);

        if (!platformSettings.overridden || platformSettings.format != targetFormat)
        {
            platformSettings.overridden = true;
            platformSettings.format = targetFormat;
            importer.SetPlatformTextureSettings(platformSettings);
            return true;
        }
        return false;
    }

    private static string GetSelectedFolderPath()
    {
        string path = "Assets";
        foreach (Object obj in Selection.GetFiltered(typeof(Object), SelectionMode.Assets))
        {
            path = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                path = Path.GetDirectoryName(path);
                break;
            }
            else if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                break;
            }
        }
        return path;
    }
}
}
