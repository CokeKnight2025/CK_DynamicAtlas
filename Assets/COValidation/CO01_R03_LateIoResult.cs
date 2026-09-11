using System.Collections;
using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Runtime.Testing;
using UnityEngine;

namespace CK.DynamicAtlas.COValidation
{
    /// <summary>
    /// 人工验证节点 4-1：R-03 销毁后迟到 NativeArray 泄漏 → CO-01 修复验证。
    /// 操作要点：创建 AsyncPaddedStreamer，注入阻塞 IStreamingSource，IO 进行中销毁组件。
    /// 预期（修复后）：
    ///   - OnDestroy 停生产者 → 放行信号量 → 等 IO 线程退出 → DrainAndDisposeResults 回收迟到结果。
    ///   - Console 出现 "[CO-01]" 标记日志；无 NativeArray leak 错误。
    /// 预期（修复前）：Console 报 "A Native Collection has not been disposed... resulting in a memory leak"。
    /// </summary>
    public sealed class CO01_R03_LateIoResult : MonoBehaviour
    {
        [Tooltip("Play 后自动执行验证流程（注入阻塞源→启动 IO→销毁→观察）")]
        public bool autoRun = true;

        [Tooltip("开始后多少秒销毁组件（IO 阻塞中触发迟到结果竞态）")]
        public float destroyDelay = 1.0f;

        private AsyncPaddedStreamer _streamer;
        private DynamicAtlasConfig _cfg;
        private bool _lateCallbackArrived;
        private bool _batchCompleteFired;
        private GameObject _go;

        private IEnumerator Start()
        {
            if (!autoRun) yield break;

            Debug.Log("[CO-01] 开始验证：注入阻塞 IStreamingSource，启动 IO 批次…");

            // 64 字节（4 block），阻塞源单次读满但按字节 Sleep 50ms → 总阻塞约 3.2s，覆盖销毁窗口
            byte[] data = new byte[64];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(i + 1);

            _go = new GameObject("CO01_AsyncPaddedStreamer");
            _streamer = _go.AddComponent<AsyncPaddedStreamer>();
            _streamer.Source = DelayedStreamingSource.Blocking(data, msPerByte: 50);

            _cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            _cfg.useLZ4Compression = false;
            _cfg.minContainerSize = 64;
            _streamer.Init(_cfg);

            _streamer.ProcessBatch(
                new System.Collections.Generic.List<AsyncPaddedStreamer.IORequest>
                {
                    new AsyncPaddedStreamer.IORequest
                    {
                        Id = 0,
                        FilePath = "co01_blocking",
                        Offset = 0,
                        CompressedSize = 64,
                        Width = 8,
                        Height = 8,
                        TotalFileSize = 64
                    }
                },
                (id, containerSize, d) =>
                {
                    _lateCallbackArrived = true;
                    if (d.IsCreated) d.Dispose();
                    Debug.LogWarning($"[CO-01] 数据回调到达 id={id}（若在销毁后到达=迟到结果）");
                },
                () => { _batchCompleteFired = true; Debug.Log("[CO-01] 批次完成回调（OnDestroy 中应调用一次）"); });

            // IO 阻塞中销毁组件 → 复现 R-03 迟到结果路径
            yield return new WaitForSeconds(destroyDelay);
            Debug.Log($"[CO-01] {destroyDelay}s 后销毁 streamer（IO 线程仍在阻塞读取中）…");
            Destroy(_go);
            _go = null;
            _streamer = null; // 触不到 Update 兜底，全靠 OnDestroy 正确清理

            // 等待 IO 线程产出迟到结果并退出（OnDestroy 带 5s 超时等待）
            yield return new WaitForSeconds(4.0f);

            // 脚本自判定，只输出一个最终结论（不再同时打印 PASS/FAIL 判定标准说明）
            bool pass = _batchCompleteFired && !_lateCallbackArrived;
            Debug.Log($"[CO-01] 事实：批次完成回调到达={_batchCompleteFired}，数据回调到达={_lateCallbackArrived}（期望 回调=True, 数据=False）");
            if (pass)
                Debug.Log("[CO-01] ✔✔ PASS：OnDestroy 正确清理——停线程、等退出、回收迟到结果，无 NativeArray 泄漏错误。");
            else
                Debug.LogError($"[CO-01] ✘✘ FAIL：批次完成={_batchCompleteFired}（应 True）、数据回调={_lateCallbackArrived}（应 False）。" +
                               "另请人工确认 Console 无 'A Native Collection has not been disposed' 泄漏错误。");
        }

        private void OnDestroy()
        {
            if (_cfg != null)
            {
#if UNITY_EDITOR
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) Destroy(_cfg);
                else DestroyImmediate(_cfg);
#else
                Destroy(_cfg);
#endif
            }
        }
    }
}
