using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using CK.RuntimePacker;
using CK.DynamicAtlas.Runtime;

namespace CK.DynamicAtlas.Tests
{
    /// <summary>
    /// Packer 双后端参数化测试套件。
    /// 同一组测试用例同时运行在 Guillotiere 和 RectGrid 两种后端上，确保可插拔语义一致。
    /// 校验逻辑复用自 PackerBenchmark 的重叠/越界检测思路。
    /// </summary>
    [TestFixture(PackerBackend.Guillotiere)]
    [TestFixture(PackerBackend.RectGrid)]
    public class PackerTests
    {
        private const int AtlasSize = 1024;
        private const int RandomSeed = 12345;

        private readonly PackerBackend _backend;
        private IBinPacker _packer;

        public PackerTests(PackerBackend backend)
        {
            _backend = backend;
        }

        [SetUp]
        public void SetUp()
        {
            _packer = CreatePacker(_backend, AtlasSize);
        }

        [TearDown]
        public void TearDown()
        {
            _packer?.Dispose();
            _packer = null;
        }

        private static IBinPacker CreatePacker(PackerBackend backend, int size)
        {
            if (backend == PackerBackend.Guillotiere)
            {
                return new GuillotierePacker(size, size, Allocator.TempJob);
            }
            else
            {
                // RectGrid: gridSize 必须与图集块数一致（atlasSize/4 的坐标系）
                return new RectPacker(size, Allocator.TempJob);
            }
        }

        // =====================================================================
        // 基础分配/释放
        // =====================================================================

        [Test]
        public void Allocate_SingleRect_ReturnsValidPosition()
        {
            bool success = _packer.Allocate(64, 64, out int x, out int y, out uint id);
            Assert.IsTrue(success, "首次分配 64x64 应成功");
            Assert.GreaterOrEqual(x, 0);
            Assert.GreaterOrEqual(y, 0);
            Assert.AreNotEqual(0u, id, "分配 ID 不应为 0");
        }

        [Test]
        public void Allocate_ZeroSize_ReturnsFalse()
        {
            Assert.IsFalse(_packer.Allocate(0, 64, out _, out _, out _));
            Assert.IsFalse(_packer.Allocate(64, 0, out _, out _, out _));
            Assert.IsFalse(_packer.Allocate(0, 0, out _, out _, out _));
        }

        [Test]
        public void Allocate_NegativeSize_ReturnsFalse()
        {
            Assert.IsFalse(_packer.Allocate(-1, 64, out _, out _, out _));
            Assert.IsFalse(_packer.Allocate(64, -1, out _, out _, out _));
        }

        [Test]
        public void Allocate_OversizedRect_ReturnsFalse()
        {
            Assert.IsFalse(_packer.Allocate(AtlasSize + 1, 64, out _, out _, out _));
            Assert.IsFalse(_packer.Allocate(64, AtlasSize + 1, out _, out _, out _));
        }

        [Test]
        public void Allocate_ExactAtlasSize_Succeeds()
        {
            Assert.IsTrue(_packer.Allocate(AtlasSize, AtlasSize, out int x, out int y, out _));
            Assert.AreEqual(0, x);
            Assert.AreEqual(0, y);
        }

        // =====================================================================
        // 重叠与越界校验（复用 Benchmark 校验思路）
        // =====================================================================

        [Test]
        public void AllocateBatch_NoOverlap()
        {
            var rng = new Unity.Mathematics.Random(RandomSeed);
            const int count = 200;

            var sizes = new NativeArray<int2>(count, Allocator.TempJob);
            var positions = new NativeArray<int2>(count, Allocator.TempJob);
            var ids = new NativeArray<uint>(count, Allocator.TempJob);

            for (int i = 0; i < count; i++)
                sizes[i] = new int2(rng.NextInt(16, 128), rng.NextInt(16, 128));

            _packer.AllocateBatch(sizes, positions, ids);

            var allocated = new List<(int x, int y, int w, int h)>();
            for (int i = 0; i < count; i++)
            {
                if (positions[i].x >= 0)
                {
                    var rect = (x: positions[i].x, y: positions[i].y, w: sizes[i].x, h: sizes[i].y);
                    foreach (var existing in allocated)
                    {
                        bool overlap = rect.x < existing.x + existing.w && existing.x < rect.x + rect.w
                                    && rect.y < existing.y + existing.h && existing.y < rect.y + rect.h;
                        Assert.IsFalse(overlap, $"检测到重叠: {rect} vs {existing}");
                    }
                    allocated.Add(rect);
                }
            }

            sizes.Dispose(); positions.Dispose(); ids.Dispose();
        }

