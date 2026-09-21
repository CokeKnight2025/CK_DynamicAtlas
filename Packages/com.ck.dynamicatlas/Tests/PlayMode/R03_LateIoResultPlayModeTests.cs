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
    /// R17-05 修正：R-03 迟到结果测试使用门闩流（GatedStreamingSource）精确控制
    /// 「IO 在飞」窗口——先确认读取已开始，再销毁组件，再放行读取，确定性复现交错。
    /// 对 Async/Resident 双流断言销毁协议：销毁后无业务回调、结果队列与缓存无残留写入、
    /// NativeArray 全部回收、_isRunning=false。不再以 Unity fake-null 充当资源断言。
    /// </summary>
    [TestFixture]
    public class R03_LateIoResultPlayModeTests
    {
        private static readonly BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnityTest]
        public IEnumerator R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked()
        {
            yield return RunGatedDestroyScenario<AsyncPaddedStreamer>(isResident: false);
            yield return RunGatedDestroyScenario<ResidentBytesStreamer>(isResident: true);
        }

        private static IEnumerator RunGatedDestroyScenario<T>(bool isResident) where T : MonoBehaviour
        {
            string streamerName = typeof(T).Name;
            var realData = new byte[16]; // 1 个 block
            for (int i = 0; i < realData.Length; i++) realData[i] = (byte)(i + 1);
            var gate = new GatedStreamingSource(realData);

            var go = new GameObject("R03_Gated_" + streamerName);
            var streamer = go.AddComponent<T>();

            var cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            cfg.useLZ4Compression = false;
            cfg.padding = 0;

            int businessCallbacks = 0;
            int batchCompletions = 0;

            var requests = new System.Collections.Generic.List<AsyncPaddedStreamer.IORequest>
            {
                new AsyncPaddedStreamer.IORequest
                {
                    Id = 0,
                    FilePath = "gated_atlas",
                    Offset = 0,
                    CompressedSize = 16,
                    Width = 4,
                    Height = 4,
                    TotalFileSize = 16
                }
            };

            if (streamer is AsyncPaddedStreamer async)
            {
                async.Source = gate;
                async.Init(cfg);
                async.ProcessBatch(requests,
                    (id, containerSize, data) => { businessCallbacks++; if (data.IsCreated) data.Dispose(); },
                    () => batchCompletions++);
            }
            else
            {
                var resident = (ResidentBytesStreamer)(object)streamer;
                resident.Source = gate;
                resident.Init(cfg);
                resident.ProcessBatch(requests,
                    (id, containerSize, data) => { businessCallbacks++; if (data.IsCreated) data.Dispose(); },
                    () => batchCompletions++);
            }

            // 1. 等待 IO 线程真实进入 Open（读取已开始，在飞窗口确定）
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!gate.Entered.IsSet && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsTrue(gate.Entered.IsSet, $"{streamerName}：IO 线程未在 5s 内进入 Open，测试前置条件不成立");

            // 2. IO 在飞时销毁组件（OnDestroy 关门闩 + 等待在飞交接 + drain）
            Object.Destroy(go);
            yield return null; // 确保 OnDestroy 已执行

            // 3. 放行闸门，迟到结果到来；按协议应被任务自行终结，不写队列/缓存
            gate.Gate.Set();
            yield return new WaitForSeconds(1.0f);

            // ── 行为断言 ──
            Assert.AreEqual(0, businessCallbacks,
                $"{streamerName}：销毁后不得再触发业务数据回调");
            // AsyncPaddedStreamer 的 OnDestroy 会主动补发一次批次完成通知（既有设计，发生在销毁帧内）；
            // ResidentBytesStreamer 销毁后须完全静默（迟到任务自行终结批次，不触发回调）。
            if (isResident)
                Assert.AreEqual(0, batchCompletions,
                    $"{streamerName}：销毁后不得再触发批次完成回调");
            else
                Assert.LessOrEqual(batchCompletions, 1,
                    $"{streamerName}：批次完成回调至多一次（销毁帧内的收尾通知），放行后不得再触发");

            // ── 资源断言（反射仅作诊断辅助，核对队列/缓存/运行标志的实际状态）──
            Assert.IsFalse((bool)GetField(streamer, "_isRunning"),
                $"{streamerName}：销毁后 _isRunning 应为 false");

            var queue = (System.Collections.ICollection)GetField(streamer, "_resultQueue");
            Assert.AreEqual(0, queue.Count,
                $"{streamerName}：销毁后结果队列应为空（迟到结果未写入无消费者队列）");

            if (isResident)
            {
                var cache = (System.Collections.ICollection)GetField(streamer, "_memoryCache");
                Assert.AreEqual(0, cache.Count,
                    "ResidentBytesStreamer：销毁后缓存应为空（销毁后不得重新填充缓存）");
            }

            // 队列中任何残留结果的 NativeArray 都必须已回收（此处队列应为空，双重保险）
            foreach (var item in queue)
            {
                var dataField = item.GetType().GetField("Data");
                if (dataField == null) continue;
                var arr = (Unity.Collections.NativeArray<byte>)dataField.GetValue(item);
                Assert.IsFalse(arr.IsCreated, $"{streamerName}：残留结果的 NativeArray 未回收");
            }

            Object.DestroyImmediate(cfg);
        }

        private static object GetField(object target, string name)
        {
            var field = target.GetType().GetField(name, PrivateInstance);
            Assert.IsNotNull(field, $"反射诊断：{target.GetType().Name} 缺少字段 {name}");
            return field.GetValue(target);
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
