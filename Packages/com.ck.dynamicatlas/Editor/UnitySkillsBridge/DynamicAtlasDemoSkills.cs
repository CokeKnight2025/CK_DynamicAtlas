using System;
using System.Reflection;
using CK.DynamicAtlas.Editor;
using UnityEditor;
using UnitySkills;

namespace CK.DynamicAtlas.Editor.UnitySkillsBridge
{
    /// <summary>
    /// UnitySkills REST transport adapter for the DynamicAtlas Demo / PackerBenchmark.
    /// Discovered automatically by the embedded UnitySkills server via <see cref="UnitySkillAttribute"/>.
    ///
    /// Demo/Benchmark invocation still calls into the Sample runtime assemblies through
    /// REFLECTION (no hard dependency on the Samples). Install verification is delegated
    /// to <see cref="DynamicAtlasEditorService"/> in the core editor assembly.
    /// </summary>
    public static class DynamicAtlasDemoSkills
    {
        // Demo runtime entry (CK.DynamicAtlas.Demo.AtlasManagerTest.RunTest)
        private const string DemoTypeName = "CK.DynamicAtlas.Demo.AtlasManagerTest";
        // Benchmark runtime entry (CK.RuntimePacker.Benchmark.PackerBenchmark.StartAllBenchmarks)
        private const string BenchmarkTypeName = "CK.RuntimePacker.Benchmark.PackerBenchmark";

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(fullName);
                if (t != null) return t;
            }
            return null;
        }

        private static object InvokeStatic(string typeName, string methodName, object[] args, out string error)
        {
            error = null;
            var t = FindType(typeName);
            if (t == null)
            {
                error = $"未找到类型 {typeName}。请确认已从 Package Manager 导入对应 Sample。";
                return null;
            }
            var m = t.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
            if (m == null)
            {
                error = $"类型 {typeName} 中未找到静态方法 {methodName}。";
                return null;
            }
            try
            {
                return m.Invoke(null, args);
            }
            catch (Exception ex)
            {
                error = $"调用 {typeName}.{methodName} 异常: {ex.InnerException?.Message ?? ex.Message}";
                return null;
            }
        }

        private static object NotPlayingHint()
        {
            if (!EditorApplication.isPlaying)
                return new
                {
                    success = false,
                    error = "Not in Play Mode.",
                    hint = "先调用 editor_play 进入 Play 模式，等待场景初始化后再调用本 skill；或先用 dynamicatlas_verify_install 确认就绪。"
                };
            return null;
        }

        [UnitySkill("dynamicatlas_demo_run_test",
            "Run a single DynamicAtlas Demo test by name in Play Mode. Names: SpaceLocality, LifecycleFragmentation, BaselinePrewarm, Random80Global, Extreme4PerAtlas, ScrollMagnified50, AsyncRepack, AsyncRepackEdgeCase (the 'Test' prefix is optional). Manual UI buttons remain available.",
            Category = SkillCategory.Test, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "demo", "test", "atlas", "play" },
            Outputs = new[] { "testName", "triggered", "message" },
            MayEnterPlayMode = false, SupportsDryRun = true)]
        public static object DemoRunTest(string testName)
        {
            if (string.IsNullOrWhiteSpace(testName))
                return new { success = false, error = "testName 不能为空。" };
            var notPlaying = NotPlayingHint();
            if (notPlaying != null) return notPlaying;

            var result = InvokeStatic(DemoTypeName, "RunTest", new object[] { testName }, out var error);
            if (result == null) return new { success = false, error };

            bool triggered = result is bool b && b;
            return new
            {
                success = triggered,
                testName,
                triggered,
                message = triggered
                    ? $"测试 {testName} 已触发。用 console_get_logs / editor_playmode_inspect 观察结果与水位 UI。"
                    : $"测试 {testName} 未触发（名称错误或实例缺失）。"
            };
        }

        [UnitySkill("dynamicatlas_demo_run_all",
            "Start the sequential Demo suite in Play Mode. mode: current, Dynamic or Traditional. Poll dynamicatlas_demo_get_status with the returned runId.",
            Category = SkillCategory.Test, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "demo", "test", "all" },
            Outputs = new[] { "success", "runId", "state", "mode", "results" }, SupportsDryRun = true)]
        public static object DemoRunAll(string mode = "current")
        {
            return SuiteResponse("StartSuite", mode, "Scene not ready, invalid mode, or suite already running.");
        }

        [UnitySkill("dynamicatlas_demo_get_status",
            "Poll a Demo suite by runId. Terminal states: passed, failed, timedOut. Each result includes expectedBindings, actualBindings and reason.",
            Category = SkillCategory.Test, Operation = SkillOperation.Query, ReadOnly = true,
            Tags = new[] { "dynamicatlas", "demo", "test", "status" },
            Outputs = new[] { "success", "runId", "state", "mode", "results" })]
        public static object DemoGetStatus(string runId)
        {
            return SuiteResponse("GetSuiteStatus", runId, "Unknown or expired runId.");
        }

        private static object SuiteResponse(string method, string argument, string unavailable)
        {
            var hint = NotPlayingHint();
            if (hint != null) return hint;
            var snapshot = InvokeStatic(DemoTypeName, method, new object[] { argument }, out var error);
            if (snapshot == null) return new { success = false, error = error ?? unavailable };
            return snapshot;
        }

        [UnitySkill("dynamicatlas_benchmark_run",
            "Trigger the PackerBenchmark full benchmark suite in Play Mode (Benchmark scene). Correctness/overlap checks run; wall-clock timing requires the manual full-speed Game View run, so treat results as smoke/correctness, not authoritative perf numbers.",
            Category = SkillCategory.Test, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "packer", "benchmark", "smoke" },
            Outputs = new[] { "triggered", "message" },
            MayEnterPlayMode = false, SupportsDryRun = true)]
        public static object BenchmarkRun()
        {
            var notPlaying = NotPlayingHint();
            if (notPlaying != null) return notPlaying;

            var result = InvokeStatic(BenchmarkTypeName, "StartAllBenchmarks", null, out var error);
            if (result == null) return new { success = false, error };

            bool triggered = result is bool b && b;
            return new
            {
                success = triggered,
                triggered,
                message = triggered
                    ? "基准测试已启动（常规/极端插拔 + 饱和灌注）。结果日志见 Game View 文本区与 console_get_logs。"
                    : "基准测试未启动（已在运行或实例缺失）。"
            };
        }

        [UnitySkill("dynamicatlas_verify_install",
            "Verify the DynamicAtlas package is ready: package resolvable via PackageInfo (name/version/source/revision), core assemblies present, atlas streaming data present under StreamingAssets, and which samples are imported. dataset (optional) selects which atlas dataset to check: empty = default 'Atlas', 'quickstart' = QuickStartAtlas. Data-ready requires manifest + data files + NO leftover .incomplete marker. Read-only; use before running demo/benchmark skills.",
            Category = SkillCategory.Test, Operation = SkillOperation.Query,
            Tags = new[] { "dynamicatlas", "verify", "install", "check", "ready", "quickstart" },
            Outputs = new[] { "packageInstalled", "packageVersion", "assemblies", "dataset", "streamingDataReady", "incompleteMarkerFound", "samplesImported", "ready" },
            ReadOnly = true, Mode = SkillMode.SemiAuto)]
        public static object VerifyInstall(string dataset = null)
        {
            var v = DynamicAtlasEditorService.VerifyInstall(dataset);
            bool ready = v.PackageReady && v.DataReady;

            string message;
            if (ready)
                message = $"包已就绪（{v.PackageName}@{v.PackageVersion}，{v.PackageSource}）：核心程序集与数据集 {v.Dataset} 图集数据齐备。";
            else if (v.PackageReady && v.IncompleteMarkerFound)
                message = $"数据集 {v.Dataset} 存在未完成标记（上次生成未完整提交）：请重新生成图集数据后再使用。";
            else
                message = $"包未完全就绪：packageReady={v.PackageReady}, dataReady={v.DataReady}（dataset={v.Dataset}）。请检查程序集与 StreamingAssets 图集数据（可先调用 dynamicatlas_generate_atlas_data）。";

            return new
            {
                success = true,
                packageInstalled = v.PackageReady,
                package = new { name = v.PackageName, version = v.PackageVersion, source = v.PackageSource, resolvedPath = v.ResolvedPath },
                assemblies = v.Assemblies,
                dataset = v.Dataset,
                streamingDataReady = v.DataReady,
                manifestPath = v.ManifestPath,
                manifestFound = v.ManifestFound,
                sasDataFileCount = v.SasDataFileCount,
                incompleteMarkerFound = v.IncompleteMarkerFound,
                samplesImported = new { dynamicAtlasDemo = v.DemoImported, packerBenchmark = v.BenchmarkImported, quickStart = v.QuickStartImported },
                ready,
                message
            };
        }
    }
}
