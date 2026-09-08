using CK.DynamicAtlas.Editor;
using UnitySkills;

namespace CK.DynamicAtlas.Editor.UnitySkillsBridge
{
    /// <summary>
    /// UnitySkills REST transport adapter for setup-oriented DynamicAtlas operations.
    /// Thin wrappers only: all business logic lives in <see cref="DynamicAtlasEditorService"/>
    /// in the core editor assembly; this class just maps skill parameters/results.
    /// </summary>
    public static class DynamicAtlasSetupSkills
    {
        [UnitySkill("dynamicatlas_sample_import",
            "Import a DynamicAtlas UPM sample (demo or benchmark) into Assets/Samples if not already imported. Idempotent: returns alreadyImported when present; refuses (instead of deleting) when a conflicting pre-existing directory is found. demo = Dynamic Atlas Demo (SampleScene), benchmark = Packer Benchmark (Benchmark scene).",
            Category = SkillCategory.Package, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "sample", "import", "setup", "demo", "benchmark" },
            Outputs = new[] { "sample", "imported", "alreadyImported", "scenePath", "message" },
            MutatesAssets = true, SupportsDryRun = true)]
        public static object SampleImport(string sample = "demo")
        {
            var desc = DynamicAtlasEditorService.MapSample(sample);
            var r = DynamicAtlasEditorService.ImportSample(desc);

            if (!r.Success)
                return new { success = false, sample = desc.SampleDir, imported = false, alreadyImported = false, error = r.Error };
            if (r.AlreadyImported)
                return new { success = true, sample = desc.SampleDir, imported = false, alreadyImported = true, scenePath = r.ScenePath, message = "Sample 已导入，无需重复。" };

            return new { success = true, sample = desc.SampleDir, imported = true, alreadyImported = false, scenePath = r.ScenePath, message = $"Sample 已导入（版本 {DynamicAtlasEditorService.Version}），场景: {r.ScenePath}。" };
        }

        [UnitySkill("dynamicatlas_generate_atlas_data",
            "Generate the runtime atlas streaming data (.sasdata + manifest) into StreamingAssets using the editor compression pipeline (auto-locates the imported sample atlas source). Verifies that every manifest entry from THIS run has a readable data file; stale leftovers never count as success.",
            Category = SkillCategory.Package, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "atlas", "compress", "generate", "sasdata", "streamingassets" },
            Outputs = new[] { "generated", "sasDataFileCount", "message" },
            MutatesAssets = true, SupportsDryRun = true)]
        public static object GenerateAtlasData()
        {
            var r = DynamicAtlasEditorService.GenerateAtlasData();
            if (!r.Generated)
                return new { success = false, generated = false, sasDataFileCount = 0, error = r.Error };

            return new { success = true, generated = true, sasDataFileCount = r.SasDataFileCount, message = $"图集数据已生成并逐条核验：{r.SasDataFileCount} 个 .sasdata。" };
        }

        [UnitySkill("dynamicatlas_open_sample_scene",
            "Open the Demo/Benchmark sample scene. If the current scene has unsaved changes and confirm=false, it STOPS and returns needsConfirmation (ask the user, then re-call with confirm=true). If the scene is clean (or confirm=true) it opens the sample scene directly.",
            Category = SkillCategory.Scene, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "scene", "open", "sample", "confirm", "demo", "benchmark" },
            Outputs = new[] { "opened", "scenePath", "needsConfirmation", "message" },
            MutatesScene = true, MayEnterPlayMode = false, SupportsDryRun = true)]
        public static object OpenSampleScene(string sample = "demo", bool confirm = false)
        {
            var desc = DynamicAtlasEditorService.MapSample(sample);
            var r = DynamicAtlasEditorService.OpenSampleScene(desc, confirm);

            if (r.NeedsConfirmation)
            {
                return new
                {
                    success = false,
                    opened = false,
                    needsConfirmation = true,
                    currentScene = r.CurrentScene,
                    targetScene = r.ScenePath,
                    message = $"当前场景 '{r.CurrentScene}' 有未保存修改。已停止：请询问用户是否前往 '{desc.SceneFile}'（放弃未保存修改）。用户同意后以 confirm=true 重新调用本 skill。"
                };
            }
            if (!r.Success)
                return new { success = false, opened = false, needsConfirmation = false, error = r.Error };

            return new { success = true, opened = r.Opened, needsConfirmation = false, scenePath = r.ScenePath, message = $"已打开场景: {r.ScenePath}。可调用 editor_play 运行。" };
        }
    }
}
