using CK.RuntimePacker;
using NUnit.Framework;
using Unity.Collections;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// T3 / R-07 缺陷复现：GuillotierePacker.Free 对无效 / 过期句柄缺少校验（对照 RectPacker.Free）。
    ///
    /// 病灶锚点（评估报告 §R-07）：
    ///   GuillotierePacker.cs:450–455  Deallocate 取掩码索引后直接解引用 nodesPtr[idx.Index]；
    ///   GuillotierePacker.cs:721–732  GetIndex 只做 id & IDX_MASK，不校验 idx 范围与世代；
    ///   RectPacker.cs:244–250          Free 有完整校验：index 范围 + nextFree!=-1 + generation 匹配。
    ///
    /// 期望的失败模式（摘掉 Ignore 后当前代码必失败）：
    ///   Case A：Free 一个从未分配过的句柄（index 在范围内但 Kind 是 Unused/Free）→
    ///           当前代码静默处理甚至改状态；RectPacker 对应操作会直接 return（无副作用）。
    ///   Case B：Free 一个已释放过的旧句柄（世代过期）→
    ///           当前代码无世代校验，会二次释放 / 破坏 freelist；RectPacker 校验 generation。
    ///
    /// 修复落地（Free 入口补 index 范围 + 世代 + Kind==Alloc 校验）后本用例转绿。
    /// </summary>
    [TestFixture]
    public class R07_InvalidHandleFreeReproTests
    {
        private const int W = 256;
        private const int H = 256;

        [Test]
        [Ignore("known-issue R-07")]
        public void R07_Free_StaleGenerationHandle_IsRejected()
        {
            // Case B：分配 → 释放（世代+1）→ 再用旧句柄 Free 一次
            // RectPacker：第二次 Free 因 generation 不匹配直接 return，无副作用。
            // GuillotierePacker：Deallocate 看到 Kind==Free 直接 return（这层有保护），
            //   但如果该节点被 MarkNodeUnused 后又被 NewNode 复用（世代再次+1），
            //   旧句柄仍指向同一 index → 当前代码不校验世代 → 会错误释放新分配。
            using (var packer = new GuillotierePacker(W, H, Allocator.Temp))
            {
                // 分配 A
                Assert.IsTrue(packer.Allocate(16, 16, out _, out _, out uint idA));
                // 释放 A（节点回收，世代+1）
                packer.Free(idA);
                // 分配 B（大概率复用同一节点 index，世代再+1）
                Assert.IsTrue(packer.Allocate(16, 16, out _, out _, out uint idB));

                float usageBeforeStaleFree = packer.GetActualUsagePercentage();
                Assert.Greater(usageBeforeStaleFree, 0f, "B 分配后占用应大于 0");

                // 用过期的 idA 再 Free 一次 —— 应被拒绝（世代不匹配），B 的分配不受影响
                packer.Free(idA);

                float usageAfterStaleFree = packer.GetActualUsagePercentage();
                Assert.AreEqual(usageBeforeStaleFree, usageAfterStaleFree, 1e-6f,
                    "R-07 复现：过期世代句柄 Free 未被拒绝，B 的有效分配被错误释放");
            }
        }

        [Test]
        [Ignore("known-issue R-07")]
        public void R07_Free_OutOfRangeIndex_DoesNotCorruptState()
        {
            // Case A：构造一个 index 远超 nodes 当前 Length 的句柄
            // RectPacker：index >= AllocMetaData.Length → 直接 return。
            // GuillotierePacker：Deallocate 直接 nodesPtr[idx.Index] 解引用 → 越界读 /
            //   可能把垃圾数据当 Node 处理，破坏内部状态。
            using (var packer = new GuillotierePacker(W, H, Allocator.Temp))
            {
                Assert.IsTrue(packer.Allocate(16, 16, out _, out _, out uint idValid));
                float usageBefore = packer.GetActualUsagePercentage();

                // 构造一个 index = 99999 的伪句柄（当前 nodes 只有几个节点）
                uint bogusId = 99999u;
                // 不应抛异常、不应改变状态 —— 修复前会越界解引用（行为未定义）
                Assert.DoesNotThrow(() => packer.Free(bogusId),
                    "R-07 复现：越界 index 的 Free 应被安全拒绝，而非越界解引用");

                float usageAfter = packer.GetActualUsagePercentage();
                Assert.AreEqual(usageBefore, usageAfter, 1e-6f,
                    "R-07 复现：越界 index 的 Free 破坏了 packer 内部状态");
            }
        }

        [Test]
        [Ignore("known-issue R-07")]
        public void R07_Free_ContrastWith_RectPacker_WhichRejectsStaleHandle()
        {
            // 对照组：RectPacker 对同样的过期句柄操作是安全的（应通过）。
            // 此用例不因 R-07 失败，仅作为「RectPacker 有校验」的对照证据。
            using (var packer = new RectPacker(256, Allocator.Temp))
            {
                Assert.IsTrue(packer.Allocate(16, 16, out _, out _, out uint idA));
                packer.Free(idA);
                Assert.IsTrue(packer.Allocate(16, 16, out _, out _, out uint idB));

                float usageBefore = packer.GetActualUsagePercentage();
                packer.Free(idA); // 过期句柄 → RectPacker 校验 generation → 安全 return
                float usageAfter = packer.GetActualUsagePercentage();

                Assert.AreEqual(usageBefore, usageAfter, 1e-6f,
                    "对照组：RectPacker.Free 应拒绝过期世代句柄（此断言应通过，证明校验存在）");
            }
        }
    }
}
