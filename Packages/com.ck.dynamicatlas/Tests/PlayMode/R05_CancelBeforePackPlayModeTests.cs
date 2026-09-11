using System.Collections;
using System.Reflection;
using CK.DynamicAtlas.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CK.DynamicAtlas.Tests.PlayMode
{
    /// <summary>
    /// CO-07 修正：R-05 用例迁入 PlayMode，走真实 Unity 生命周期（StartCoroutine）。
    /// 增加阳性对照（正常请求确实装箱、占用 >0），断言取消任务占用归零。
    /// 修复前：EditMode 中 StartCoroutine 不执行，pending=1 时断言即通过（假通过）。
    /// </summary>
    [TestFixture]
    public class R05_CancelBeforePackPlayModeTests
    {
        private static readonly FieldInfo PendingRequestsField =
            typeof(AtlasPacker).GetField("_pendingRequests",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo RectPackerField =
            typeof(AtlasPacker).GetField("_rectPacker",
                BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>阳性对照：正常（未取消）请求装箱成功，占用 >0，Free 后归零。</summary>
        [UnityTest]
        public IEnumerator R05_NormalTask_PackSucceeds_UsagePositive_ThenFree()
        {
            var go = new GameObject("R05_NormalPack");
            try
            {
                var packer = go.AddComponent<AtlasPacker>();
                packer.Init(256, 1);

                var taskType = typeof(AtlasManager).Assembly.GetType(
                    "CK.DynamicAtlas.Runtime.AssemblyTask");
                Assert.IsNotNull(taskType, "无法定位 internal AssemblyTask");

                var taskObj = System.Activator.CreateInstance(taskType);
                taskType.GetProperty("AtlasName").SetValue(taskObj, "atlas");
                taskType.GetProperty("SpriteName").SetValue(taskObj, "sprite_normal");
                taskType.GetProperty("AllocW").SetValue(taskObj, 8);
                taskType.GetProperty("AllocH").SetValue(taskObj, 8);

                // 入队装箱请求（不取消）
                packer.RequestPack((IPackRequest)taskObj);

                // 等待装箱协程处理完毕（PlayMode 中 StartCoroutine 真实运行）
                yield return null;
                yield return null;
                yield return null;

                // 断言 1：请求已被处理（_pendingRequests 已清空）
                var pending = PendingRequestsField.GetValue(packer) as System.Collections.IList;
                Assert.AreEqual(0, pending.Count, "阳性对照：装箱协程应已处理请求");

                // 断言 2：底层 packer 占用 >0（确实装箱成功）
                var rectPacker = RectPackerField.GetValue(packer);
                float usage = (float)rectPacker.GetType()
                    .GetMethod("GetActualUsagePercentage").Invoke(rectPacker, null);
                Assert.Greater(usage, 0f, "阳性对照：正常任务装箱后占用应 >0");

                // 断言 3：Free 后归零
                uint allocId = (uint)taskType.GetField("AllocId").GetValue(taskObj);
                packer.Free(allocId, 8, 8);
                usage = (float)rectPacker.GetType()
                    .GetMethod("GetActualUsagePercentage").Invoke(rectPacker, null);
                Assert.AreEqual(0f, usage, 1e-6f, "阳性对照：Free 后占用应归零");
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        /// <summary>取消任务：装箱回调后回查释放，占用归零（不泄漏）。</summary>
        [UnityTest]
        public IEnumerator R05_CancelledTask_PackResultIsFreed_NotLeaked()
        {
            var go = new GameObject("R05_CancelBeforePack");
            try
            {
                var packer = go.AddComponent<AtlasPacker>();
                packer.Init(256, 1);

                var taskType = typeof(AtlasManager).Assembly.GetType(
                    "CK.DynamicAtlas.Runtime.AssemblyTask");
                Assert.IsNotNull(taskType, "无法定位 internal AssemblyTask");

                var taskObj = System.Activator.CreateInstance(taskType);
                taskType.GetProperty("AtlasName").SetValue(taskObj, "atlas");
                taskType.GetProperty("SpriteName").SetValue(taskObj, "sprite_x");
                taskType.GetProperty("AllocW").SetValue(taskObj, 8);
                taskType.GetProperty("AllocH").SetValue(taskObj, 8);

                // 1. 入队装箱请求
                packer.RequestPack((IPackRequest)taskObj);

                // 2. 装箱尚未处理，立刻标记取消
                taskType.GetField("IsCancelled").SetValue(taskObj, true);

                // 3. 等待装箱协程处理完毕
                yield return null;
                yield return null;
                yield return null;

                // 4. 断言：请求已被处理（_pendingRequests 已清空）
                var pending = PendingRequestsField.GetValue(packer) as System.Collections.IList;
                Assert.AreEqual(0, pending.Count,
                    "R-05：装箱协程应已处理取消任务（PlayMode 中 StartCoroutine 真实运行）");

                // 5. 断言：底层 packer 占用应回到 0（取消任务的迟到装箱结果已被释放）
                var rectPacker = RectPackerField.GetValue(packer);
                float usage = (float)rectPacker.GetType()
                    .GetMethod("GetActualUsagePercentage").Invoke(rectPacker, null);
                Assert.AreEqual(0f, usage, 1e-6f,
                    "R-05 复现：排队后装箱前取消，装箱结果（allocId）无人释放，packer 占用未归零（泄漏）");
            }
            finally
            {
                Object.Destroy(go);
            }
        }
    }
}
