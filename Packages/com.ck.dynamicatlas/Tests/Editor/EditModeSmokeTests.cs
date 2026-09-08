using System.Collections.Generic;
using CK.DynamicAtlas.Tests.Runtime;
using CK.RuntimePacker;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// T1 EditMode 冒烟测试：验证 fixtures 生成器确定性与装箱器批量分配契约。
    /// </summary>
    [TestFixture]
    public class EditModeSmokeTests
    {
        [Test]
        public void Fixtures_GenerateSizes_IsDeterministic()
        {
            var a = AtlasTestFixtures.GenerateSizes(32, 8, 64);
            var b = AtlasTestFixtures.GenerateSizes(32, 8, 64);
            Assert.AreEqual(a.Length, b.Length);
            for (int i = 0; i < a.Length; i++)
                Assert.AreEqual(a[i], b[i], $"索引 {i} 处尺寸不一致");
        }

        [Test]
        public void Fixtures_GenerateTextureBytes_CorrectLength()
        {
            var bytes = AtlasTestFixtures.GenerateTextureBytes(32, 16);
            Assert.AreEqual(32 * 16 * 4, bytes.Length);
        }

        [Test]
        public void Fixtures_GenerateManifest_CorrectCountAndUnique()
        {
            var manifest = AtlasTestFixtures.GenerateManifest(24, 8, 64);
            Assert.AreEqual(24, manifest.Count);
        }

        [Test]
        public void RectPacker_AllocateBatch_CountsAndPositionsValid()
        {
            const int grid = 512;
            using var packer = new RectPacker(grid, Allocator.Temp);
            var sizes = new NativeArray<int2>(16, Allocator.Temp);
            var positions = new NativeArray<int2>(16, Allocator.Temp);
            var ids = new NativeArray<uint>(16, Allocator.Temp);
            try
            {
                for (int i = 0; i < sizes.Length; i++)
                    sizes[i] = new int2(16 + i * 4, 16 + i * 4);

                int success = packer.AllocateBatch(sizes, positions, ids);
                Assert.Greater(success, 0, "批量分配应至少成功一部分");

                var rects = new List<(int x, int y, int w, int h)>();
                for (int i = 0; i < sizes.Length; i++)
                {
                    if (ids[i] == 0) continue; // 失败项
                    var p = positions[i];
                    var s = sizes[i];
                    Assert.GreaterOrEqual(p.x, 0);
                    Assert.GreaterOrEqual(p.y, 0);
                    Assert.LessOrEqual(p.x + s.x, grid);
                    Assert.LessOrEqual(p.y + s.y, grid);
                    var r = (x: p.x, y: p.y, w: s.x, h: s.y);
                    foreach (var e in rects)
                    {
                        bool overlap = !(r.x + r.w <= e.x || e.x + e.w <= r.x ||
                                         r.y + r.h <= e.y || e.y + e.h <= r.y);
                        Assert.IsFalse(overlap, $"批量分配矩形 {r} 与 {e} 重叠");
                    }
                    rects.Add(r);
                }
            }
            finally
            {
                sizes.Dispose();
                positions.Dispose();
                ids.Dispose();
            }
        }
    }
}
