using System.Reflection;
using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Runtime.Testing;
using CK.DynamicAtlas.Tests.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// T3 / R-01 缺陷复现：ResidentBytesStreamer 缓存超时。
    ///
    /// 根因：`_releaseTicks` 字段只声明、比较，**从未在 Init 中赋值**（恒为 0）。
    /// 后果：autoReleaseSeconds=30 配置完全不生效，Update 第一帧就把刚写入的缓存驱逐；
    ///       同时 async 等待者从缓存重新取 blob 存在竞态。
    ///
    /// 期望的失败模式（摘掉 Ignore 后当前代码必失败）：
    ///   时钟只推进 1 秒（远小于 30s 阈值），缓存仍被驱逐 → 断言「不应驱逐」失败。
    ///
    /// 修复落地（F1：Init 里 _releaseTicks = Clock.TicksFromSeconds(cfg.residentAutoReleaseSeconds)）
    /// 后本用例转绿。
    /// </summary>
    [TestFixture]
    public class R01_CacheTimeoutReproTests
    {
        private const float AutoReleaseSeconds = 30f;

        private static readonly FieldInfo MemoryCacheField =
            typeof(ResidentBytesStreamer).GetField("_memoryCache",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo ReleaseTicksField =
            typeof(ResidentBytesStreamer).GetField("_releaseTicks",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly MethodInfo UpdateMethod =
            typeof(ResidentBytesStreamer).GetMethod("Update",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private static void InvokePrivateUpdate(ResidentBytesStreamer streamer)
            => UpdateMethod.Invoke(streamer, null);

        /// <summary>取私有 _memoryCache 的原始对象（反射操作，不做泛型转换）。</summary>
        private static object GetCache(ResidentBytesStreamer streamer)
            => MemoryCacheField.GetValue(streamer);

        private static void CacheAdd(object cache, string key, object blob)
        {
            // ConcurrentDictionary<string, ResidentBlob>.TryAdd
            var tryAdd = cache.GetType().GetMethod("TryAdd");
            bool ok = (bool)tryAdd.Invoke(cache, new[] { key, blob });
            if (!ok) throw new System.InvalidOperationException($"TryAdd({key}) failed");
        }

        private static bool CacheContains(object cache, string key)
        {
            var containsKey = cache.GetType().GetMethod("ContainsKey");
            return (bool)containsKey.Invoke(cache, new object[] { key });
        }

        private static object MakeBlob(long lastAccessTick)
        {
            // ResidentBlob 是 private nested class，反射构造
            var blobType = typeof(ResidentBytesStreamer).GetNestedType("ResidentBlob",
                BindingFlags.NonPublic);
            var blob = System.Activator.CreateInstance(blobType);
            blobType.GetField("Data").SetValue(blob, new byte[] { 1, 2, 3, 4 });
            blobType.GetField("LastAccessTick").SetValue(blob, lastAccessTick);
            return blob;
        }

        [Test]
        public void R01_Cache_NotEvicted_BeforeAutoReleaseSeconds()
        {
            var go = new GameObject("R01_CacheTimeout");
            try
            {
                var streamer = go.AddComponent<ResidentBytesStreamer>();
                var clock = new FakeAtlasClock();
                streamer.Clock = clock;

                var cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
                cfg.residentAutoReleaseSeconds = AutoReleaseSeconds;
                streamer.Init(cfg);

                // 时钟位于 T0，向缓存塞入一个 blob（LastAccessTick = T0）
                var cache = GetCache(streamer);
                CacheAdd(cache, "atlas_x", MakeBlob(clock.GetTimestamp()));

                // 只推进 1 秒（远小于 30s 阈值）
                clock.Advance(1f);

                // 手工触发 Update（等同于一帧）
                InvokePrivateUpdate(streamer);

                // 期望：30s 未到，缓存应仍在
                // 实际（修复前）：_releaseTicks == 0，currentTick - LastAccessTick = 1s 的 tick > 0 → 立即驱逐
                Assert.IsTrue(CacheContains(cache, "atlas_x"),
                    "R-01 复现：autoReleaseSeconds=30 但缓存 1 秒内即被驱逐（_releaseTicks 未赋值恒为 0）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void R01_ReleaseTicks_IsInitialized_AfterInit()
        {
            // 白盒断言：Init 必须把 autoReleaseSeconds 换算为 tick 并赋给 _releaseTicks。
            // 修复前恒为 0 → 失败；F1 修复后 = 30 * Frequency → 转绿。
            var go = new GameObject("R01_ReleaseTicks");
            try
            {
                var streamer = go.AddComponent<ResidentBytesStreamer>();
                var clock = new FakeAtlasClock();
                streamer.Clock = clock;

                var cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
                cfg.residentAutoReleaseSeconds = AutoReleaseSeconds;
                streamer.Init(cfg);

                long releaseTicks = (long)ReleaseTicksField.GetValue(streamer);
                long expected = clock.TicksFromSeconds(AutoReleaseSeconds);
                Assert.AreEqual(expected, releaseTicks,
                    "R-01 复现：Init 未将 residentAutoReleaseSeconds 换算写入 _releaseTicks（当前恒为 0）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
