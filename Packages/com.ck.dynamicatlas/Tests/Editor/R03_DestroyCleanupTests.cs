using System.Reflection;
using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Tests.Runtime;
using NUnit.Framework;
using UnityEngine;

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

        // CO-07：R-03 迟到结果测试已迁移至 PlayMode（R03_LateIoResultPlayModeTests），
        // EditMode 末尾无条件 Assert.Pass 无实际断言价值。
        // PlayMode 版本包含线程退出断言与配置快照销毁断言。
    }
}
