using System.Reflection;
using CK.DynamicAtlas.Runtime;
using NUnit.Framework;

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

        // CO-07：R-05 用例已迁移至 PlayMode（R05_CancelBeforePackPlayModeTests），
        // EditMode 中 StartCoroutine 不执行，无法真实驱动装箱协程，保留于此只会假通过。
        // PlayMode 版本包含阳性对照（正常任务确实装箱）与取消任务释放断言。
    }
}

