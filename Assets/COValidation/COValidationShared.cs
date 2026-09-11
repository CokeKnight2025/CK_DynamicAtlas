using CK.DynamicAtlas.Runtime.Testing;

namespace CK.DynamicAtlas.COValidation
{
    /// <summary>
    /// 人工验证节点共享测试替身。
    /// <para>
    /// 阻塞/延迟 IO 闸门已 common 化到包内通用 harness：
    /// <see cref="DelayedStreamingSource"/>（Runtime/DynamicAtlas/Scripts/Testing/）。
    /// 本别名仅为保持 CO 验证脚本可读性，等价于 DelayedStreamingSource：
    /// blockReads=true → DelayMode.PerByte（按字节阻塞制造总阻塞时长，复现迟到结果竞态）；
    /// blockReads=false → DelayMode.None（普通 MemoryStream 语义，CO-04 复用）。
    /// </para>
    /// </summary>
    public sealed class BlockingStreamingSource : DelayedStreamingSource
    {
        public BlockingStreamingSource(byte[] data, bool blockReads = true, int msPerByte = 50)
            : base(data, blockReads ? DelayMode.PerByte : DelayMode.None, msPerByte: msPerByte)
        {
        }
    }
}
