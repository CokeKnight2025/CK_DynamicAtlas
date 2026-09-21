using System;
using System.IO;
using System.Threading;
using CK.DynamicAtlas.Runtime.Testing;

namespace CK.DynamicAtlas.Tests.Runtime
{
    /// <summary>
    /// 可控延迟/阻塞字节流源：在 <see cref="IStreamingSource"/> 上叠加「时序」异常注入能力，
    /// 用于复现「IO 进行中组件被销毁」「异步结果迟到」等生产者-消费者竞态。
    /// <para>
    /// 与 <see cref="FakeStreamingSource"/>（注入数据内容异常：短读/越界/损坏）互补——
    /// 本类注入<b>时序</b>异常（延迟/阻塞），数据内容保持正常。
    /// D05：本类从生产 Runtime 程序集移入测试层，仅测试使用。
    /// </para>
    /// 典型用法（异步流销毁竞态）：
    /// <code>
    /// streamer.Source = new DelayedStreamingSource(data, DelayMode.PerByte, msPerByte: 50);
    /// streamer.Init(cfg);
    /// streamer.ProcessBatch(requests, onData, onComplete);
    /// // IO 阻塞中销毁 streamer → 观察迟到结果是否被正确回收（无 NativeArray 泄漏）
    /// </code>
    /// </summary>
    public sealed class DelayedStreamingSource : IStreamingSource
    {
        /// <summary>延迟注入方式。</summary>
        public enum DelayMode
        {
            /// <summary>不延迟，退化为普通 MemoryStream 语义（可用于数据异常场景的快速回放）。</summary>
            None,
            /// <summary>每次 Read 一次性读满请求字节，但按字节数 × <c>msPerByte</c> 阻塞（制造可控总阻塞时长）。</summary>
            PerByte,
            /// <summary>每次 Read 前固定阻塞 <c>fixedDelayMs</c> 毫秒。</summary>
            FixedPerRead,
        }

        private readonly byte[] _data;
        private readonly DelayMode _mode;
        private readonly int _msPerByte;
        private readonly int _fixedDelayMs;

        /// <summary>
        /// 创建一个内存数据流源。
        /// </summary>
        /// <param name="data">要暴露的字节内容。</param>
        /// <param name="mode">延迟注入方式。</param>
        /// <param name="msPerByte"><see cref="DelayMode.PerByte"/> 下每字节阻塞毫秒数。</param>
        /// <param name="fixedDelayMs"><see cref="DelayMode.FixedPerRead"/> 下每次 Read 阻塞毫秒数。</param>
        public DelayedStreamingSource(byte[] data, DelayMode mode = DelayMode.None, int msPerByte = 0, int fixedDelayMs = 0)
        {
            _data = data ?? Array.Empty<byte>();
            _mode = mode;
            _msPerByte = Math.Max(0, msPerByte);
            _fixedDelayMs = Math.Max(0, fixedDelayMs);
        }

        /// <summary>快捷构造：阻塞模式（按字节延迟），等价于旧 BlockingStreamingSource 的 blockReads=true。</summary>
        public static DelayedStreamingSource Blocking(byte[] data, int msPerByte = 50)
            => new DelayedStreamingSource(data, DelayMode.PerByte, msPerByte: msPerByte);

        /// <summary>快捷构造：无延迟普通内存流，等价于旧 BlockingStreamingSource 的 blockReads=false。</summary>
        public static DelayedStreamingSource Immediate(byte[] data)
            => new DelayedStreamingSource(data, DelayMode.None);

        public bool Exists(string path) => true;
        public long GetLength(string path) => _data.Length;
        public Stream Open(string path) => new DelayedStream(_data, _mode, _msPerByte, _fixedDelayMs);

        private sealed class DelayedStream : Stream
        {
            private readonly byte[] _buf;
            private readonly DelayMode _mode;
            private readonly int _msPerByte;
            private readonly int _fixedDelayMs;
            private int _pos;

            public DelayedStream(byte[] buf, DelayMode mode, int msPerByte, int fixedDelayMs)
            {
                _buf = buf;
                _mode = mode;
                _msPerByte = msPerByte;
                _fixedDelayMs = fixedDelayMs;
            }

            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => false;
            public override long Length => _buf.Length;
            public override long Position { get => _pos; set => _pos = (int)value; }
            public override void Flush() { }

            public override long Seek(long offset, SeekOrigin origin)
            {
                _pos = origin == SeekOrigin.Begin ? (int)offset : _pos + (int)offset;
                return _pos;
            }

            public override void SetLength(long value) { }
            public override void Write(byte[] buffer, int offset, int count) =>
                throw new NotSupportedException();

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_pos >= _buf.Length) return 0;
                int n = Math.Min(count, _buf.Length - _pos);
                switch (_mode)
                {
                    case DelayMode.PerByte:
                        // 一次性读满（符合上层"单次读满 CompressedSize"契约），按字节 Sleep 制造总阻塞时长
                        if (_msPerByte > 0) Thread.Sleep(n * _msPerByte);
                        break;
                    case DelayMode.FixedPerRead:
                        if (_fixedDelayMs > 0) Thread.Sleep(_fixedDelayMs);
                        break;
                }
                Array.Copy(_buf, _pos, buffer, offset, n);
                _pos += n;
                return n;
            }
        }
    }
}
