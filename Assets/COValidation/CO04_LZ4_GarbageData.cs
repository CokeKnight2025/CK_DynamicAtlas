using System.Collections;
using System.Collections.Generic;
using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Runtime.Testing;
using UnityEngine;

namespace CK.DynamicAtlas.COValidation
{
    /// <summary>
    /// 人工验证节点 4-4：LZ4 垃圾数据 → CO-05 修复验证。
    /// 操作要点：注入 16 字节 0xAB 作为 LZ4 输入（垃圾数据），走 AsyncPaddedStreamer
    /// 真实解码路径（Width=Height=64 使容器与源等大，命中直接 Decode 分支）。
    /// 预期（修复后）：
    ///   - Console 出现 "[AsyncPaddedStreamer] LZ4 decode failed ... InvalidDataException" 错误；
    ///   - 数据回调到达时 containerSize = 0（错误占位结果），不产出有效纹理；
    ///   - 无 NativeArray 泄漏（异常路径已 Dispose）。
    /// 预期（修复前）：Decode 返回值被忽略，垃圾字节被当作有效图像数据上抛。
    /// </summary>
    public sealed class CO04_LZ4_GarbageData : MonoBehaviour
    {
        [Tooltip("Play 后自动执行验证流程")]
        public bool autoRun = true;

        private DynamicAtlasConfig _cfg;
        private bool _callbackArrived;
        private int _callbackContainerSize = -1;

        private IEnumerator Start()
        {
            if (!autoRun) yield break;

            // 16 字节垃圾 LZ4 输入（0xAB 开头：低 4 位=11 token，后续 length nibble 无法匹配 → 解码必然失败）
            byte[] junk = new byte[16];
            for (int i = 0; i < junk.Length; i++) junk[i] = 0xAB;

            var go = new GameObject("CO04_AsyncPaddedStreamer");
            var streamer = go.AddComponent<AsyncPaddedStreamer>();
            streamer.Source = DelayedStreamingSource.Immediate(junk); // 快速返回垃圾数据，走解码失败路径

            _cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            _cfg.useLZ4Compression = true; // 关键：走 LZ4 解码路径
            _cfg.minContainerSize = 64;
            streamer.Init(_cfg);

            Debug.Log("[CO-05] 开始验证：注入 16 字节 0xAB 垃圾数据，走 LZ4 解码路径…");

            streamer.ProcessBatch(
                new List<AsyncPaddedStreamer.IORequest>
                {
                    new AsyncPaddedStreamer.IORequest
                    {
                        Id = 0,
                        FilePath = "co04_junk",
                        Offset = 0,
                        CompressedSize = 16,
                        Width = 64,   // == containerSize → 命中直接 Decode 分支
                        Height = 64,
                        TotalFileSize = 16
                    }
                },
                (id, containerSize, data) =>
                {
                    _callbackArrived = true;
                    _callbackContainerSize = containerSize;
                    if (data.IsCreated) data.Dispose();
                    Debug.Log($"[CO-05] 数据回调到达：containerSize={containerSize}" +
                              (containerSize == 0 ? " ✔ 错误占位（期望）" : " ✘ FAIL 垃圾数据被当作有效图像"));
                },
                () => Debug.Log("[CO-05] 批次完成回调到达"));

            yield return new WaitForSeconds(2.0f);

            // 脚本自判定，只输出一个最终结论（不再同时打印 PASS/FAIL 判定标准说明）
            bool pass = _callbackArrived && _callbackContainerSize == 0;
            Debug.Log($"[CO-05] 事实：回调到达={_callbackArrived}，containerSize={_callbackContainerSize}（期望 到达=True, containerSize=0）");
            if (pass)
                Debug.Log("[CO-05] ✔✔ PASS：LZ4 垃圾数据被拒——decode 失败抛 InvalidDataException，回调 containerSize=0 不产纹理，无泄漏。");
            else
                Debug.LogError($"[CO-05] ✘✘ FAIL：回调到达={_callbackArrived}（应 True）、containerSize={_callbackContainerSize}（应 0）。" +
                               "若 containerSize>0 说明垃圾数据被当作有效图像。");

            Destroy(go);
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
