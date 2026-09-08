namespace CK.DynamicAtlas.Runtime.Testing
{
    /// <summary>
    /// 单调时钟抽象（精度 = Stopwatch tick），便于测试注入可控时间。
    /// 默认实现 <see cref="SystemAtlasClock"/> 与现状行为完全一致。
    /// </summary>
    public interface IAtlasClock
    {
        /// <summary>等价 <see cref="System.Diagnostics.Stopwatch.GetTimestamp()"/>。</summary>
        long GetTimestamp();

        /// <summary>秒 → 该时钟的 tick 数。</summary>
        long TicksFromSeconds(float seconds);
    }

    /// <summary>默认实现：直接使用 Stopwatch，行为与现状完全一致。</summary>
    public sealed class SystemAtlasClock : IAtlasClock
    {
        public static readonly SystemAtlasClock Instance = new SystemAtlasClock();

        private SystemAtlasClock() { }

        public long GetTimestamp() => System.Diagnostics.Stopwatch.GetTimestamp();

        public long TicksFromSeconds(float seconds) =>
            (long)(seconds * System.Diagnostics.Stopwatch.Frequency);
    }
}
