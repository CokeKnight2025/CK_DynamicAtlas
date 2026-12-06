using System.Collections.Generic;
using CK.RuntimePacker;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace CK.DynamicAtlas.Tests.Runtime
{
    /// <summary>
    /// T1 装箱器契约用例（GuillotierePacker）。
    /// 契约：分配区域互不重叠、不越界；占用面积与分配一致；释放后面积恢复。
    /// </summary>
    [TestFixture]
    public class GuillotierePackerContractTests
    {
        private const int Width = 1024;
        private const int Height = 1024;

        [Test]
        public void Allocate_AllocationsDoNotOverlap()
        {
            using var packer = new GuillotierePacker(Width, Height, Allocator.Temp);
            var sizes = AtlasTestFixtures.GenerateSizes(64, 8, 96);
            var rects = new List<(int x, int y, int w, int h)>();

            foreach (var s in sizes)
            {
                bool ok = packer.Allocate(s.x, s.y, out int x, out int y, out _);
                if (!ok) continue;
                var r = (x, y, w: s.x, h: s.y);
                foreach (var e in rects)
                {
                    bool overlap = !(r.x + r.w <= e.x || e.x + e.w <= r.x ||
                                     r.y + r.h <= e.y || e.y + e.h <= r.y);
                    Assert.IsFalse(overlap,
                        $"Rect {r} overlaps with existing {e}");
                }
                rects.Add(r);
            }

            Assert.Greater(rects.Count, 0, "至少应有部分区域分配成功");
        }

        [Test]
        public void Allocate_AllocationsStayInBounds()
        {
            using var packer = new GuillotierePacker(Width, Height, Allocator.Temp);
            var sizes = AtlasTestFixtures.GenerateSizes(64, 8, 96);

            foreach (var s in sizes)
            {
                bool ok = packer.Allocate(s.x, s.y, out int x, out int y, out _);
                if (!ok) continue;
                Assert.GreaterOrEqual(x, 0, "x 不能为负");
                Assert.GreaterOrEqual(y, 0, "y 不能为负");
                Assert.LessOrEqual(x + s.x, Width, "分配区域右边缘越界");
                Assert.LessOrEqual(y + s.y, Height, "分配区域下边缘越界");
            }
        }

        [Test]
        public void Allocate_UsedAreaMatchesSumOfAllocated()
        {
            using var packer = new GuillotierePacker(Width, Height, Allocator.Temp);
            var sizes = AtlasTestFixtures.GenerateSizes(32, 16, 64);
            long expectedArea = 0;
            int allocated = 0;

            foreach (var s in sizes)
            {
                if (packer.Allocate(s.x, s.y, out _, out _, out _))
                {
                    expectedArea += (long)s.x * s.y;
                    allocated++;
                }
            }

            Assert.Greater(allocated, 0, "至少应有部分分配成功");
            float usage = packer.GetActualUsagePercentage();
            float expectedUsage = (float)((double)expectedArea / ((long)Width * Height));
            Assert.AreEqual(expectedUsage, usage, 1e-6f,
                "GetActualUsagePercentage 应与已分配面积总和一致");
        }

        [Test]
        public void Free_RestoresUsageToZero()
        {
            using var packer = new GuillotierePacker(Width, Height, Allocator.Temp);
            var sizes = AtlasTestFixtures.GenerateSizes(16, 16, 64);
            var ids = new List<uint>();

            foreach (var s in sizes)
            {
                if (packer.Allocate(s.x, s.y, out _, out _, out uint id))
                    ids.Add(id);
            }

            Assert.Greater(ids.Count, 0);
            Assert.Greater(packer.GetActualUsagePercentage(), 0f);

            foreach (var id in ids)
                packer.Free(id);

            Assert.AreEqual(0f, packer.GetActualUsagePercentage(), 1e-6f,
                "全部释放后占用应归零");
        }

        [Test]
        public void Free_FullPageCanBeReusedAcrossGenerationWraps()
        {
            using var packer = new GuillotierePacker(Width, Height, Allocator.Temp);
            for (int round = 1; round <= 512; round++)
            {
                Assert.IsTrue(packer.Allocate(Width, Height, out _, out _, out uint id),
                    $"Full-page allocation failed on round {round}");
                packer.Free(id);
                Assert.AreEqual(0f, packer.GetActualUsagePercentage(),
                    $"Full-page allocation was not released on round {round}");
            }

            Assert.IsTrue(packer.Allocate(Width, Height, out _, out _, out uint finalId));
            packer.Free(finalId);
        }

        [Test]
        public void Allocate_OversizedRequestIsRejected()
        {
            using var packer = new GuillotierePacker(Width, Height, Allocator.Temp);
            bool ok = packer.Allocate(Width + 1, 16, out int x, out int y, out _);
            Assert.IsFalse(ok, "超出图集的分配必须被拒绝");
            Assert.AreEqual(-1, x);
            Assert.AreEqual(-1, y);
        }
    }
}
