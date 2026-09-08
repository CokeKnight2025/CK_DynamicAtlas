using System.Collections.Generic;
using Unity.Mathematics;

namespace CK.DynamicAtlas.Tests.Runtime
{
    /// <summary>
    /// T1 确定性测试 fixtures：全部数据由代码程序化生成（固定种子），
    /// 不读取 Samples/Kenney 或任何外部资源，保证任何机器上结果一致。
    /// </summary>
    public static class AtlasTestFixtures
    {
        /// <summary>固定种子，保证测试可重复。</summary>
        public const int Seed = 0xC0FFEE;

        /// <summary>
        /// 生成 count 个确定性的非均匀尺寸（介于 minSize 与 maxSize 之间）。
        /// </summary>
        public static int2[] GenerateSizes(int count, int minSize, int maxSize)
        {
            var rng = new System.Random(Seed);
            var sizes = new int2[count];
            for (int i = 0; i < count; i++)
            {
                int w = rng.Next(minSize, maxSize + 1);
                int h = rng.Next(minSize, maxSize + 1);
                sizes[i] = new int2(w, h);
            }
            return sizes;
        }

        /// <summary>
        /// 生成一块确定性的 RGBA32 纹理字节数据（渐变棋盘格）。
        /// </summary>
        public static byte[] GenerateTextureBytes(int width, int height)
        {
            var bytes = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = (y * width + x) * 4;
                    bool check = ((x / 8) + (y / 8)) % 2 == 0;
                    bytes[i + 0] = (byte)(check ? 200 : 60);
                    bytes[i + 1] = (byte)(x % 256);
                    bytes[i + 2] = (byte)(y % 256);
                    bytes[i + 3] = 255;
                }
            }
            return bytes;
        }

        /// <summary>
        /// 生成一份确定性的 atlas 清单条目（名称 + 尺寸列表）。
        /// </summary>
        public static Dictionary<string, int2> GenerateManifest(int entryCount, int minSize, int maxSize)
        {
            var rng = new System.Random(Seed ^ entryCount);
            var manifest = new Dictionary<string, int2>(entryCount);
            for (int i = 0; i < entryCount; i++)
            {
                int w = rng.Next(minSize, maxSize + 1);
                int h = rng.Next(minSize, maxSize + 1);
                manifest[$"entry_{i:D3}"] = new int2(w, h);
            }
            return manifest;
        }
    }
}
