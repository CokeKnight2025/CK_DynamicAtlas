using System.IO;
using UnityEngine;
using CK.SAS;

namespace CK.DynamicAtlas.Runtime.Testing
{
    /// <summary>
    /// 默认流源实现：委托现有 <see cref="StreamingAssetStream"/>，行为与现状完全一致。
    /// <para>
    /// 注意：<see cref="GetLength"/>/<see cref="Exists"/> 用于调用方校验。
    /// 在编辑器/非 Android 平台按磁盘文件判定；Android 播放器上无法在不打开流的前提下判定，
    /// 故 <see cref="Exists"/> 恒返回 true、<see cref="GetLength"/> 通过临时打开流获取。
    /// 默认路径（生产）不调用这两个方法做分支判断，仅校验场景使用。
    /// </para>
    /// </summary>
    public sealed class DefaultStreamingSource : IStreamingSource
    {
        public static readonly DefaultStreamingSource Instance = new DefaultStreamingSource();

        private DefaultStreamingSource() { }

        public Stream Open(string path) => new StreamingAssetStream(path);

        public long GetLength(string path)
        {
            using var stream = new StreamingAssetStream(path);
            return stream.Length;
        }

        public bool Exists(string path)
        {
#if UNITY_EDITOR || !UNITY_ANDROID
            string fullPath = Path.Combine(
                Application.streamingAssetsPath, path + StreamingAssetStream.Extension);
            return File.Exists(fullPath);
#else
            // Android 播放器上资产在 APK 内，无法低成本判定；交由 Open 时的异常反馈。
            return true;
#endif
        }
    }
}
