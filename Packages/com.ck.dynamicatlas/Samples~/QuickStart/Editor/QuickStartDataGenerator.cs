using System.IO;
using UnityEditor;
using UnityEngine;

namespace CK.DynamicAtlas.Samples.QuickStart.EditorTools
{
    /// <summary>
    /// Quick Start 数据生成器：把随 Sample 自带的 Kenney CC0 emotes 素材（<c>QuickStart/Emotes/</c>）
    /// 按固定清单复制成分组源图（3 个图集子目录），调用核心压缩管线产出
    /// <c>StreamingAssets/QuickStartAtlas/*.sasdata + .txt</c>，供 <see cref="QuickStartDemo"/> 加载。
    /// <para>
    /// 素材自包含（不依赖 Full Demo 目录）；像素风硬边界天然抗块压缩（BC7/ASTC）。
    /// 确定性：固定 30 张清单，按顺序 10 张一组分 3 个图集（qs_small/medium/large）。
    /// </para>
    /// 菜单：<c>Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data</c>。
    /// </summary>
    public static class QuickStartDataGenerator
    {
        public const string SourceRoot = "Assets/QuickStart/AtlasSrc";   // 复制目标根（分组子目录）
        public const string OutputSubDir = "QuickStartAtlas";            // StreamingAssets 输出子目录

        // 随 Sample 自带的素材目录（嵌入包内，导入后在 Assets/Samples/.../Quick Start/Emotes）。
        private const string EmotesDir = "Emotes";

        /// <summary>3 个图集名（与 QuickStartDemo 加载时一致）。</summary>
        public static readonly string[] AtlasNames = { "qs_small", "qs_medium", "qs_large" };

        /// <summary>每组图集包含的 emote 文件名（不含扩展名），固定顺序 → 确定性。</summary>
        public static readonly string[][] GroupSprites =
        {
            new[] { "emote__", "emote_alert", "emote_anger", "emote_bars", "emote_cash",
                    "emote_circle", "emote_cloud", "emote_cross", "emote_dots1", "emote_dots2" },          // qs_small
            new[] { "emote_dots3", "emote_drop", "emote_drops", "emote_exclamation", "emote_exclamations",
                    "emote_faceAngry", "emote_faceHappy", "emote_faceSad", "emote_heart", "emote_heartBroken" }, // qs_medium
            new[] { "emote_hearts", "emote_idea", "emote_laugh", "emote_music", "emote_question",
                    "emote_sleep", "emote_sleeps", "emote_star", "emote_stars", "emote_swirl" },            // qs_large
        };

        [MenuItem("Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data", priority = 0)]
        public static void Generate()
        {
            int copied = CopyEmotesSubset();

            var ecfg = CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default;
            string prevOverride = ecfg.atlasSourceDirectoryOverride;
            ecfg.atlasSourceDirectoryOverride = SourceRoot;

            var rcfg = CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default;
            string prevBase = rcfg.atlasBaseDirectory;
            string prevOut = rcfg.compressionOutputDirectory;
            rcfg.atlasBaseDirectory = OutputSubDir;
            rcfg.compressionOutputDirectory = OutputSubDir;

            bool ok = CK.DynamicAtlas.Editor.AtlasDataCompression.Execute();
            string err = CK.DynamicAtlas.Editor.AtlasDataCompression.LastError;

            rcfg.atlasBaseDirectory = prevBase;
            rcfg.compressionOutputDirectory = prevOut;
            ecfg.atlasSourceDirectoryOverride = prevOverride;

            AssetDatabase.Refresh();
            if (ok)
            {
                string pointerPath = Path.Combine(Application.streamingAssetsPath, OutputSubDir, ".current");
                string versionId = File.Exists(pointerPath) ? File.ReadAllText(pointerPath).Trim() : "(unknown)";
                string note = copied == 0 ? "素材无变化，复用已有（0 复制）" : $"复制 {copied} 张素材";
                Debug.Log($"[QuickStart] 数据生成完成：{note}；已将 3 个图集压缩提交到 StreamingAssets/{OutputSubDir}/（版本 {versionId}）。可 Play QuickStart 场景。");
            }
            else
                Debug.LogError($"[QuickStart] 数据生成失败：{err}");
        }

        /// <summary>解析随 Sample 自带的 Emotes 目录的绝对路径（包内 embedded 或导入后 Assets/Samples）。</summary>
        private static string ResolveEmotesDir()
        {
            // 优先：按本脚本所在位置定位（导入后脚本与 Emotes 同级目录）。
            string[] guids = AssetDatabase.FindAssets("QuickStartDataGenerator t:MonoScript");
            foreach (var guid in guids)
            {
                string scriptPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!scriptPath.EndsWith("Editor/QuickStartDataGenerator.cs")) continue;
                // scriptPath = <quickStartRoot>/Editor/QuickStartDataGenerator.cs → 取 quickStartRoot
                string quickStartRoot = scriptPath.Substring(0, scriptPath.Length - "/Editor/QuickStartDataGenerator.cs".Length);
                string emotes = quickStartRoot + "/" + EmotesDir;
                if (Directory.Exists(emotes)) return emotes;
            }
            return null;
        }

        /// <summary>按固定清单复制素材到 SourceRoot 分组目录（内容一致且配置正确则跳过）。返回复制数量。</summary>
        private static int CopyEmotesSubset()
        {
            string emotesDir = ResolveEmotesDir();
            if (emotesDir == null)
            {
                Debug.LogError("[QuickStart] 找不到随 Sample 自带的 Emotes 目录（应位于 Quick Start/Emotes/）。");
                return 0;
            }

            bool androidActive = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            string platformName = androidActive ? "Android" : "Standalone";
            var targetFormat = androidActive ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.BC7;

            int copied = 0;
            for (int g = 0; g < GroupSprites.Length; g++)
            {
                string dir = $"{SourceRoot}/{AtlasNames[g]}";
                Directory.CreateDirectory(dir);

                foreach (var spriteName in GroupSprites[g])
                {
                    string srcPath = $"{emotesDir}/{spriteName}.png";
                    if (!File.Exists(srcPath))
                    {
                        Debug.LogWarning($"[QuickStart] 素材缺失，跳过：{srcPath}");
                        continue;
                    }
                    string destPath = $"{dir}/{spriteName}.png";
                    byte[] srcBytes = File.ReadAllBytes(srcPath);

                    if (File.Exists(destPath) && ContentEquals(File.ReadAllBytes(destPath), srcBytes))
                    {
                        var existing = (TextureImporter)AssetImporter.GetAtPath(destPath);
                        if (existing != null && existing.textureType == TextureImporterType.Default)
                            continue; // 幂等跳过
                    }

                    if (File.Exists(destPath)) AssetDatabase.DeleteAsset(destPath);
                    File.WriteAllBytes(destPath, srcBytes);
                    AssetDatabase.ImportAsset(destPath, ImportAssetOptions.ForceSynchronousImport);

                    var importer = (TextureImporter)AssetImporter.GetAtPath(destPath);
                    // 用 Default（非 Sprite）：Sprite 会做 alpha 处理，污染压缩管线 GetRawTextureData 读到的像素。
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
                    copied++;
                }
            }
            return copied;
        }

        /// <summary>字节数组内容相等（长度 + 逐字节）。</summary>
        private static bool ContentEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
