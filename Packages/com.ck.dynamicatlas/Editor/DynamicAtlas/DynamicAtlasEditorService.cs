using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace CK.DynamicAtlas.Editor
{
    /// <summary>
    /// Host-independent editor services for CK Dynamic Atlas: package/sample discovery,
    /// atlas data generation, scene opening and install verification.
    ///
    /// This class is the single business-logic entry point. Transports (UnitySkills REST
    /// skills, MCP adapters, menu items, CI scripts) should only map parameters/results
    /// onto these methods and must not re-implement the logic. In particular, locating
    /// the package and its samples goes through PackageInfo.resolvedPath so embedded,
    /// local-disk and Git-cache installs all work.
    /// </summary>
    public static class DynamicAtlasEditorService
    {
        public const string PackageId = "com.ck.dynamicatlas";

        public const string DemoSampleDir = "DynamicAtlasDemo";       // Samples~ source dir
        public const string BenchmarkSampleDir = "PackerBenchmark";
        public const string DemoSceneFile = "SampleScene.unity";
        public const string BenchmarkSceneFile = "Benchmark.unity";

        private const string DemoDisplayName = "Dynamic Atlas Demo";
        private const string BenchmarkDisplayName = "Packer Benchmark";

        // ------------------------------------------------------------------
        // PackageInfo (cached per domain reload)
        // ------------------------------------------------------------------

        private static PackageInfo _packageInfo;
        private static bool _packageInfoResolved;

        /// <summary>PackageInfo for this package; null when the package is not resolvable.</summary>
        public static PackageInfo Info
        {
            get
            {
                if (!_packageInfoResolved)
                {
                    _packageInfo = PackageInfo.FindForAssembly(typeof(DynamicAtlasEditorService).Assembly);
                    _packageInfoResolved = true;
                }
                return _packageInfo;
            }
        }

        /// <summary>Resolved on-disk package root (forward slashes); null when unresolvable.</summary>
        public static string ResolvedPath => Info?.resolvedPath?.Replace("\\", "/");

        /// <summary>Actual package version from PackageInfo (never hard-coded).</summary>
        public static string Version => Info?.version;

        // ------------------------------------------------------------------
        // Sample discovery
        // ------------------------------------------------------------------

        public readonly struct SampleDescriptor
        {
            public readonly string SampleDir;      // directory under Samples~
            public readonly string DisplayName;    // Unity import display name
            public readonly string SceneFile;      // scene asset file name

            public SampleDescriptor(string sampleDir, string displayName, string sceneFile)
            {
                SampleDir = sampleDir;
                DisplayName = displayName;
                SceneFile = sceneFile;
            }
        }

        /// <summary>Map a loose sample token ("demo"/"benchmark"/null) to a descriptor.</summary>
        public static SampleDescriptor MapSample(string sample)
        {
            if (!string.IsNullOrWhiteSpace(sample) && sample.Trim().ToLowerInvariant().Contains("bench"))
                return new SampleDescriptor(BenchmarkSampleDir, BenchmarkDisplayName, BenchmarkSceneFile);
            return new SampleDescriptor(DemoSampleDir, DemoDisplayName, DemoSceneFile);
        }

        /// <summary>Absolute path of the sample source directory inside the resolved package; null when not found.</summary>
        public static string GetSampleSourceDir(SampleDescriptor sample)
        {
            string root = ResolvedPath;
            if (string.IsNullOrEmpty(root)) return null;
            string dir = Path.GetFullPath(Path.Combine(root, "Samples~", sample.SampleDir)).Replace("\\", "/");
            return Directory.Exists(dir) ? dir : null;
        }

        /// <summary>
        /// Locate the imported scene asset for a sample by GUID-based search.
        /// Matches the sample directory name as a path segment and the exact scene file
        /// name, so same-named scenes from other assets are not misidentified.
        /// Also recognizes Unity Package Manager's official import path
        /// (Assets/Samples/&lt;PackageDisplayName&gt;/&lt;version&gt;/&lt;SampleDir&gt;).
        /// Returns null when not imported.
        /// </summary>
        public static string FindImportedScenePath(SampleDescriptor sample)
        {
            string sceneName = Path.GetFileNameWithoutExtension(sample.SceneFile);
            string dirSegment = "/" + sample.SampleDir + "/";

            // 官方 Package Manager 导入路径段：/CK Dynamic Atlas/<version>/DynamicAtlasDemo/
            string officialSegment = Info != null
                ? $"/{Info.displayName}/{Version}/{sample.SampleDir}/"
                : null;

            return AssetDatabase.FindAssets(sceneName + " t:Scene")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p =>
                {
                    string norm = p.Replace("\\", "/");
                    if (!norm.EndsWith("/" + sample.SceneFile, StringComparison.OrdinalIgnoreCase))
                        return false;
                    // 匹配自定义导入路径段
                    if (norm.IndexOf(dirSegment, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                    // 匹配官方 Package Manager 导入路径段
                    if (officialSegment != null &&
                        norm.IndexOf(officialSegment, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                    return false;
                });
        }

        /// <summary>True when the sample appears to be imported (scene locatable).</summary>
        public static bool IsSampleImported(SampleDescriptor sample) => FindImportedScenePath(sample) != null;

        // ------------------------------------------------------------------
        // Sample import (does NOT delete pre-existing user content)
        // ------------------------------------------------------------------

        public struct SampleImportResult
        {
            public bool Success;
            public bool Imported;
            public bool AlreadyImported;
            public string ScenePath;
            public string Error;

            public static SampleImportResult Fail(string error) =>
                new SampleImportResult { Success = false, Error = error };
        }

        /// <summary>
        /// Import a sample into Assets/Samples/&lt;display&gt;/&lt;version&gt;/&lt;dir&gt;.
        /// Idempotent. When the destination directory already exists but the scene cannot
        /// be located (incomplete/conflicting import), the import is refused and reported
        /// instead of recursively deleting the user's directory.
        /// </summary>
        public static SampleImportResult ImportSample(SampleDescriptor sample)
        {
            string existingScene = FindImportedScenePath(sample);
            if (existingScene != null)
                return new SampleImportResult { Success = true, AlreadyImported = true, ScenePath = existingScene };

            string srcRoot = GetSampleSourceDir(sample);
            if (srcRoot == null)
                return SampleImportResult.Fail(
                    $"未找到 Sample 源目录 Samples~/{sample.SampleDir}（ResolvedPath={ResolvedPath ?? "null"}）。");

            string version = Version ?? "unknown";
            string dstRoot = Path.Combine(Application.dataPath, "Samples", sample.DisplayName, version, sample.SampleDir)
                .Replace("\\", "/");

            if (Directory.Exists(dstRoot))
            {
                // 目录存在但场景找不到 = 不完整导入或与用户内容冲突。拒绝递归删除（A-02 修复）。
                return SampleImportResult.Fail(
                    $"目标目录已存在但无法定位场景 {sample.SceneFile}：{dstRoot}。" +
                    "可能是不完整导入或与用户内容冲突。请人工检查该目录后重试（服务不会递归删除已存在目录）。");
            }

            try
            {
                CopyDirectory(srcRoot, dstRoot);
                AssetDatabase.Refresh();
            }
            catch (Exception ex)
            {
                return SampleImportResult.Fail($"导入 Sample 失败: {ex.Message}");
            }

            string scenePath = FindImportedScenePath(sample);
            if (scenePath == null)
                return SampleImportResult.Fail($"文件已复制到 {dstRoot}，但导入后仍无法定位场景 {sample.SceneFile}。");

            return new SampleImportResult { Success = true, Imported = true, ScenePath = scenePath };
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

        // ------------------------------------------------------------------
        // Atlas data generation
        // ------------------------------------------------------------------

        public struct GenerateDataResult
        {
            public bool Generated;
            public int SasDataFileCount;
            public string AtlasDir;
            public string Error;

            public static GenerateDataResult Fail(string error, string atlasDir) =>
                new GenerateDataResult { Generated = false, AtlasDir = atlasDir, Error = error };
        }

        /// <summary>
        /// Run the editor compression pipeline and verify that THIS run produced data:
        /// every atlas listed in the manifest must have a readable, non-empty .sasdata.
        /// Pre-existing stale files alone never count as success.
        /// </summary>
        public static GenerateDataResult GenerateAtlasData()
        {
            var runtimeCfg = CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default;
            string atlasDir = Path.Combine(Application.streamingAssetsPath, runtimeCfg.atlasBaseDirectory);

            try
            {
                if (!AtlasDataCompression.Execute())
                    return GenerateDataResult.Fail("压缩管线未生成数据（源图目录不存在或为空）。", atlasDir);
            }
            catch (Exception ex)
            {
                return GenerateDataResult.Fail($"生成图集数据异常: {ex.Message}", atlasDir);
            }

            // A-04 修复：以本次生成的总表为准逐条核验，而不是只数目录里的旧文件。
            string manifestPath = Path.Combine(Application.streamingAssetsPath, DynamicAtlasEditorConfig.Default.manifestFileName);
            if (!File.Exists(manifestPath))
                return GenerateDataResult.Fail(
                    $"压缩执行后未找到总表 {manifestPath}（源图缺失或压缩被跳过）。", atlasDir);

            string[] atlasNames = File.ReadAllLines(manifestPath)
                .Select(l => l.Trim())
                .Where(l => l.Length > 0 && !l.StartsWith("#")) // 跳过 #v2 清单头/注释行
                .ToArray();

            if (atlasNames.Length == 0)
                return GenerateDataResult.Fail("总表为空：没有任何图集条目（源图缺失）。", atlasDir);

            var missing = new List<string>();
            foreach (var name in atlasNames)
            {
                string dataPath = Path.Combine(atlasDir, name + CK.SAS.StreamingAssetStream.Extension);
                var fi = new FileInfo(dataPath);
                if (!fi.Exists || fi.Length <= 0)
                    missing.Add(name);
            }

            if (missing.Count > 0)
                return GenerateDataResult.Fail(
                    $"总表列出 {atlasNames.Length} 个图集，但 {missing.Count} 个缺少有效 .sasdata：{string.Join(", ", missing.Take(5))}",
                    atlasDir);

            int count = Directory.Exists(atlasDir)
                ? Directory.GetFiles(atlasDir, "*" + CK.SAS.StreamingAssetStream.Extension, SearchOption.AllDirectories).Length
                : 0;

            return new GenerateDataResult { Generated = true, SasDataFileCount = count, AtlasDir = atlasDir };
        }

        // ------------------------------------------------------------------
        // Scene opening (dirty-scene guard)
        // ------------------------------------------------------------------

        public struct OpenSceneResult
        {
            public bool Success;
            public bool Opened;
            public bool NeedsConfirmation;
            public string ScenePath;
            public string CurrentScene;
            public string Error;
        }

        /// <summary>
        /// Open a sample scene. When the active scene has unsaved changes and confirm=false,
        /// returns NeedsConfirmation without touching anything. Only after confirm=true
        /// does it open the scene (single mode, discarding unsaved changes by design).
        /// </summary>
        public static OpenSceneResult OpenSampleScene(SampleDescriptor sample, bool confirm)
        {
            string scenePath = FindImportedScenePath(sample);
            if (scenePath == null)
                return new OpenSceneResult { Success = false, Error = $"Sample 场景未找到（{sample.SceneFile}）。请先导入对应 Sample。" };

            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty && !confirm)
            {
                return new OpenSceneResult
                {
                    Success = false,
                    NeedsConfirmation = true,
                    CurrentScene = active.path,
                    ScenePath = scenePath
                };
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return new OpenSceneResult { Success = true, Opened = scene.isLoaded, ScenePath = scenePath };
        }

        // ------------------------------------------------------------------
        // Install verification
        // ------------------------------------------------------------------

        /// <summary>Core assemblies that must be loaded for the package itself to be usable.</summary>
        public static readonly string[] CoreAssemblies =
        {
            "CK.DynamicAtlas.Runtime", "CK.DynamicAtlas.Editor", "CK.RuntimePacker", "CK.Helper.Runtime", "CK.SAS.Runtime"
        };

        /// <summary>Optional sample assemblies (informational only; absence does not block readiness).</summary>
        public static readonly string[] SampleAssemblies =
        {
            "CK.DynamicAtlas.Demo", "CK.RuntimePacker.Benchmark"
        };

        /// <summary>
        /// Read-only readiness snapshot: package resolution, core/sample assemblies,
        /// streaming data presence, imported samples. Does not infer success from stale data.
        /// </summary>
        public static VerificationReport VerifyInstall()
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToHashSet();
            var assemblies = CoreAssemblies.Concat(SampleAssemblies)
                .ToDictionary(n => n, n => loaded.Contains(n));

            var runtimeCfg = CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default;
            string manifest = Path.Combine(Application.streamingAssetsPath, DynamicAtlasEditorConfig.Default.manifestFileName);
            string atlasDir = Path.Combine(Application.streamingAssetsPath, runtimeCfg.atlasBaseDirectory);
            bool manifestOk = File.Exists(manifest);
            int sasCount = Directory.Exists(atlasDir)
                ? Directory.GetFiles(atlasDir, "*" + CK.SAS.StreamingAssetStream.Extension, SearchOption.AllDirectories).Length
                : 0;

            bool packageReady = CoreAssemblies.All(n => assemblies[n]) && ResolvedPath != null;
            bool dataReady = manifestOk && sasCount > 0;

            return new VerificationReport
            {
                PackageName = Info?.name ?? PackageId,
                PackageVersion = Version,
                PackageSource = Info?.source.ToString(),
                ResolvedPath = ResolvedPath,
                Assemblies = assemblies,
                PackageReady = packageReady,
                ManifestFound = manifestOk,
                ManifestPath = manifest,
                SasDataFileCount = sasCount,
                DataReady = dataReady,
                DemoImported = IsSampleImported(MapSample("demo")),
                BenchmarkImported = IsSampleImported(MapSample("benchmark"))
            };
        }

        public sealed class VerificationReport
        {
            public string PackageName;
            public string PackageVersion;
            public string PackageSource;
            public string ResolvedPath;
            public Dictionary<string, bool> Assemblies;
            public bool PackageReady;
            public bool ManifestFound;
            public string ManifestPath;
            public int SasDataFileCount;
            public bool DataReady;
            public bool DemoImported;
            public bool BenchmarkImported;
        }
    }
}
