#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySkills;

namespace CK.DynamicAtlas.Editor
{
    /// <summary>
    /// Setup-oriented UnitySkills REST skills that let an MCP/LLM-driven host project
    /// bootstrap the DynamicAtlas Demo / PackerBenchmark with a single natural-language
    /// command: import the sample, generate atlas streaming data, and open the sample
    /// scene (with a user confirmation + dirty-scene guard).
    ///
    /// These complement the run-time trigger skills in <see cref="DynamicAtlasDemoSkills"/>.
    /// All are editor-side; manual equivalents remain available via the Package Manager UI.
    /// </summary>
    public static class DynamicAtlasSetupSkills
    {
        private const string PackageId = "com.ck.dynamicatlas";
        private const string DemoSampleDir = "DynamicAtlasDemo";       // Samples~ source dir
        private const string BenchmarkSampleDir = "PackerBenchmark";
        private const string DemoSceneFile = "SampleScene.unity";
        private const string BenchmarkSceneFile = "Benchmark.unity";

        private static string MapSampleName(string sample)
        {
            if (string.IsNullOrWhiteSpace(sample)) return null;
            string s = sample.Trim().ToLowerInvariant();
            if (s.Contains("bench")) return BenchmarkSampleDir;
            return DemoSampleDir; // default: demo
        }

        /// <summary>Locate the imported scene asset for a sample; null if not imported.</summary>
        private static string FindImportedScenePath(string sampleDir, string sceneFile)
        {
            // Imported samples live under Assets/Samples/<DisplayName>/<ver>/<...>
            string guid = AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(sceneFile) + " t:Scene")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.Replace("\\", "/").IndexOf("/Samples/", StringComparison.OrdinalIgnoreCase) >= 0
                    && p.EndsWith("/" + sceneFile, StringComparison.OrdinalIgnoreCase));
            return guid;
        }

        [UnitySkills.UnitySkill("dynamicatlas_sample_import",
            "Import a DynamicAtlas UPM sample (demo or benchmark) into Assets/Samples if not already imported. Idempotent: returns alreadyImported when present. demo = Dynamic Atlas Demo (SampleScene), benchmark = Packer Benchmark (Benchmark scene).",
            Category = SkillCategory.Package, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "sample", "import", "setup", "demo", "benchmark" },
            Outputs = new[] { "sample", "imported", "alreadyImported", "scenePath", "message" },
            MutatesAssets = true, SupportsDryRun = true)]
        public static object SampleImport(string sample = "demo")
        {
            string dir = MapSampleName(sample);
            string sceneFile = dir == BenchmarkSampleDir ? BenchmarkSceneFile : DemoSceneFile;

            // Already imported?
            string existingScene = FindImportedScenePath(dir, sceneFile);
            if (existingScene != null)
                return new { success = true, sample = dir, imported = false, alreadyImported = true, scenePath = existingScene, message = "Sample 已导入，无需重复。" };

            // Find the sample source under Packages/com.ck.dynamicatlas/Samples~/
            string srcRoot = Path.GetFullPath(Path.Combine("Packages", PackageId, "Samples~", dir)).Replace("\\", "/");
            if (!Directory.Exists(srcRoot))
                return new { success = false, error = $"未找到 Sample 源目录: {srcRoot}（包可能未以本地/嵌入方式安装）。" };

            // Destination mirrors Unity's import convention
            string display = dir == BenchmarkSampleDir ? "Packer Benchmark" : "Dynamic Atlas Demo";
            string version = "0.1.0";
            string dstRoot = Path.Combine(Application.dataPath, "Samples", "CK Dynamic Atlas", version, display).Replace("\\", "/");

            try
            {
                if (Directory.Exists(dstRoot)) Directory.Delete(dstRoot, true);
                CopyDirectory(srcRoot, dstRoot);
                AssetDatabase.Refresh();
            }
            catch (Exception ex)
            {
                return new { success = false, error = $"导入 Sample 失败: {ex.Message}" };
            }

            string scenePath = FindImportedScenePath(dir, sceneFile);
            return new { success = true, sample = dir, imported = true, alreadyImported = false, scenePath, message = $"Sample 已导入到 {dstRoot}。" };
        }

        [UnitySkills.UnitySkill("dynamicatlas_generate_atlas_data",
            "Generate the runtime atlas streaming data (.sasdata + manifest) into StreamingAssets using the editor compression pipeline (auto-locates the imported sample atlas source). Call after importing the demo sample.",
            Category = SkillCategory.Package, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "atlas", "compress", "generate", "sasdata", "streamingassets" },
            Outputs = new[] { "generated", "sasDataFileCount", "message" },
            MutatesAssets = true, SupportsDryRun = true)]
        public static object GenerateAtlasData()
        {
            try
            {
                AtlasDataCompression.Execute();
            }
            catch (Exception ex)
            {
                return new { success = false, generated = false, error = $"生成图集数据异常: {ex.Message}" };
            }

            string atlasDir = Path.Combine(Application.streamingAssetsPath, CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default.atlasBaseDirectory);
            int count = Directory.Exists(atlasDir)
                ? Directory.GetFiles(atlasDir, "*" + CK.SAS.StreamingAssetStream.Extension, SearchOption.AllDirectories).Length
                : 0;

            if (count <= 0)
                return new { success = false, generated = false, sasDataFileCount = 0, error = "未生成任何 .sasdata（源图缺失）。请确认已导入 Demo Sample 或配置 atlasSourceDirectoryOverride。" };

            return new { success = true, generated = true, sasDataFileCount = count, message = $"图集数据已生成：{count} 个 .sasdata。" };
        }

        [UnitySkills.UnitySkill("dynamicatlas_open_sample_scene",
            "Open the Demo/Benchmark sample scene. If the current scene has unsaved changes and confirm=false, it STOPS and returns needsConfirmation (ask the user, then re-call with confirm=true). If the scene is clean (or confirm=true) it opens the sample scene directly.",
            Category = SkillCategory.Scene, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "scene", "open", "sample", "confirm", "demo", "benchmark" },
            Outputs = new[] { "opened", "scenePath", "needsConfirmation", "message" },
            MutatesScene = true, MayEnterPlayMode = false, SupportsDryRun = true)]
        public static object OpenSampleScene(string sample = "demo", bool confirm = false)
        {
            string dir = MapSampleName(sample);
            string sceneFile = dir == BenchmarkSampleDir ? BenchmarkSceneFile : DemoSceneFile;
            string scenePath = FindImportedScenePath(dir, sceneFile);
            if (scenePath == null)
                return new { success = false, opened = false, needsConfirmation = false, error = "Sample 场景未找到。请先调用 dynamicatlas_sample_import 导入 Sample。" };

            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty && !confirm)
            {
                return new
                {
                    success = false,
                    opened = false,
                    needsConfirmation = true,
                    currentScene = active.path,
                    targetScene = scenePath,
                    message = $"当前场景 '{active.path}' 有未保存修改。已停止：请询问用户是否前往 '{sceneFile}'（放弃未保存修改）。用户同意后以 confirm=true 重新调用本 skill。"
                };
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return new { success = true, opened = true, needsConfirmation = false, scenePath, isLoaded = scene.isLoaded, message = $"已打开场景: {scenePath}。可调用 editor_play 运行。" };
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            // 必须连 .meta 一起复制：场景/Prefab 通过 GUID 引用脚本与资源，重新生成 meta 会断引用。
            foreach (var file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (var sub in Directory.GetDirectories(src))
                CopyDirectory(sub, Path.Combine(dst, Path.GetFileName(sub)));
        }
    }
}
#endif
