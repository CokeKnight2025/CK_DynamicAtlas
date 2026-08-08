#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnitySkills;

namespace CK.DynamicAtlas.Editor
{
    /// <summary>
    /// Custom UnitySkills REST skills for the DynamicAtlas Demo / PackerBenchmark.
    /// Discovered automatically by the embedded UnitySkills server via <see cref="UnitySkillAttribute"/>.
    ///
    /// These skills call into the Sample runtime assemblies (CK.DynamicAtlas.Demo /
    /// CK.RuntimePacker.Benchmark) through REFLECTION, so this Editor assembly keeps no
    /// hard dependency on the Samples and the skills degrade gracefully when the samples
    /// are not imported. Manual UI buttons remain the primary/manual path; these provide
    /// the programmatic entry for MCP/Skills-driven host projects.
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

        private static object InvokeStaticBool(string typeName, string methodName, object[] args, out string error)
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

            var result = InvokeStaticBool(DemoTypeName, "RunTest", new object[] { testName }, out var error);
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
            "Run all DynamicAtlas Demo tests sequentially in Play Mode (triggers each by name). Returns per-test triggered flags. Performance timing is NOT measured here; use it for correctness/smoke verification.",
            Category = SkillCategory.Test, Operation = SkillOperation.Execute,
            Tags = new[] { "dynamicatlas", "demo", "test", "all", "smoke" },
            Outputs = new[] { "total", "triggeredCount", "results" },
            MayEnterPlayMode = false, SupportsDryRun = true)]
        public static object DemoRunAll()
        {
            var notPlaying = NotPlayingHint();
            if (notPlaying != null) return notPlaying;

            var type = FindType(DemoTypeName);
            if (type == null)
                return new { success = false, error = $"未找到类型 {DemoTypeName}。请确认已导入 Dynamic Atlas Demo Sample。" };

            var testsField = type.GetField("AvailableTests", BindingFlags.Public | BindingFlags.Static);
            var names = testsField?.GetValue(null) as string[] ?? Array.Empty<string>();

            var results = new List<object>();
            int ok = 0;
            foreach (var n in names)
            {
                var r = InvokeStaticBool(DemoTypeName, "RunTest", new object[] { n }, out var err);
                bool triggered = r is bool bb && bb;
                if (triggered) ok++;
                results.Add(new { testName = n, triggered, error = err });
            }
            return new
            {
                success = ok == names.Length,
                total = names.Length,
                triggeredCount = ok,
                results,
                message = "逐个触发完成。性能数字请以人工全速 Play 的 Benchmark 为准。"
            };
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

            var result = InvokeStaticBool(BenchmarkTypeName, "StartAllBenchmarks", null, out var error);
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
            "Verify the DynamicAtlas package is ready: package installed, runtime/editor/demo assemblies present, atlas streaming data present under StreamingAssets, and which samples are imported. Read-only; use before running demo/benchmark skills.",
            Category = SkillCategory.Test, Operation = SkillOperation.Query,
            Tags = new[] { "dynamicatlas", "verify", "install", "check", "ready" },
            Outputs = new[] { "packageInstalled", "assemblies", "streamingDataReady", "samplesImported", "ready" },
            ReadOnly = true, Mode = SkillMode.SemiAuto)]
        public static object VerifyInstall()
        {
            // 程序集就绪检查
            string[] wanted = { "CK.DynamicAtlas.Runtime", "CK.DynamicAtlas.Editor", "CK.DynamicAtlas.Demo", "CK.RuntimePacker", "CK.RuntimePacker.Benchmark", "CK.Helper.Runtime", "CK.SAS.Runtime" };
            var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToHashSet();
            var assemblies = wanted.ToDictionary(n => n, n => loaded.Contains(n));

            // StreamingAssets 数据（默认总表 + Atlas 目录）
            string manifest = Path.Combine(Application.streamingAssetsPath, DynamicAtlasEditorConfig.Default.manifestFileName);
            string atlasDir = Path.Combine(Application.streamingAssetsPath, CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default.atlasBaseDirectory);
            bool manifestOk = File.Exists(manifest);
            bool atlasDirOk = Directory.Exists(atlasDir);
            int sasCount = atlasDirOk ? Directory.GetFiles(atlasDir, "*" + CK.SAS.StreamingAssetStream.Extension, SearchOption.AllDirectories).Length : 0;

            // Sample 导入检查（按导入目标目录探测）
            string samplesRoot = Path.Combine(Application.dataPath, "Samples");
            bool demoImported = Directory.Exists(samplesRoot) && Directory.GetDirectories(samplesRoot, "Dynamic Atlas Demo", SearchOption.AllDirectories).Length > 0;
            bool benchImported = Directory.Exists(samplesRoot) && Directory.GetDirectories(samplesRoot, "Packer Benchmark", SearchOption.AllDirectories).Length > 0;

            bool ready = assemblies["CK.DynamicAtlas.Runtime"] && assemblies["CK.DynamicAtlas.Editor"] && manifestOk && sasCount > 0;

            return new
            {
                success = true,
                packageInstalled = assemblies["CK.DynamicAtlas.Runtime"],
                assemblies,
                streamingDataReady = manifestOk && sasCount > 0,
                manifestPath = manifest,
                manifestFound = manifestOk,
                atlasDirFound = atlasDirOk,
                sasDataFileCount = sasCount,
                samplesImported = new { dynamicAtlasDemo = demoImported, packerBenchmark = benchImported },
                ready,
                message = ready
                    ? "包已就绪：核心程序集与图集流式数据齐备。可进入 Play 后调用 demo/benchmark skill。"
                    : "包未完全就绪：请检查程序集与 StreamingAssets 图集数据（可先开启构建预处理并执行一次压缩）。"
            };
        }
    }
}
#endif
