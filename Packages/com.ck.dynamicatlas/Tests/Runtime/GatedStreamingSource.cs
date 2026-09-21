using System;
using System.IO;
using System.Threading;
using CK.DynamicAtlas.Runtime.Testing;

namespace CK.DynamicAtlas.Tests.Runtime
{
    /// <summary>
    /// 门闩字节流源（R17-05 销毁竞态测试工具）：Open 被调用时置位 <see cref="Entered"/>，
    /// 然后阻塞直到测试主线程释放 <see cref="Gate"/>。
    /// 相比 <see cref="DelayedStreamingSource"/> 的固定 Sleep，门闩让测试精确控制
    /// 「IO 在飞」窗口：先确认读取已开始 → 销毁组件 → 再放行读取，
    /// 确定性复现「销毁后迟到结果」交错，而不是靠概率等待。
    /// </summary>
    public sealed class GatedStreamingSource : IStreamingSource
    {
        /// <summary>IO 线程已进入 Open（读取已开始）。</summary>
        public readonly ManualResetEventSlim Entered = new ManualResetEventSlim(false);

        /// <summary>放行闸门：测试主线程 Set 后 Open 才返回数据。</summary>
        public readonly ManualResetEventSlim Gate = new ManualResetEventSlim(false);

        /// <summary>有界等待上限，防止测试挂死。</summary>
        private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(30);

        private readonly byte[] _data;

        public GatedStreamingSource(byte[] data)
        {
            _data = data ?? Array.Empty<byte>();
        }

        public bool Exists(string path) => true;
        public long GetLength(string path) => _data.Length;

        public Stream Open(string path)
        {
            Entered.Set();
            if (!Gate.Wait(GateTimeout))
                throw new TimeoutException("[GatedStreamingSource] 等待测试闸门超时（30s），测试未放行。");
            return new MemoryStream(_data, writable: false);
        }
    }
}
