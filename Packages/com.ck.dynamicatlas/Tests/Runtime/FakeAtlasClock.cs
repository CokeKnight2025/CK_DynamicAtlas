using CK.DynamicAtlas.Runtime.Testing;

namespace CK.DynamicAtlas.Tests.Runtime
{
    /// <summary>
    /// T3 测试替身：可控时钟，配合 R-01（缓存超时）复现。
    /// 完全由测试代码推进时间，不依赖真实 Stopwatch。
    /// </summary>
    public sealed class FakeAtlasClock : IAtlasClock
    {
        private readonly long _ticksPerSecond;
        private long _now;

        /// <param name="ticksPerSecond">等效 Stopwatch.Frequency，默认与系统一致。</param>
        public FakeAtlasClock(long ticksPerSecond = 0)
        {
            _ticksPerSecond = ticksPerSecond > 0
                ? ticksPerSecond
                : System.Diagnostics.Stopwatch.Frequency;
        }

        public long GetTimestamp() => _now;

        public long TicksFromSeconds(float seconds) => (long)(seconds * _ticksPerSecond);

        /// <summary>推进时钟（秒）。</summary>
        public void Advance(float seconds) => _now += TicksFromSeconds(seconds);

        /// <summary>推进时钟（tick）。</summary>
        public void AdvanceTicks(long ticks) => _now += ticks;
    }
}
