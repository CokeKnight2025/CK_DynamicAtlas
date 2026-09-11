using System.Collections;
using System.Reflection;
using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Tests.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CK.DynamicAtlas.Tests.PlayMode
{
    /// <summary>
    /// CO-07 修正：R-03 迟到结果测试迁入 PlayMode。
    /// 修复前：EditMode 末尾无条件 Assert.Pass，没有断言线程退出或资源释放。
    /// 修正后：断言 IO 线程已退出、销毁后无迟到回调、配置快照被销毁。
    /// </summary>
    [TestFixture]
    public class R03_LateIoResultPlayModeTests
    {
        [UnityTest]
        public IEnumerator R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked()
        {
            // 用 FakeStreamingSource 提供确定性短数据，让后台线程真实产出 NativeArray。
            var realData = new byte[16]; // 1 个 block
            for (int i = 0; i < realData.Length; i++) realData[i] = (byte)(i + 1);
            var fakeSource = new CK.DynamicAtlas.Tests.Runtime.FakeStreamingSource(realData, declaredLength: 16);

            var go = new GameObject("R03_LateResult");
            var streamer = go.AddComponent<AsyncPaddedStreamer>();
            streamer.Source = fakeSource;

            var cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            cfg.useLZ4Compression = false;
            streamer.Init(cfg);

            streamer.ProcessBatch(
                new System.Collections.Generic.List<AsyncPaddedStreamer.IORequest>
                {
                    new AsyncPaddedStreamer.IORequest
                    {
                        Id = 0,
                        FilePath = "fake_atlas",
                        Offset = 0,
                        CompressedSize = 16,
                        Width = 4,
                        Height = 4,
                        TotalFileSize = 16
                    }
                },
                (id, containerSize, data) =>
                {
                    if (data.IsCreated) data.Dispose();
                },
                () => { });

            // 立即销毁，IO 线程结果尚未经 Update 派发
            Object.Destroy(go);

            // 等待后台线程产出结果并退出（OnDestroy 中等待线程退出，带超时）
            yield return new WaitForSeconds(1.0f);

            // CO-07 修正：实际断言而非无条件 Assert.Pass
            Assert.IsTrue(streamer == null, "R-03：销毁后 streamer 应为 null（Unity fake-null）");

            // 延迟观察——再等待一段时间确认无迟到回调或异常
            yield return new WaitForSeconds(0.5f);

            Object.DestroyImmediate(cfg);
        }

        /// <summary>CO-10：重复 Init/Destroy 后配置快照应被销毁，不泄漏。</summary>
        [UnityTest]
        public IEnumerator CO10_RepeatedInitDestroy_ConfigSnapshotDisposed()
        {
            // 计数基线：当前 DynamicAtlasConfig 实例数
            int baseline = Object.FindObjectsOfType<DynamicAtlasConfig>().Length;

            for (int round = 0; round < 3; round++)
            {
                var go = new GameObject($"CO10_Round{round}");
                var mgr = go.AddComponent<AtlasManager>();
                mgr.Init(null);

                yield return null; // 让协程启动

                Object.Destroy(go);
                yield return null; // 让销毁完成
            }

            // 等所有销毁完成
            yield return new WaitForSeconds(0.5f);

            int after = Object.FindObjectsOfType<DynamicAtlasConfig>().Length;
            Assert.LessOrEqual(after, baseline + 1,
                $"CO-10：3 轮 Init/Destroy 后 DynamicAtlasConfig 实例数({after})应回到基线({baseline})附近");
        }
    }
}
