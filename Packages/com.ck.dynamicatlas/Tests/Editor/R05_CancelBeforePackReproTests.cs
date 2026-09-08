using System.Reflection;
using CK.DynamicAtlas.Runtime;
using NUnit.Framework;
using UnityEngine;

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
    /// 复现路径：
    ///   1. 构造一个 AssemblyTask，RequestPack 进 AtlasPacker 队列（尚未处理）；
    ///   2. 在 packer 的协程处理该请求之前，把 task.IsCancelled = true；
    ///   3. 协程处理到该请求 → AllocateBatch 成功分配了一个区域 →
    ///      OnPackCompleted 因 IsCancelled 直接 return，allocId 丢失；
    ///   4. 断言：packer 的占用面积应回到 0（泄漏的区域应被回收）。
    ///
    /// 期望的失败模式（摘掉 Ignore 后当前代码必失败）：
    ///   取消后装箱仍发生、分配未释放 → GetActualUsagePercentage() > 0 → 断言失败。
    ///
    /// 修复落地（OnPackCompleted 在 IsCancelled 时也调 Free，或 Manager 统一兜底释放）后转绿。
    /// </summary>
    [TestFixture]
    public class R05_CancelBeforePackReproTests
    {
        [Test]
        [Ignore("known-issue R-05")]
        public void R05_CancelledTask_PackResultIsFreed_NotLeaked()
        {
            var go = new GameObject("R05_CancelBeforePack");
            try
            {
                var packer = go.AddComponent<AtlasPacker>();
                packer.Init(256, 1); // 小图集，padding=1 block

                // 把任务塞进 packer 队列（纯反射构造 internal AssemblyTask）
                // 注意：AssemblyTask 是 internal，测试程序集不能编译期引用，全部走反射。

                // —— 反射访问 internal AssemblyTask ——
                var taskType = typeof(AtlasManager).Assembly.GetType(
                    "CK.DynamicAtlas.Runtime.AssemblyTask");
                Assert.IsNotNull(taskType, "无法定位 internal AssemblyTask");

                var taskObj = System.Activator.CreateInstance(taskType);
                taskType.GetProperty("AtlasName").SetValue(taskObj, "atlas");
                taskType.GetProperty("SpriteName").SetValue(taskObj, "sprite_x");
                taskType.GetProperty("AllocW").SetValue(taskObj, 8);
                taskType.GetProperty("AllocH").SetValue(taskObj, 8);
                taskType.GetField("IsCancelled").SetValue(taskObj, true);

                // 让底层 packer 真的分配一个区域（模拟装箱成功）
                var rectPackerField = typeof(AtlasPacker).GetField("_rectPacker",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                var rectPacker = rectPackerField.GetValue(packer);

                var allocateMethod = rectPacker.GetType().GetMethod("Allocate");
                object[] args = { 8, 8, 0, 0, 0u };
                bool allocated = (bool)allocateMethod.Invoke(rectPacker, args);
                Assert.IsTrue(allocated, "底层 packer 分配失败，测试前提不成立");
                uint allocId = (uint)args[4];

                // 此刻 packer 应有占用
                float usageBefore = (float)rectPacker.GetType()
                    .GetMethod("GetActualUsagePercentage").Invoke(rectPacker, null);
                Assert.Greater(usageBefore, 0f, "分配后占用应大于 0");

                // 模拟 packer 协程回调：取消的任务收到装箱结果
                var onPackCompleted = taskType.GetMethod("OnPackCompleted");
                onPackCompleted.Invoke(taskObj, new object[] { true, 0, 0, allocId });

                // 期望：即使任务已取消，allocId 对应的区域也应被释放（usage 回到 0）
                // 实际（修复前）：OnPackCompleted 因 IsCancelled 直接 return，allocId 丢失 → 泄漏
                float usageAfter = (float)rectPacker.GetType()
                    .GetMethod("GetActualUsagePercentage").Invoke(rectPacker, null);
                Assert.AreEqual(0f, usageAfter, 1e-6f,
                    "R-05 复现：取消后装箱结果（allocId）无人释放，packer 占用未归零（泄漏）");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
