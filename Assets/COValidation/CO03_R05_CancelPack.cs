using System.Collections;
using System.Reflection;
using CK.DynamicAtlas.Runtime;
using UnityEngine;

namespace CK.DynamicAtlas.COValidation
{
    /// <summary>
    /// 人工验证节点 4-3：R-05 取消装箱泄漏 → CO-07 修复验证。
    /// 操作要点：AtlasPacker.RequestPack 后立即标记取消，等协程处理完，
    /// 确认 GetActualUsagePercentage() 归零；并以正常任务作阳性对照。
    /// 预期（修复后）：
    ///   - 取消任务：装箱协程处理完毕后占用 = 0（迟到装箱结果被当场 Free）；
    ///   - 阳性对照：正常任务占用 > 0，Free 后归零。
    /// 预期（修复前）：取消任务占用 > 0 且永不回落（allocId 泄漏）。
    /// </summary>
    public sealed class CO03_R05_CancelPack : MonoBehaviour
    {
        [Tooltip("Play 后自动执行验证流程")]
        public bool autoRun = true;

        private static readonly FieldInfo PendingRequestsField =
            typeof(AtlasPacker).GetField("_pendingRequests",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private IEnumerator Start()
        {
            if (!autoRun) yield break;

            var taskType = typeof(AtlasManager).Assembly.GetType(
                "CK.DynamicAtlas.Runtime.AssemblyTask");
            if (taskType == null)
            {
                Debug.LogError("[CO-07] 无法定位 internal AssemblyTask，验证中止");
                yield break;
            }

            // ---- 用例 1：取消任务 ----
            var goCancel = new GameObject("CO03_CancelPacker");
            var packerCancel = goCancel.AddComponent<AtlasPacker>();
            packerCancel.Init(256, 1);

            var cancelled = System.Activator.CreateInstance(taskType);
            taskType.GetProperty("AtlasName").SetValue(cancelled, "atlas");
            taskType.GetProperty("SpriteName").SetValue(cancelled, "sprite_cancel");
            taskType.GetProperty("AllocW").SetValue(cancelled, 8);
            taskType.GetProperty("AllocH").SetValue(cancelled, 8);

            packerCancel.RequestPack((IPackRequest)cancelled);
            taskType.GetField("IsCancelled").SetValue(cancelled, true); // 装箱前取消

            Debug.Log("[CO-07] 已入队装箱请求并立即取消，等待协程处理…");
            yield return null;
            yield return null;
            yield return null;

            var pending = PendingRequestsField.GetValue(packerCancel) as System.Collections.IList;
            float usageCancel = packerCancel.GetActualUsagePercentage();
            Debug.Log($"[CO-07] 取消任务：pending={pending?.Count}（期望 0），占用={usageCancel:F6}（期望 0）" +
                      (Mathf.Approximately(usageCancel, 0f) ? " ✔ PASS" : " ✘ FAIL 泄漏"));
            Destroy(goCancel);

            // ---- 用例 2：阳性对照（正常任务）----
            var goNormal = new GameObject("CO03_NormalPacker");
            var packerNormal = goNormal.AddComponent<AtlasPacker>();
            packerNormal.Init(256, 1);

            var normal = System.Activator.CreateInstance(taskType);
            taskType.GetProperty("AtlasName").SetValue(normal, "atlas");
            taskType.GetProperty("SpriteName").SetValue(normal, "sprite_normal");
            taskType.GetProperty("AllocW").SetValue(normal, 8);
            taskType.GetProperty("AllocH").SetValue(normal, 8);

            packerNormal.RequestPack((IPackRequest)normal);
            yield return null;
            yield return null;
            yield return null;

            float usageNormal = packerNormal.GetActualUsagePercentage();
            Debug.Log($"[CO-07] 阳性对照：正常任务占用={usageNormal:F6}（期望 > 0）" +
                      (usageNormal > 0f ? " ✔" : " ✘ FAIL 正常任务未装箱"));

            uint allocId = (uint)taskType.GetField("AllocId").GetValue(normal);
            packerNormal.Free(allocId, 8, 8);
            float usageAfterFree = packerNormal.GetActualUsagePercentage();
            Debug.Log($"[CO-07] 阳性对照：Free 后占用={usageAfterFree:F6}（期望 0）" +
                      (Mathf.Approximately(usageAfterFree, 0f) ? " ✔" : " ✘ FAIL"));
            Destroy(goNormal);

            Debug.Log("[CO-07] 验证结束。判定标准：取消任务占用=0；正常任务占用>0 且 Free 后=0。");
        }
    }
}
