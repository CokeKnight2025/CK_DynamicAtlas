using System.Collections.Generic;
using UnityEngine;

namespace CK.DynamicAtlas.Runtime.Streaming
{
    /// <summary>
    /// 固定尺寸纹理容器池。
    /// 预分配指定尺寸的 Texture2D，支持租借和归还，避免运行时频繁创建/销毁纹理。
    /// </summary>
    public class FixedTexturePool
    {
        private readonly int[] _sizes;
        private readonly int[] _counts;

        private Dictionary<int, Queue<Texture2D>> _pool = new Dictionary<int, Queue<Texture2D>>();
        private TextureFormat _format;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="format">纹理格式，必须与资源文件格式一致 (如 DXT5 或 ASTC_4x4)</param>
        /// <param name="sizes">容器规格数组 (必须是 2 的幂次方)</param>
        /// <param name="counts">每个尺寸预分配数量，与 sizes 一一对应</param>
        public FixedTexturePool(TextureFormat format, int[] sizes, int[] counts)
        {
            _format = format;
            _sizes = sizes;
            _counts = counts;

            foreach (int size in _sizes)
            {
                _pool[size] = new Queue<Texture2D>();
            }

            Prewarm();
        }

        private void Prewarm()
        {
            for (int i = 0; i < _sizes.Length; i++)
            {
                int size = _sizes[i];
                int count = _counts[i];

                for (int j = 0; j < count; j++)
                {
                    var tex = new Texture2D(size, size, _format, false);
                    tex.name = $"Pool_{size}_{j}";
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;

                    // 预先 Apply 防止刚创建时不可读的警告
                    tex.Apply(false, false);

                    _pool[size].Enqueue(tex);
                }
            }
        }

        /// <summary>
        /// 获取一个能装下指定尺寸的容器
        /// </summary>
        /// <param name="requiredSize">需要的尺寸 (会自动向上匹配)</param>
        /// <param name="actualSize">返回容器的实际物理尺寸</param>
        public Texture2D GetContainer(int requiredSize, out int actualSize)
        {
            actualSize = 0;
            foreach (int s in _sizes)
            {
                if (s >= requiredSize)
                {
                    actualSize = s;
                    break;
                }
            }

            if (actualSize == 0)
            {
                Debug.LogError($"[FixedTexturePool] Requested size {requiredSize} is too large for the pool!");
                return null;
            }

            if (_pool.TryGetValue(actualSize, out var queue) && queue.Count > 0)
            {
                return queue.Dequeue();
            }

            // 兜底：池子耗尽时临时创建
            Debug.LogWarning($"[FixedTexturePool] Pool exhausted for size {actualSize}, creating temp texture.");
            return new Texture2D(actualSize, actualSize, _format, false);
        }

        /// <summary>
        /// 归还容器
        /// </summary>
        public void ReturnContainer(Texture2D tex)
        {
            if (tex == null) return;

            int size = tex.width;

            if (_pool.ContainsKey(size))
            {
                _pool[size].Enqueue(tex);
            }
            else
            {
                Object.Destroy(tex);
            }
        }

        /// <summary>
        /// 销毁池子 (场景切换或退出时调用)
        /// </summary>
        public void Dispose()
        {
            foreach (var queue in _pool.Values)
            {
                while (queue.Count > 0)
                {
                    Object.Destroy(queue.Dequeue());
                }
            }
            _pool.Clear();
        }
    }
}
