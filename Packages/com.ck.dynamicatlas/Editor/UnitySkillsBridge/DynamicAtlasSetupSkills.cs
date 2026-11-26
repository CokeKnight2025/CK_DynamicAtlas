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
            "Generate the runtime atlas streaming data (.sasdata + manifest) into StreamingAssets using the editor compression pipeline. sample (optional): empty/'demo' = default atlas pipeline (auto-locates the imported demo atlas source); 'quickstart' = the Quick Start sample's own generator (Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data) which produces the QuickStartAtlas dataset — requires the Quick Start sample imported first (dynamicatlas_sample_import sample=quickstart). Verifies that every manifest entry from THIS run has a readable data file; stale leftovers never count as success.",
            Category = SkillCategory.Package, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "atlas", "compress", "generate", "sasdata", "streamingassets", "quickstart" },
            Outputs = new[] { "generated", "sasDataFileCount", "message" },
            MutatesAssets = true, SupportsDryRun = true)]
        public static object GenerateAtlasData(string sample = null)
        {
            if (!string.IsNullOrWhiteSpace(sample))
            {
                string token = sample.Trim().ToLowerInvariant();
                if (token.Contains("quick") || token.Contains("start"))
                    return GenerateQuickStartAtlasData();
            }

            var r = DynamicAtlasEditorService.GenerateAtlasData();
            if (!r.Generated)
                return new { success = false, generated = false, sasDataFileCount = 0, error = r.Error };

            return new { success = true, generated = true, sasDataFileCount = r.SasDataFileCount, message = $"图集数据已生成并逐条核验：{r.SasDataFileCount} 个 .sasdata。" };
        }

        /// <summary>
        /// Quick Start 数据集生成：优先复用 Sample 自带的「Generate Data」菜单
        /// （复制素材 + 压缩到 StreamingAssets/QuickStartAtlas），不套默认图集管线。
        /// Sample 未导入（菜单不存在）时优雅报错，引导先导入。
        /// </summary>
        private static object GenerateQuickStartAtlasData()
        {
            var desc = DynamicAtlasEditorService.MapSample("quickstart");
            if (!DynamicAtlasEditorService.IsSampleImported(desc))
            {
                return new
                {
                    success = false,
                    generated = false,
                    sasDataFileCount = 0,
                    error = "Quick Start Sample 尚未导入。请先调用 dynamicatlas_sample_import (sample=\"quickstart\")，再执行本 skill。"
                };
            }

            const string menuPath = "Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data";
            bool executed = UnityEditor.EditorApplication.ExecuteMenuItem(menuPath);
            if (!executed)
            {
                return new
                {
                    success = false,
                    generated = false,
                    sasDataFileCount = 0,
                    error = $"Quick Start 生成菜单不可用：{menuPath}（Sample 导入不完整或程序集未编译完成）。"
                };
            }

            // 生成结果以 QuickStartAtlas 数据集实际产物为准（菜单内部失败只写 Console 错误，
            // 不会抛出；此处用数据集核验作为完成信号，「命令已触发」不等于成功）。
            var v = DynamicAtlasEditorService.VerifyInstall("quickstart");
            if (!v.DataReady)
            {
                return new
                {
                    success = false,
                    generated = false,
                    sasDataFileCount = v.SasDataFileCount,
                    error = $"Quick Start 数据生成未完成（incompleteMarker={v.IncompleteMarkerFound}, sasdata={v.SasDataFileCount}）。详见 Console 错误日志。"
                };
            }

            return new
            {
                success = true,
                generated = true,
                sasDataFileCount = v.SasDataFileCount,
                message = $"Quick Start 图集数据已生成（{v.Dataset}，{v.SasDataFileCount} 个 .sasdata）。可打开 QuickStart 场景运行。"
            };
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
