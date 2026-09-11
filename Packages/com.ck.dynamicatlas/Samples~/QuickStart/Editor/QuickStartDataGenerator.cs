using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CK.DynamicAtlas.Samples.QuickStart.EditorTools
{
    /// <summary>
    /// Quick Start 数据生成器：程序化生成确定性小图（3 组 × 6 张 32×32），
    /// 调用核心压缩管线产出 <c>StreamingAssets/QuickStartAtlas/*.sasdata + .txt</c> 清单，
    /// 供 <see cref="QuickStartDemo"/> 运行时加载。
    /// <para>
    /// 全程确定性：固定尺寸、固定配色算法、固定命名，任何机器生成结果一致。
    /// 源图总量 ≪ 1 MiB（18 张 32×32 PNG），符合 Quick Start 资源预算。
    /// </para>
    /// 菜单：<c>Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data</c>。
    /// </summary>
    public static class QuickStartDataGenerator
    {
        public const string SourceRoot = "Assets/QuickStart/AtlasSrc";   // 源图根（分组子目录）
        public const string OutputSubDir = "QuickStartAtlas";            // StreamingAssets 输出子目录
        public const string AtlasPrefix = "qs_atlas_";

        private static readonly string[] GroupNames = { "ui", "icon", "fx" };
        private const int SpriteSize = 32;
        private const int SpritesPerGroup = 12;     // 6 张初始加载 + 6 张供重排填充（确定性触发高水位）

        [MenuItem("Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data", priority = 0)]
        public static void Generate()
        {
            // 1) 程序化生成确定性源图（按当前活跃平台设压缩格式，否则 CO-06 校验会跳过）
            int created = CreateSourceTextures();

            // 2) 指向专属源/输出目录，调用核心压缩管线（原子提交 + 逐条核验）
            var ecfg = CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default;
            string prevOverride = ecfg.atlasSourceDirectoryOverride;
            ecfg.atlasSourceDirectoryOverride = SourceRoot;

            // 运行时输出目录须与 QuickStartDemo 的 atlasBaseDirectory 一致
            var rcfg = CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default;
            string prevBase = rcfg.atlasBaseDirectory;
            string prevOut = rcfg.compressionOutputDirectory;
            rcfg.atlasBaseDirectory = OutputSubDir;
            rcfg.compressionOutputDirectory = OutputSubDir;

            bool ok = CK.DynamicAtlas.Editor.AtlasDataCompression.Execute();
            string err = CK.DynamicAtlas.Editor.AtlasDataCompression.LastError;

            // 还原（避免污染宿主全局配置）
            rcfg.atlasBaseDirectory = prevBase;
            rcfg.compressionOutputDirectory = prevOut;
            ecfg.atlasSourceDirectoryOverride = prevOverride;

            AssetDatabase.Refresh();
            if (ok)
                Debug.Log($"[QuickStart] 数据生成完成：{created} 张源图 → StreamingAssets/{OutputSubDir}/（原子提交）。可 Play QuickStart 场景。");
            else
                Debug.LogError($"[QuickStart] 数据生成失败：{err}");
        }

        /// <summary>生成确定性源纹理，返回生成数量。已存在则跳过（幂等）。</summary>
        private static int CreateSourceTextures()
        {
            bool androidActive = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            string platformName = androidActive ? "Android" : "Standalone";
            var targetFormat = androidActive ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.BC7;

            int created = 0;
            foreach (var group in GroupNames)
            {
                string atlasName = AtlasPrefix + group;
                string dir = $"{SourceRoot}/{atlasName}";
                Directory.CreateDirectory(dir);

                for (int i = 0; i < SpritesPerGroup; i++)
                {
                    string pngPath = $"{dir}/sprite_{i:D2}.png";
                    if (File.Exists(pngPath)) continue;

                    var tex = BuildDeterministicTexture(group, i);
                    File.WriteAllBytes(pngPath, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);

                    AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.isReadable = true;
                    importer.mipmapEnabled = false;
                    importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    {
                        name = platformName,
                        overridden = true,
                        format = targetFormat,
                        textureCompression = TextureImporterCompression.Compressed
                    });
                    importer.SaveAndReimport();
                    created++;
                }
            }
            return created;
        }

        /// <summary>确定性配色：按组与序号生成可区分的 32×32 渐变纹理。</summary>
        private static Texture2D BuildDeterministicTexture(string group, int index)
        {
            var tex = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[SpriteSize * SpriteSize];
            // 每组一个基色（ui=红 / icon=绿 / fx=蓝），index 决定亮度梯度
            Color32 baseColor = group == "ui" ? new Color32(220, 60, 60, 255)
                              : group == "icon" ? new Color32(60, 200, 90, 255)
                              : new Color32(70, 110, 230, 255);
            byte step = (byte)(index * 30);
            for (int y = 0; y < SpriteSize; y++)
                for (int x = 0; x < SpriteSize; x++)
                {
                    byte v = (byte)((x + y + step) % 256);
                    pixels[y * SpriteSize + x] = new Color32(
                        (byte)((baseColor.r + v) / 2),
                        (byte)((baseColor.g + v) / 2),
                        (byte)((baseColor.b + v) / 2), 255);
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
