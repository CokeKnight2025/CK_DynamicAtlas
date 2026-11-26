using System;
using UnityEditor;
using UnityEngine;

namespace CK.DynamicAtlas.Demo.Editor
{
public class CustomTextureImporter : AssetPostprocessor
{
    public override uint GetVersion() => 1;

    // 目标文件夹从 Editor 配置读取（默认 "Assets/Atlas"，须以 "Assets/" 开头、用正斜杠）
    private static string TargetFolder => CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default.textureImporterTargetFolder;

    void OnPreprocessTexture()
    {
        // 同时覆盖用户图集目录和两种 Package Manager Sample 导入布局。
        bool isConfiguredTarget = assetPath.StartsWith(TargetFolder, StringComparison.Ordinal);
        bool isSampleTarget = assetPath.IndexOf("/DynamicAtlasDemo/Atlas/", StringComparison.Ordinal) >= 0 ||
                              assetPath.IndexOf("/Dynamic Atlas Demo/Atlas/", StringComparison.Ordinal) >= 0;
        if (!isConfiguredTarget && !isSampleTarget)
        {
            return;
        }

        // 获取当前的 TextureImporter
        TextureImporter importer = (TextureImporter)assetImporter;
        if (importer == null) return;

        // Unity 仅在关闭 NPOT 缩放时为非二次幂 Sprite 保留可供 SpriteAtlas 引用的子资源。
        importer.npotScale = importer.textureType == TextureImporterType.Sprite
            ? TextureImporterNPOTScale.None
            : TextureImporterNPOTScale.ToNearest;

        // 根据平台设置不同的压缩格式

        // Standalone (PC/Mac/Linux) -> DXT5
        SetPlatformTextureSettings(importer, "Standalone", TextureImporterFormat.DXT5);

        // Android -> ASTC 4x4
        SetPlatformTextureSettings(importer, "Android", TextureImporterFormat.ASTC_4x4);

        // iOS -> ASTC 4x4 (注意：在 Unity 的内部字符串中，iOS 平台被称为 "iPhone")
        SetPlatformTextureSettings(importer, "iPhone", TextureImporterFormat.ASTC_4x4);
    }

    /// <summary>
    /// 辅助方法：配置并应用特定平台的贴图覆盖设置
    /// </summary>
    /// <param name="importer">当前的 TextureImporter</param>
    /// <param name="platformName">平台名称 ("Standalone", "Android", "iPhone" 等)</param>
    /// <param name="format">目标压缩格式</param>
    private void SetPlatformTextureSettings(TextureImporter importer, string platformName, TextureImporterFormat format)
    {
        // 获取该平台的现有设置（如果没有则会返回默认的空设置）
        TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platformName);

        // 开启 "Override for [Platform]" 选项
        settings.overridden = true;

        // 设置具体的压缩格式
        settings.format = format;

        // 将修改后的设置应用回 Importer
        importer.SetPlatformTextureSettings(settings);
    }
}
}
