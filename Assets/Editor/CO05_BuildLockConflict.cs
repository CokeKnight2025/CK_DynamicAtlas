using System;
using System.IO;
using System.Linq;
using System.Text;
using CK.DynamicAtlas.Editor;
using CK.DynamicAtlas.Runtime;
using UnityEditor;
using UnityEngine;

namespace CK.DynamicAtlas.COValidation.EditorTools
{
    /// <summary>
    /// 人工验证节点 4-5：构建提交锁冲突 → CO-02/CO-03 修复验证。
    ///
    /// 菜单入口（点击后立即执行，Console 输出结构化判定结果）：
    ///   Tools/CO/4-5 BuildLock/Step 1. Baseline（正常压缩建立旧产物基线）
    ///   Tools/CO/4-5 BuildLock/Step 2. Lock + Rebuild（锁住 .current 后再压缩）
    ///   判定规则：
    ///     ✔ PASS：Step 2 失败（LastError 非空）、Step 1 的旧版本目录完整、
    ///             user-notes.txt 等非管线用户文件保留、无新旧混合；
    ///     ✘ FAIL：Step 2 伪成功（返回 true）或旧版本目录被清掉/用户文件丢失。
    /// </summary>
    public static class CO05_BuildLockConflict
    {
        private const string SourceRoot = "Assets/CO05_Test/AtlasSrc";
        private const string AtlasName = "CO05Atlas";
        private static string OutputDir =>
            Path.Combine(Application.streamingAssetsPath, DynamicAtlasConfig.Default.compressionOutputDirectory);
        private static string UserNotesPath => Path.Combine(OutputDir, "user-notes.txt");
        private static string PointerPath => Path.Combine(OutputDir, ".current");
        private static string VersionsRoot => Path.Combine(OutputDir, ".versions");

        private static string _baselineVersionId;

        [MenuItem("Tools/CO/4-5 BuildLock/Step 1. Baseline（正常压缩建立旧产物）", priority = 1)]
        public static void Step1_Baseline()
        {
            EnsureConfigOverrides();
            CreateSourceAtlas();

            bool ok = AtlasDataCompression.Execute();
            if (!ok)
            {
                Debug.LogError($"[CO-02/03] Step1 基线压缩失败，无法继续: {AtlasDataCompression.LastError}");
                return;
            }

            _baselineVersionId = File.Exists(PointerPath) ? File.ReadAllText(PointerPath).Trim() : null;
            File.WriteAllText(UserNotesPath, "user data - must survive CO-03 cleanup", new UTF8Encoding(false));

            Debug.Log($"[CO-02/03] Step 1 完成：基线版本={_baselineVersionId}，已写入用户文件 {UserNotesPath}");
            Debug.Log("[CO-02/03] 请继续执行菜单：Tools/CO/4-5 BuildLock/Step 2. Lock + Rebuild");
        }

