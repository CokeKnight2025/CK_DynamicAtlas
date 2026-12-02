using System.IO;
using System.Reflection;
using CK.DynamicAtlas.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// 畸形清单硬化回归（通用化收尾 Review「受限建议」项）：
    ///   AtlasDataLoader 非 LZ4 路径 int 乘法溢出可能回绕为正数逃过 len&lt;=0 检查；
    ///   清单头扫描遇空行即 break，后续版本头被跳过。
    /// 修复后：超长尺寸明确报错（lenLong &gt; int.MaxValue）、空行被 continue 跳过。
    /// 只覆盖少量明确反例与正常输入，不扩大为通用解析器整改。
    /// </summary>
    [TestFixture]
    public class ManifestHardeningTests
    {
        private string _datasetDir;      // StreamingAssets 下的数据集目录（绝对路径）
        private string _datasetRel;      // 相对 StreamingAssets 的目录名
        private DynamicAtlasConfig _cfg;

        [SetUp]
        public void SetUp()
        {
            _datasetRel = "TestAtlas_ManifestHardening";
            _datasetDir = Path.Combine(Application.streamingAssetsPath, _datasetRel);
            Directory.CreateDirectory(_datasetDir);

            _cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            _cfg.atlasBaseDirectory = _datasetRel;
            _cfg.useLZ4Compression = false; // 聚焦非 LZ4 长度计算路径
        }

        [TearDown]
        public void TearDown()
        {
            if (_cfg != null) Object.DestroyImmediate(_cfg);
            if (Directory.Exists(_datasetDir)) Directory.Delete(_datasetDir, true);
            string meta = _datasetDir + ".meta";
            if (File.Exists(meta)) File.Delete(meta);
        }

        /// <summary>用临时清单驱动私有 GetOrLoadManifest；返回 null 表示整体失败（已预期报错日志）。</summary>
        private AtlasManifest InvokeLoadManifest(string atlasName)
        {
            var loader = new AtlasDataLoader(null, null, _cfg);
            var m = typeof(AtlasDataLoader).GetMethod("GetOrLoadManifest",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(m, "AtlasDataLoader.GetOrLoadManifest 未找到（内部结构变更）");
            return (AtlasManifest)m.Invoke(loader, new object[] { atlasName });
        }

        [Test]
        public void Manifest_OversizedDimensions_FailClearly_NoOverflowWrap()
        {
            // 50000×50000：bw=bh=12502，len = 12502²×16 ≈ 2.5e9 > int.MaxValue。
            // 修复前 int 乘法溢出可能回绕为正数逃过检查；修复后必须明确失败。
            File.WriteAllText(Path.Combine(_datasetDir, "huge.txt"), "spr_0,50000,50000\n");

            LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex("长度溢出或超出支持范围"));
            var manifest = InvokeLoadManifest("huge");

            Assert.IsNull(manifest, "超出 int 范围的尺寸应整体失败，不得溢出回绕为正数通过");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Manifest_PaddedDimensionsMustFitAtlas(bool useLz4)
        {
            _cfg.atlasSize = 64;
            _cfg.padding = 4;
            _cfg.useLZ4Compression = useLz4;
            string entry = useLz4 ? "spr,60,4,16" : "spr,60,4";
            File.WriteAllText(Path.Combine(_datasetDir, "oversized.txt"), entry);

            LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex("spr.*清单整体失败"));
            Assert.IsNull(InvokeLoadManifest("oversized"));
        }

        [Test]
        public void Manifest_NormalInput_StillLoads()
        {
            // 合法数据行为不变：2 个 16×16 条目，非 LZ4。
            File.WriteAllText(Path.Combine(_datasetDir, "ok.txt"),
                "spr_a,16,16\nspr_b,16,16\n");
            var manifest = InvokeLoadManifest("ok");

            Assert.IsNotNull(manifest, "普通输入应正常解析");
            Assert.AreEqual(2, manifest.Sprites.Count);
            Assert.IsTrue(manifest.Sprites.ContainsKey("spr_a"));
            Assert.IsTrue(manifest.Sprites.ContainsKey("spr_b"));
            // 16×16 → bw=bh=4+2×paddingBlocks；offset 累计必须从 0 开始且递增。
            Assert.AreEqual(0, manifest.Sprites["spr_a"].Offset);
            Assert.Greater(manifest.Sprites["spr_b"].Offset, 0);
        }

        [Test]
        public void Manifest_BlankLineBeforeHeader_DoesNotSkipHeaderValidation()
        {
            // 头扫描修复：空行应 continue 而非 break——修复前空行使后续 #v2 头被跳过，
            // 导致 LZ4 标志未按头校验（配置 false，清单头声明 1 也未被发现）。
            File.WriteAllText(Path.Combine(_datasetDir, "blank.txt"),
                "\n#v2,2," + (int)_cfg.GetPlatformTextureFormat() + "," + _cfg.padding + ",1\nspr_a,16,16\n");

            // 清单头声明 useLZ4=1 与配置 false 不匹配 → 必须整体失败。
            LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex("LZ4 压缩标志不匹配"));
            var manifest = InvokeLoadManifest("blank");

            Assert.IsNull(manifest, "空行不应使版本头被跳过；头配置不匹配必须整体失败");
        }
    }
}
