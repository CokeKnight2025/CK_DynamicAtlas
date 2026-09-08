using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Runtime.Testing;
using NUnit.Framework;
using UnityEngine;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// T2 行为不变证据：默认注入下 Clock/Source 为系统默认实现，
    /// 且默认值与注入前现状等价（Stopwatch / StreamingAssetStream）。
    /// </summary>
    [TestFixture]
    public class InjectionSmokeTests
    {
        [Test]
        public void ResidentBytesStreamer_DefaultClock_IsSystemAtlasClock()
        {
            var go = new GameObject("T2_ClockCheck");
            try
            {
                var streamer = go.AddComponent<ResidentBytesStreamer>();
                Assert.AreSame(SystemAtlasClock.Instance, streamer.Clock,
                    "默认 Clock 必须为 SystemAtlasClock.Instance（不改默认行为）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResidentBytesStreamer_DefaultSource_IsDefaultStreamingSource()
        {
            var go = new GameObject("T2_SourceCheck");
            try
            {
                var streamer = go.AddComponent<ResidentBytesStreamer>();
                Assert.AreSame(DefaultStreamingSource.Instance, streamer.Source,
                    "默认 Source 必须为 DefaultStreamingSource.Instance（不改默认行为）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AsyncPaddedStreamer_DefaultSource_IsDefaultStreamingSource()
        {
            var go = new GameObject("T2_AsyncSourceCheck");
            try
            {
                var streamer = go.AddComponent<AsyncPaddedStreamer>();
                Assert.AreSame(DefaultStreamingSource.Instance, streamer.Source,
                    "默认 Source 必须为 DefaultStreamingSource.Instance（不改默认行为）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SystemAtlasClock_TicksFromSeconds_MatchesStopwatchFrequency()
        {
            var clock = SystemAtlasClock.Instance;
            long oneSecondTicks = clock.TicksFromSeconds(1f);
            Assert.AreEqual(System.Diagnostics.Stopwatch.Frequency, oneSecondTicks,
                "SystemAtlasClock 1 秒的 tick 数必须等于 Stopwatch.Frequency");
        }

        [Test]
        public void SystemAtlasClock_GetTimestamp_IsMonotonic()
        {
            var clock = SystemAtlasClock.Instance;
            long t1 = clock.GetTimestamp();
            long t2 = clock.GetTimestamp();
            Assert.GreaterOrEqual(t2, t1, "GetTimestamp 必须单调不减");
        }
    }
}