        [MenuItem("Tools/CO/4-5 BuildLock/Step 2. Lock + Rebuild（锁住 .current 再压缩）", priority = 2)]
        public static void Step2_LockAndRebuild()
        {
            if (string.IsNullOrEmpty(_baselineVersionId) && File.Exists(PointerPath))
                _baselineVersionId = File.ReadAllText(PointerPath).Trim();
            if (string.IsNullOrEmpty(_baselineVersionId))
            {
                Debug.LogError("[CO-02/03] 未找到基线（.current 不存在）。请先执行 Step 1。");
                return;
            }

            string baselineDir = Path.Combine(VersionsRoot, _baselineVersionId);
            string[] baselineFiles = Directory.Exists(baselineDir)
                ? Directory.GetFiles(baselineDir).Select(f => f + "|" + new FileInfo(f).Length).ToArray()
                : Array.Empty<string>();

            bool ok;
            string lastError;
            // 锁仅覆盖「压缩执行」窗口；判定前必须先释放锁，否则自锁导致 File.ReadAllText 抛 IOException
            using (var lockStream = new FileStream(PointerPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Debug.Log($"[CO-02/03] Step 2：已锁住 {PointerPath}，开始第二次压缩（预期失败）…");
                ok = AtlasDataCompression.Execute();
                lastError = AtlasDataCompression.LastError;
            } // ← 锁在此释放
            Debug.Log("[CO-02/03] 文件锁已释放，开始判定…");

            var sb = new StringBuilder();
            bool pass = true;

            bool failAsExpected = !ok && !string.IsNullOrEmpty(lastError);
            sb.AppendLine($"[判定1] 压缩返回失败且 LastError 非空: {failAsExpected} {(failAsExpected ? "✔" : "✘ FAIL")}");
            if (!failAsExpected) pass = false;
            if (!string.IsNullOrEmpty(lastError)) sb.AppendLine($"        LastError: {lastError}");

            bool pointerIntact = File.Exists(PointerPath) &&
                                 File.ReadAllText(PointerPath).Trim() == _baselineVersionId;
            sb.AppendLine($"[判定2] .current 仍指向基线版本({_baselineVersionId}): {pointerIntact} {(pointerIntact ? "✔" : "✘ FAIL")}");
            if (!pointerIntact) pass = false;

            bool baselineDirIntact = Directory.Exists(baselineDir) &&
                baselineFiles.All(entry =>
                {
                    var p = entry.Split('|')[0];
                    var len = long.Parse(entry.Split('|')[1]);
                    return File.Exists(p) && new FileInfo(p).Length == len;
                });
            sb.AppendLine($"[判定3] 基线版本目录完整（{baselineFiles.Length} 个文件）: {baselineDirIntact} {(baselineDirIntact ? "✔" : "✘ FAIL")}");
            if (!baselineDirIntact) pass = false;

            bool userFileIntact = File.Exists(UserNotesPath);
            sb.AppendLine($"[判定4] 用户文件 user-notes.txt 保留: {userFileIntact} {(userFileIntact ? "✔" : "✘ FAIL")}");
            if (!userFileIntact) pass = false;

            int versionCount = Directory.Exists(VersionsRoot) ? Directory.GetDirectories(VersionsRoot).Length : 0;
            sb.AppendLine($"[信息] .versions 下版本目录数: {versionCount}（失败的新版本应已被回收）");
            sb.AppendLine(pass ? "[CO-02/03] ✔✔ PASS" : "[CO-02/03] ✘✘ FAIL：见上方 ✘ 项。");
            sb.AppendLine("[CO-02/03] 可执行 Tools/CO/4-5 BuildLock/Cleanup 移除测试产物。");
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/CO/4-5 BuildLock/Cleanup（删除测试源图与用户文件）", priority = 10)]
        public static void Cleanup()
        {
            if (AssetDatabase.IsValidFolder("Assets/CO05_Test"))
                AssetDatabase.DeleteAsset("Assets/CO05_Test");
            if (File.Exists(UserNotesPath)) File.Delete(UserNotesPath);
            DynamicAtlasEditorConfig.Default.atlasSourceDirectoryOverride = "";
            AssetDatabase.Refresh();
            Debug.Log("[CO-02/03] Cleanup 完成：源目录覆盖已还原（.versions 下验证产物保留，可手动删除）。");
        }

        private static void EnsureConfigOverrides()
        {
            DynamicAtlasEditorConfig.Default.atlasSourceDirectoryOverride = SourceRoot;
        }

        private static void CreateSourceAtlas()
        {
            // 若上次以错误格式导入过（如 RGB24），先删除强制重建，避免残留干扰
            string stalePng = $"{SourceRoot}/{AtlasName}/sprite_a.png";
            if (File.Exists(stalePng))
            {
                AssetDatabase.DeleteAsset(stalePng);
                Debug.Log($"[CO-02/03] 已删除残留源图 {stalePng}，按当前活跃平台重新导入");
            }

            string atlasDir = Path.Combine(SourceRoot, AtlasName).Replace("\\", "/");
            Directory.CreateDirectory(atlasDir);

            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var pixels = new Color32[16 * 16];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)(i % 256), (byte)(i * 3 % 256), 128, 255);
            tex.SetPixels32(pixels);
            tex.Apply();

            string pngPath = Path.Combine(atlasDir, "sprite_a.png");
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            importer.textureType = TextureImporterType.Default;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            // 关键：按"当前活跃构建目标"设压缩格式，否则管线 CO-06 校验会因
            // 源格式 ≠ 平台目标格式（GetPlatformTextureFormat）而跳过纹理。
            bool androidActive = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            string platformName = androidActive ? "Android" : "Standalone";
            var targetImporterFormat = androidActive ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = platformName,
                overridden = true,
                format = targetImporterFormat,
                textureCompression = TextureImporterCompression.Compressed
            });
            importer.SaveAndReimport();

            var loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            Debug.Log($"[CO-02/03] 源纹理已导入: {pngPath} → format={loaded?.format}（活跃目标={EditorUserBuildSettings.activeBuildTarget}）");
        }
    }
}
