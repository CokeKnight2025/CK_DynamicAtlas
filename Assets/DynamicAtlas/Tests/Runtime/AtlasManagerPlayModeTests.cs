using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CK.DynamicAtlas.Runtime;

namespace CK.DynamicAtlas.Tests
{
    /// <summary>
    /// AtlasManager 核心 PlayMode 测试。
    /// 覆盖生命周期、水位线状态、FreeAll 清理等不依赖真实图集数据的场景。
    /// 注意：需要真实 .sasdata 数据的加载/卸载/Repack 测试需要 fixture 数据，当前标记为骨架。
    /// </summary>
    public class AtlasManagerPlayModeTests
    {
        private GameObject _managerGO;
        private AtlasManager _manager;
        private DynamicAtlasConfig _config;

        [SetUp]
        public void SetUp()
        {
            _managerGO = new GameObject("TestAtlasManager");
            _manager = _managerGO.AddComponent<AtlasManager>();

            // 使用代码创建的临时配置，避免依赖 Resources 中的 asset
            _config = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            // 触发 OnEnable 初始化默认值
            var enableMethod = typeof(DynamicAtlasConfig).GetMethod("OnEnable",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            enableMethod?.Invoke(_config, null);

            // 覆盖调试开关，避免测试时创建 DebugCanvas
            _config.debug = new AtlasDebugConfig
            {
                enableDebugCanvas = false,
                enableBatchLog = false,
                enableRepackLog = false,
                enableMemoryLog = false
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (_managerGO != null)
            {
                Object.Destroy(_managerGO);
                _managerGO = null;
                _manager = null;
            }
            if (_config != null)
            {
                Object.Destroy(_config);
                _config = null;
            }
        }

        // =====================================================================
        // 初始化
        // =====================================================================

        [UnityTest]
        public IEnumerator Init_CreatesRuntimeAtlas()
        {
            _manager.Init(_config);
            yield return null; // 等待一帧让协程启动

            Assert.IsNotNull(_manager.RuntimeAtlas, "Init 后 RuntimeAtlas 应被创建");
            Assert.AreEqual(_config.core.atlasSize, _manager.RuntimeAtlas.width);
            Assert.AreEqual(_config.core.atlasSize, _manager.RuntimeAtlas.height);
        }

        [UnityTest]
        public IEnumerator Init_InitializesStreamers()
        {
            _manager.Init(_config);
            yield return null;

            Assert.IsNotNull(_manager.PaddedStreamer, "PaddedStreamer 应被初始化");
            Assert.IsNotNull(_manager.ResidentStreamer, "ResidentStreamer 应被初始化");
        }

        [UnityTest]
        public IEnumerator Init_WatermarksMatchConfig()
        {
            _manager.Init(_config);
            yield return null;

            Assert.AreEqual(_config.repack.highWatermark, _manager.HighWatermark, 0.001f);
            Assert.AreEqual(_config.repack.lowWatermark, _manager.LowWatermark, 0.001f);
        }

        // =====================================================================
        // 水位线状态
        // =====================================================================

        [UnityTest]
        public IEnumerator Watermark_InitialState_NoHits()
        {
            _manager.Init(_config);
            yield return null;

            Assert.IsFalse(_manager.HasHitHighWatermark, "初始状态不应触发高水位");
            Assert.IsFalse(_manager.HasHitLowWatermark, "初始状态不应触发低水位");
            Assert.IsFalse(_manager.IsRepacking, "初始状态不应在 Repack 中");
        }

        [UnityTest]
        public IEnumerator Watermark_SetClampsToValidRange()
        {
            _manager.Init(_config);
            yield return null;

            _manager.HighWatermark = 1.5f;
            Assert.AreEqual(1f, _manager.HighWatermark, 0.001f, "高水位应被钳制到 1");

            _manager.HighWatermark = -0.5f;
            Assert.AreEqual(0f, _manager.HighWatermark, 0.001f, "高水位应被钳制到 0");

            _manager.LowWatermark = 2.0f;
            Assert.AreEqual(1f, _manager.LowWatermark, 0.001f, "低水位应被钳制到 1");
        }

        // =====================================================================
        // 占用率查询
        // =====================================================================

        [UnityTest]
        public IEnumerator UsagePercentage_InitiallyZero()
        {
            _manager.Init(_config);
            yield return null;

            Assert.AreEqual(0f, _manager.GetActualUsagePercentage(), 0.001f);
            Assert.AreEqual(0f, _manager.GetEstimatedUsagePercentage(), 0.001f);
        }

        // =====================================================================
        // GetDataList
        // =====================================================================

        [UnityTest]
        public IEnumerator GetDataList_UnknownAtlas_ReturnsNull()
        {
            _manager.Init(_config);
            yield return null;

            Assert.IsNull(_manager.GetDataList("nonexistent_atlas"));
        }

        // =====================================================================
        // FreeAll
        // =====================================================================

        [UnityTest]
        public IEnumerator FreeAll_ResetsState()
        {
            _manager.Init(_config);
            yield return null;

            _manager.FreeAll();
            yield return null;

            Assert.IsFalse(_manager.HasHitHighWatermark);
            Assert.IsFalse(_manager.HasHitLowWatermark);
            Assert.IsFalse(_manager.IsRepacking);
            Assert.AreEqual(0f, _manager.GetActualUsagePercentage(), 0.001f);
        }

        // =====================================================================
        // OnDestroy 清理
        // =====================================================================

        [UnityTest]
        public IEnumerator OnDestroy_CleansUpResources()
        {
            _manager.Init(_config);
            yield return null;

            var atlasRef = _manager.RuntimeAtlas;
            Assert.IsNotNull(atlasRef);

            Object.Destroy(_managerGO);
            yield return null; // 等待 OnDestroy 执行

            // runtimeAtlas 应被销毁（Unity  fake null）
            Assert.IsTrue(atlasRef == null, "OnDestroy 应销毁 runtimeAtlas");
            _managerGO = null; // 防止 TearDown 重复销毁
        }

        // =====================================================================
        // 骨架：需要 fixture 数据的测试（后续补充）
        // =====================================================================

        // TODO: 需要最小图集 fixture 数据后才能自动化的测试：
        // [UnityTest] EnsureRegionLoaded_ThenUnload_LifecycleCorrect()
        // [UnityTest] EnsureRegionLoaded_CallbackInvoked()
        // [UnityTest] LoadFailure_RecordMarkedFailed()
        // [UnityTest] RepackDuringLoad_PendingLoadsDeferred()
        // [UnityTest] HighWatermark_TriggersAfterLoad()
    }
}
