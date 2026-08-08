using UnityEditor;
using UnityEngine;
using CK.DynamicAtlas.Runtime;

public class CustomTextureImporter : AssetPostprocessor
{
    // 目标文件夹从 DynamicAtlasConfig.editorCompression.atlasSourceDirectory 读取，
    // 不再硬编码。路径必须以 "Assets/" 开头，且使用正斜杠 "/"
    // 默认指向已导入的 UPM Samples 图集目录：Assets/Samples/CK Dynamic Atlas/<version>/Test Scenes/Atlas
    private static string TargetFolder => DynamicAtlasConfig.Default.editorCompression.atlasSourceDirectory;

    void OnPreprocessTexture()
    {
        // 1. 检查导入的资源路径是否以目标文件夹开头
        if (!assetPath.StartsWith(TargetFolder))
        {
            return; // 如果不在目标文件夹内，则不进行处理
        }

        // 获取当前的 TextureImporter
        TextureImporter importer = (TextureImporter)assetImporter;
        if (importer == null) return;

        // 2. 根据平台设置不同的压缩格式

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