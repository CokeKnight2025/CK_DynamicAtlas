using System;
using System.IO;
using CK.DynamicAtlas.Runtime.Testing;

namespace CK.DynamicAtlas.Tests.Runtime
{
    /// <summary>
    /// T3 测试替身：可控字节流源，配合 R-04（截断 / 越界 / 短读）复现。
    /// 支持三种损坏模式：
    /// 1. ShortRead  —— 真实数据长度小于声明长度，Read 读到末尾提前返回 0。
    /// 2. OutOfRange —— GetLength 返回值小于 offset + length（上层应校验失败）。
    /// 3. Corrupt    —— 正常读取但内容全是垃圾字节，用于损坏 LZ4 场景。
    /// 默认行为 = 正常 MemoryStream 语义。
    /// </summary>
    public sealed class FakeStreamingSource : IStreamingSource
    {
        public enum CorruptionMode { None, ShortRead, OutOfRange, Corrupt }

        private readonly byte[] _realData;
        private readonly long _declaredLength;
        private readonly CorruptionMode _mode;

        /// <summary>
        /// <param name="realData">实际可读到的字节（ShortRead 模式下比 declared 短）。</param>
        /// <param name="declaredLength">GetLength 对外声明的长度（OutOfRange 模式下比真实数据短）。</param>
        /// </summary>
        public FakeStreamingSource(byte[] realData, long declaredLength, CorruptionMode mode = CorruptionMode.None)
        {
            _realData = realData ?? Array.Empty<byte>();
            _declaredLength = declaredLength;
            _mode = mode;
        }

        public bool Exists(string path) => true;
        public long GetLength(string path) => _declaredLength;

        public Stream Open(string path)
        {
            switch (_mode)
            {
                case CorruptionMode.Corrupt:
                    // 返回与声明等长但内容全为 0xAB 的垃圾数据
                    var junk = new byte[_declaredLength];
                    for (int i = 0; i < junk.Length; i++) junk[i] = 0xAB;
                    return new MemoryStream(junk, writable: false);

                case CorruptionMode.ShortRead:
                    // 只暴露真实数据（比声明短），读到真实末尾即返回 0
                    return new MemoryStream(_realData, writable: false);

                case CorruptionMode.OutOfRange:
                case CorruptionMode.None:
                default:
                    return new MemoryStream(_realData, writable: false);
            }
        }
    }
}
