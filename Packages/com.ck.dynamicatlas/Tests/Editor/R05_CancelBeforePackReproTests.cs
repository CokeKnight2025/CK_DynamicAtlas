using System.Collections;
using System.Reflection;
using CK.DynamicAtlas.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// T3 / R-05 缺陷复现：排队后装箱前取消，后续装箱结果无人释放。
    ///
    /// 病灶锚点（评估报告 §R-05）：
    ///   AtlasTypes.cs:120–125  AssemblyTask.OnPackCompleted：IsCancelled 时直接 return，
    ///                          底层 packer 的分配（allocId）无人调用 Free。
    ///   AtlasManager.cs:416–446 UnloadRegion：取消时只清理「当前已知」的分配；
    ///                          装箱尚未完成的任务没有分配信息，后续装箱回调到了就泄漏。
    ///
    /// 修复落地（F2）：
    ///   IPackRequest 增加 HasAcceptedPackResult(allocId)；
    ///   AtlasPacker 在 OnPackCompleted 之后回查——取消/失败任务未接管该分配时，
    ///   当场 _rectPacker.Free(allocId)，防止迟到装箱结果泄漏。
    ///
    /// 本用例走真实路径：RequestPack 入队 → 立刻标记取消 → 驱动 packer 协程
    /// 完成装箱与回调 → 断言底层 packer 占用归零（未泄漏）。
    /// </summary>
    [TestFixture]
    public class R05_CancelBeforePackReproTests
    {
        private static readonly FieldInfo PendingRequestsField =
            typeof(AtlasPacker).GetField("_pendingRequests",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo RectPackerField =
            typeof(AtlasPacker).GetField("_rectPacker",
                BindingFlags.NonPublic | BindingFlags.Instance);

        [UnityTest]
        public IEnumerator R05_CancelledTask_PackResultIsFreed_NotLeaked()
        {
            var go = new GameObject("R05_CancelBeforePack");
            try
            {
                var packer = go.AddComponent<AtlasPacker>();
                packer.Init(256, 1); // 小图集，padding=1 block

                // 反射构造 internal AssemblyTask（测试程序集不能编译期引用 internal 类型）
                var taskType = typeof(AtlasManager).Assembly.GetType(
                    "CK.DynamicAtlas.Runtime.AssemblyTask");
                Assert.IsNotNull(taskType, "无法定位 internal AssemblyTask");

                var taskObj = System.Activator.CreateInstance(taskType);
                taskType.GetProperty("AtlasName").SetValue(taskObj, "atlas");
                taskType.GetProperty("SpriteName").SetValue(taskObj, "sprite_x");
                taskType.GetProperty("AllocW").SetValue(taskObj, 8);
                taskType.GetProperty("AllocH").SetValue(taskObj, 8);

                // 1. 入队装箱请求（真实路径：AtlasPacker.RequestPack）
                packer.RequestPack((IPackRequest)taskObj);

                // 2. 装箱尚未处理，立刻标记取消（模拟「排队后、装箱前」取消）
                taskType.GetField("IsCancelled").SetValue(taskObj, true);

                // 3. 驱动 packer 协程处理该请求（装箱 → OnPackCompleted → 回查释放）
                //    Init 里 StartCoroutine 已启动 Co_ProcessPackBatch；等几帧让批处理完成。
                yield return null;
                yield return null;
                yield return null;

                // 4. 断言：底层 packer 占用应回到 0（取消任务的迟到装箱结果已被释放）
                var rectPacker = RectPackerField.GetValue(packer);
                float usage = (float)rectPacker.GetType()
                    .GetMethod("GetActualUsagePercentage").Invoke(rectPacker, null);
                Assert.AreEqual(0f, usage, 1e-6f,
                    "R-05 复现：排队后装箱前取消，装箱结果（allocId）无人释放，packer 占用未归零（泄漏）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}

