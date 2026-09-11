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
            {
                string versionId = File.Exists(System.IO.Path.Combine(Application.streamingAssetsPath, OutputSubDir, ".current"))
                    ? File.ReadAllText(System.IO.Path.Combine(Application.streamingAssetsPath, OutputSubDir, ".current")).Trim()
                    : "(unknown)";
                string reuseNote = created == 0
                    ? "源图无变化，复用已有（0 新建）"
                    : $"新建 {created} 张源图";
                Debug.Log($"[QuickStart] 数据生成完成：{reuseNote}；已将全部源图压缩提交到 StreamingAssets/{OutputSubDir}/（版本 {versionId}）。可 Play QuickStart 场景。");
            }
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

                    // 幂等判据用 PNG 内容哈希（不依赖 meta 的 userData/类型，那些字段在
                    // 旧导入残留或编辑器编译滞后时不可靠）。磁盘字节与当前算法输出一致才跳过，
                    // 否则（旧渐变图 / Sprite 类型 / 图案已更新）一律删了按当前算法重建。
                    var tex = BuildDeterministicTexture(group, i);
                    byte[] desired = tex.EncodeToPNG();

                    bool upToDate = false;
                    if (File.Exists(pngPath))
                    {
                        var existing = (TextureImporter)AssetImporter.GetAtPath(pngPath);
                        upToDate = existing != null
                            && existing.textureType == TextureImporterType.Default   // 必须非 Sprite
                            && ContentEquals(File.ReadAllBytes(pngPath), desired);    // 且内容一致
                    }

                    if (upToDate)
                    {
                        Object.DestroyImmediate(tex);
                        continue; // 已是当前图案 + 正确导入配置，幂等跳过
                    }

                    if (File.Exists(pngPath)) AssetDatabase.DeleteAsset(pngPath);
                    File.WriteAllBytes(pngPath, desired);
                    Object.DestroyImmediate(tex);

                    AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
                    // 关键：用 Default（非 Sprite）。Sprite 类型会对像素做额外处理，
                    // 导致压缩管线 GetRawTextureData 读到的不是写入的原始图案（表现为色块/单角）。
                    importer.textureType = TextureImporterType.Default;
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

        /// <summary>字节数组内容相等（长度 + 逐字节）。</summary>
        private static bool ContentEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>
        /// 确定性配色：抗块压缩（BC7/ASTC）的高对比图案。
        /// 设计：组基色 + 左上→右下对角明暗二分 + 底部序号条纹（第 index 张 = index+1 条竖纹）。
        /// 块压缩会平均细微渐变（表现为色块/单角伪影），但对高对比硬边界保真，
        /// 因此用硬边界图案保证压缩后仍可肉眼区分组与序号。
        /// </summary>
        private static Texture2D BuildDeterministicTexture(string group, int index)
        {
            var tex = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[SpriteSize * SpriteSize];
            // 每组一个基色（ui=红 / icon=绿 / fx=蓝）
            Color32 baseColor = group == "ui" ? new Color32(230, 50, 50, 255)
                              : group == "icon" ? new Color32(50, 200, 70, 255)
                              : new Color32(60, 100, 240, 255);
            int stripes = index + 1;                 // 第 index 张底部画 index+1 条竖纹
            int stripeZoneTop = SpriteSize - 8;      // 底部 8px 为序号条纹区
            for (int y = 0; y < SpriteSize; y++)
                for (int x = 0; x < SpriteSize; x++)
                {
                    Color32 c;
                    if (y >= stripeZoneTop)
                    {
                        // 序号条纹区：等分竖条，前 stripes 条亮色、其余暗色
                        int band = x * SpritesPerGroup / SpriteSize; // 0..SpritesPerGroup-1
                        c = (band < stripes) ? new Color32(255, 255, 255, 255) : new Color32(30, 30, 30, 255);
                    }
                    else
                    {
                        // 主区：对角明暗二分（硬边界），一眼区分朝向
                        bool bright = (x + y) < SpriteSize;
                        c = bright ? baseColor
                                   : new Color32((byte)(baseColor.r / 3), (byte)(baseColor.g / 3), (byte)(baseColor.b / 3), 255);
                    }
                    pixels[y * SpriteSize + x] = c;
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
