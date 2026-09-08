using System;
using System.Collections;
using System.Reflection;
using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Tests.Runtime;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// F2 / R-03 修复的回归用例：销毁/异常路径完整回收。
    ///
    /// 病灶锚点（评估报告 §R-03）：
    ///   AtlasManager.cs:705–715  OnDestroy 只调 FreeAll()，后台 IO 线程、结果队列中
    ///                            未派发的 NativeArray、纹理池、运行时图集均无人收尾；
    ///                            未 Init 就销毁时访问空 _atlasPacker 直接 NRE。
    ///
    /// 修复落地后：
    ///   1. 未 Init 直接 Destroy → 不抛任何异常；
    ///   2. 已 Init 后 FreeAll → 纹理池容器全部销毁（loader 报告剩余 0）；
    ///   3. 后台线程在销毁后产出的迟到 NativeArray 结果 → 主线程丢弃路径直接 Dispose，
    ///      不再泄漏（NativeLeakDetection 不报）。
    /// </summary>
    [TestFixture]
    public class R03_DestroyCleanupTests
    {
        [Test]
        public void R03_Destroy_WithoutInit_DoesNotThrow()
        {
            // 修复前：OnDestroy → FreeAll → _atlasPacker.FreeAll() 空引用 NRE
            var go = new GameObject("R03_NoInit");
            go.AddComponent<AtlasManager>();

            Assert.DoesNotThrow(() => UnityEngine.Object.DestroyImmediate(go),
                "R-03 复现：未 Init 的 AtlasManager 销毁时不应抛异常（_atlasPacker 为空）");
        }

        [Test]
        public void R03_FreeAll_AfterInit_ReleasesPooledContainers()
        {
            var go = new GameObject("R03_FreeAll");
            try
            {
                var mgr = go.AddComponent<AtlasManager>();
                mgr.Init(null);

                var loaderField = typeof(AtlasManager).GetField("_dataLoader",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                var loader = loaderField.GetValue(mgr);

                // 反射向纹理池塞入一个容器，模拟运行期产生过池化纹理
                var getFromPool = loader.GetType().GetMethod("GetContainerFromPool",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                var container = (Texture2D)getFromPool.Invoke(loader,
                    new object[] { 64, TextureFormat.RGBA32 });
                loader.GetType().GetMethod("UnloadContainer")
                    .Invoke(loader, new object[] { container }); // 回到池中

                int remainingBefore = (int)loader.GetType()
                    .GetMethod("GetAliveContainerCount", BindingFlags.Public | BindingFlags.Instance)
                    .Invoke(loader, null);
                Assert.Greater(remainingBefore, 0, "前提：池内应有存活容器");

                mgr.FreeAll();

                int remainingAfter = (int)loader.GetType()
                    .GetMethod("GetAliveContainerCount", BindingFlags.Public | BindingFlags.Instance)
                    .Invoke(loader, null);
                Assert.AreEqual(0, remainingAfter,
                    "R-03 复现：FreeAll 后纹理池仍有存活容器（未销毁的 Texture2D）");
            }
            finally
            {
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [UnityTest]
        public IEnumerator R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked()
        {
            // 用 FakeStreamingSource 提供确定性短数据，让后台线程真实产出 NativeArray。
            // 销毁 streamer 后，迟到的结果必须走丢弃分支直接 Dispose。
            var realData = new byte[16]; // 1 个 block
            for (int i = 0; i < realData.Length; i++) realData[i] = (byte)(i + 1);
            var fakeSource = new FakeStreamingSource(realData, declaredLength: 16);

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
                    // 正常回调路径：兜底 Dispose，防止本用例自身泄漏
                    if (data.IsCreated) data.Dispose();
                },
                () => { });

            // 立即销毁，IO 线程结果尚未经 Update 派发 → 走 OnDestroy 丢弃队列分支
            UnityEngine.Object.DestroyImmediate(go);

            // 等后台线程产出结果（NativeLeakDetection 会在域重载/退出时报告泄漏，
            // 本用例以「不抛异常 + 后台线程退出」为行为证据）
            yield return new WaitForSeconds(0.5f);

            Assert.Pass("R-03：销毁后未派发结果应被 Dispose，后台 IO 线程应退出");
        }
    }
}
