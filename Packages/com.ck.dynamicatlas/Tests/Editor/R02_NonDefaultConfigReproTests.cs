using System.Reflection;
using CK.DynamicAtlas.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// T3 / R-02 缺陷复现：非默认 DynamicAtlasConfig 注入 AtlasManager.Init 后，
    /// Loader / Streamer 内部仍读 DynamicAtlasConfig.Default → 路径 / padding / LZ4 / 阈值不一致。
    ///
    /// 病灶锚点（评估报告 §R-02）：
    ///   AtlasDataLoader.cs:33   ResidentThresholdBytes => DynamicAtlasConfig.Default.residentThresholdBytes
    ///   AtlasDataLoader.cs:56   GetOrLoadManifest 用 Default.atlasBaseDirectory / padding / useLZ4Compression
    ///   AtlasDataLoader.cs:134  Load 用 Default.atlasBaseDirectory / GetPlatformTextureFormat / padding
    ///   AsyncPaddedStreamer.cs:55,89  IOThreadLoop 用 Default.ioReadBufferSize / minContainerSize / useLZ4Compression
    ///   ResidentBytesStreamer.cs:114,187 ProcessBatch / ProcessSingleRequestAsync 用 Default.useLZ4Compression / minContainerSize
    ///
    /// 期望的失败模式（摘掉 Ignore 后当前代码必失败）：
    ///   用 OverrideDefault 注入一个阈值=1 的 cfg，AtlasManager.Init 之后
    ///   AtlasDataLoader 的分类阈值仍等于旧的 Default.residentThresholdBytes（5MB），而非注入的 1。
    ///
    /// 修复落地（F1：Init 主线程把 cfg 转不可变快照传入 Loader / Streamer）后本用例转绿。
    /// </summary>
    [TestFixture]
    public class R02_NonDefaultConfigReproTests
    {
        private static readonly PropertyInfo ResidentThresholdProp =
            typeof(AtlasDataLoader).GetProperty("ResidentThresholdBytes",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo DataLoaderField =
            typeof(AtlasManager).GetField("_dataLoader",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private DynamicAtlasConfig _savedDefault;

        [SetUp]
        public void SaveDefault()
        {
            _savedDefault = DynamicAtlasConfig.Default;
        }

        [TearDown]
        public void RestoreDefault()
        {
            DynamicAtlasConfig.OverrideDefault(_savedDefault);
        }

        [Test]
        public void R02_ResidentThreshold_UsesInjectedConfig_NotDefault()
        {
            // 注入一个非默认配置：常驻阈值=1 字节（任何图集都应走异步流式）
            var injected = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            injected.residentThresholdBytes = 1;

            var go = new GameObject("R02_ConfigCheck");
            try
            {
                var mgr = go.AddComponent<AtlasManager>();
                mgr.Init(injected);

                // 此刻 AtlasDataLoader 内部读到的阈值应是注入的 1
                // 实际（修复前）：ResidentThresholdBytes 静态属性硬读 Default，Default 仍是 Resources/SOA 里的 5MB
                var loader = DataLoaderField.GetValue(mgr);
                long threshold = (long)ResidentThresholdProp.GetValue(loader);
                Assert.AreEqual(1L, threshold,
                    "R-02 复现：AtlasDataLoader 仍读 DynamicAtlasConfig.Default（5MB）而非注入的 cfg（1B）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void R02_AtlasBaseDirectory_UsesInjectedConfig_NotDefault()
        {
            // 注入一个非默认基路径
            var injected = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            injected.atlasBaseDirectory = "InjectedAtlasDir";
            DynamicAtlasConfig.OverrideDefault(injected);

            var go = new GameObject("R02_PathCheck");
            try
            {
                var mgr = go.AddComponent<AtlasManager>();
                mgr.Init(injected);

                // 再换一个「Default」改回去，模拟另一处读取
                var other = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
                other.atlasBaseDirectory = "OtherDefaultDir";
                DynamicAtlasConfig.OverrideDefault(other);

                // 修复前：Loader 每次现读 Default → 读到 "OtherDefaultDir"
                // 期望：Init 时快照 → 仍读到 "InjectedAtlasDir"
                var snapshotField = typeof(AtlasDataLoader).GetField("_cfgSnapshot",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(snapshotField,
                    "R-02 复现：AtlasDataLoader 缺少 Init 快照字段（_cfgSnapshot），仍在每次读取时访问 DynamicAtlasConfig.Default");

                var loader = DataLoaderField.GetValue(mgr);
                var snapshot = snapshotField.GetValue(loader) as DynamicAtlasConfig;
                Assert.IsNotNull(snapshot, "R-02 复现：AtlasManager.Init 未把 cfg 快照传入 AtlasDataLoader");
                Assert.AreEqual("InjectedAtlasDir", snapshot.atlasBaseDirectory,
                    "R-02 复现：快照基路径被后续 OverrideDefault 污染（读到了 OtherDefaultDir 而非 Init 时的 InjectedAtlasDir）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