        [Test]
        public void AllocateBatch_WithinBounds()
        {
            var rng = new Unity.Mathematics.Random(RandomSeed);
            const int count = 100;

            var sizes = new NativeArray<int2>(count, Allocator.TempJob);
            var positions = new NativeArray<int2>(count, Allocator.TempJob);
            var ids = new NativeArray<uint>(count, Allocator.TempJob);

            for (int i = 0; i < count; i++)
                sizes[i] = new int2(rng.NextInt(8, 256), rng.NextInt(8, 256));

            _packer.AllocateBatch(sizes, positions, ids);

            for (int i = 0; i < count; i++)
            {
                if (positions[i].x >= 0)
                {
                    Assert.LessOrEqual(positions[i].x + sizes[i].x, AtlasSize, $"越界 X: {positions[i]} + {sizes[i]}");
                    Assert.LessOrEqual(positions[i].y + sizes[i].y, AtlasSize, $"越界 Y: {positions[i]} + {sizes[i]}");
                }
            }

            sizes.Dispose(); positions.Dispose(); ids.Dispose();
        }

        // =====================================================================
        // 释放与复用
        // =====================================================================

        [Test]
        public void Free_ThenReallocate_Succeeds()
        {
            Assert.IsTrue(_packer.Allocate(256, 256, out _, out _, out uint id));
            _packer.Free(id);
            Assert.IsTrue(_packer.Allocate(256, 256, out _, out _, out _), "释放后应能重新分配相同尺寸");
        }

        [Test]
        public void Free_InvalidId_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _packer.Free(0));
            Assert.DoesNotThrow(() => _packer.Free(uint.MaxValue));
        }

        [Test]
        public void FreeAll_ThenAllocate_FullAtlas()
        {
            // 先填满一部分
            var rng = new Unity.Mathematics.Random(RandomSeed);
            for (int i = 0; i < 50; i++)
                _packer.Allocate(rng.NextInt(32, 128), rng.NextInt(32, 128), out _, out _, out _);

            _packer.FreeAll();

            // FreeAll 后应能分配整个图集
            Assert.IsTrue(_packer.Allocate(AtlasSize, AtlasSize, out _, out _, out _), "FreeAll 后应能分配整个图集");
        }

        // =====================================================================
        // 饱和行为
        // =====================================================================

        [Test]
        public void SaturationFill_FailsGracefully()
        {
            int successCount = 0;
            int failCount = 0;

            // 持续分配直到连续失败
            for (int i = 0; i < 10000; i++)
            {
                if (_packer.Allocate(64, 64, out _, out _, out _))
                    successCount++;
                else
                {
                    failCount++;
                    if (failCount >= 10) break;
                }
            }

            Assert.Greater(successCount, 0, "饱和测试前应至少成功分配一些");
            Assert.GreaterOrEqual(failCount, 10, "图集满后应连续失败而非挂起");
        }

        // =====================================================================
        // 世代校验（Guillotiere 特有，RectGrid 也有类似机制）
        // =====================================================================

        [Test]
        public void GenerationCheck_StaleId_DoesNotCorrupt()
        {
            Assert.IsTrue(_packer.Allocate(64, 64, out _, out _, out uint oldId));
            _packer.Free(oldId);

            // 重新分配可能复用同一节点，但世代应不同
            Assert.IsTrue(_packer.Allocate(64, 64, out _, out _, out uint newId));

            // 用旧 ID 释放不应影响新分配（世代不匹配）
            Assert.DoesNotThrow(() => _packer.Free(oldId));

            // 新分配仍然有效
            Assert.IsTrue(_packer.Allocate(32, 32, out _, out _, out _));
        }

        // =====================================================================
        // 占用率查询
        // =====================================================================

        [Test]
        public void GetActualUsagePercentage_AfterAllocate_IsPositive()
        {
            Assert.AreEqual(0f, _packer.GetActualUsagePercentage(), "初始占用应为 0");
            _packer.Allocate(AtlasSize / 2, AtlasSize / 2, out _, out _, out _);
            float usage = _packer.GetActualUsagePercentage();
            Assert.Greater(usage, 0f, "分配后占用应大于 0");
            Assert.LessOrEqual(usage, 1f, "占用不应超过 100%");
        }

        [Test]
        public void GetEstimatedUsage_IsConsistent()
        {
            float initial = _packer.GetEstimatedUsage();
            Assert.GreaterOrEqual(initial, 0f);
            Assert.LessOrEqual(initial, 1f);

            _packer.Allocate(AtlasSize / 2, AtlasSize / 2, out _, out _, out _);
            float afterAlloc = _packer.GetEstimatedUsage();
            Assert.GreaterOrEqual(afterAlloc, 0f);
            Assert.LessOrEqual(afterAlloc, 1f);
        }
    }
}
