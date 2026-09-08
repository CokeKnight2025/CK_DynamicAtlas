namespace CK.DynamicAtlas.Runtime.Testing
{
    /// <summary>
    /// 字节流源抽象：按路径打开一个可 Seek/Read 的只读流。
    /// 测试可注入短读 / 损坏 / 越界 / 延迟等受控实现。
    /// </summary>
    public interface IStreamingSource
    {
        /// <summary>打开 path 对应的只读流。返回流的 Length 应等于 <see cref="GetLength"/>。</summary>
        System.IO.Stream Open(string path);

        /// <summary>path 对应数据的总长度（字节）。</summary>
        long GetLength(string path);

        /// <summary>path 是否存在可读数据。</summary>
        bool Exists(string path);
    }
}
