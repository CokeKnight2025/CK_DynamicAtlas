using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using CK.RuntimePacker;

namespace CK.DynamicAtlas.Runtime
{
    public struct RepackItemInfo
    {
        public object UserData;
        public int AllocW;
        public int AllocH;
    }

    public struct RepackAllocation
    {
        public object UserData;
        public int AllocW;
        public int AllocH;
        public int NewAllocX;
        public int NewAllocY;
        public uint NewAllocId;
        public bool IsSuccess;
    }

    public class RepackPlan
    {
        public bool IsValid;
        public float ExpectedUsage;
        public List<RepackAllocation> Allocations;

        public RepackPlan(int capacity)
        {
            Allocations = new List<RepackAllocation>(capacity);
        }
    }

    public class AtlasPacker : MonoBehaviour
    {
        private IBinPacker _rectPacker;
        private IBinPacker _pendingRepackPacker;

        // 核心改动：直接存储接口引用，消除闭包和中间态类
        private List<IPackRequest> _pendingRequests = new List<IPackRequest>();
        private int _atlasSize;

        public bool IsRepacking { get; private set; } = false;

        public void Init(int atlasSize, int blockPadding)
        {
            _atlasSize = atlasSize;
            _rectPacker = CreateNewPackerInstance(_atlasSize);
            StartCoroutine(Co_ProcessPackBatch());
        }

        public void RequestPack(IPackRequest request)
        {
            _pendingRequests.Add(request);
        }

        private IEnumerator Co_ProcessPackBatch()
        {
            while (true)
            {
                if (_pendingRequests.Count == 0 || IsRepacking)
                {
                    yield return null;
                    continue;
                }

                int batchCount = _pendingRequests.Count;
                var currentBatch = new List<IPackRequest>(batchCount);
                for (int i = 0; i < batchCount; i++) currentBatch.Add(_pendingRequests[i]);
                _pendingRequests.RemoveRange(0, batchCount);

                NativeArray<int2> sizes = new NativeArray<int2>(batchCount, Allocator.TempJob);
                NativeArray<int2> outPositions = new NativeArray<int2>(batchCount, Allocator.TempJob);
                NativeArray<uint> outAllocIds = new NativeArray<uint>(batchCount, Allocator.TempJob);

                for (int i = 0; i < batchCount; i++)
                {
                    sizes[i] = new int2(currentBatch[i].AllocW, currentBatch[i].AllocH);
                }

                _rectPacker.AllocateBatch(sizes, outPositions, outAllocIds);

                for (int i = 0; i < batchCount; i++)
                {
                    var req = currentBatch[i];
                    int2 pos = outPositions[i];
                    bool success = (pos.x != -1 && pos.y != -1);

                    try
                    {
                        // 接口直接回调，状态由外部 Task 自己维护
                        req.OnPackCompleted(success, pos.x, pos.y, outAllocIds[i]);

                        // R-05 修复：任务在装箱回调中未接管该分配（排队后装箱前被取消），
                        // 迟到的装箱结果必须当场释放，否则 allocId 泄漏。
                        if (success && !req.HasAcceptedPackResult(outAllocIds[i]))
                        {
                            _rectPacker.Free(outAllocIds[i]);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[AtlasPacker] Error in callback for {req.SpriteName}: {ex}");
                        // 回调异常时释放本次分配，避免泄漏
                        if (success) _rectPacker.Free(outAllocIds[i]);
                    }
                }

                sizes.Dispose();
                outPositions.Dispose();
                outAllocIds.Dispose();

                yield return null;
            }
        }

        public void Free(uint allocId, int allocW, int allocH)
        {
            if (_rectPacker != null && _rectPacker.IsCreated) _rectPacker.Free(allocId);
        }

        public void FreeAll()
        {
            if (_rectPacker != null && _rectPacker.IsCreated) _rectPacker.FreeAll();
            _pendingRequests.Clear();
        }

        public float GetActualUsagePercentage() => _rectPacker?.IsCreated == true ? _rectPacker.GetActualUsagePercentage() : 0f;
        public float GetEstimatedUsage() => _rectPacker?.IsCreated == true ? _rectPacker.GetEstimatedUsage() : 0f;
        public void SetRepackState(bool state) => IsRepacking = state;
        private IBinPacker CreateNewPackerInstance(int atlasSize) => new GuillotierePacker(atlasSize / 4, atlasSize / 4, Allocator.Persistent);

        // =========================================================================
        // [模块]: 两阶段提交事务 (Two-Phase Commit)
        // =========================================================================

        public RepackPlan PrepareRepackPlan(List<RepackItemInfo> elements)
        {
            AbortRepack();
            _pendingRepackPacker = CreateNewPackerInstance(_atlasSize);
            var plan = new RepackPlan(elements.Count);

            elements.Sort((a, b) => (b.AllocW * b.AllocH).CompareTo(a.AllocW * a.AllocH));

            bool isAllSuccess = true;
            foreach (var item in elements)
            {
                if (_pendingRepackPacker.Allocate(item.AllocW, item.AllocH, out int x, out int y, out uint id))
                {
                    plan.Allocations.Add(new RepackAllocation
                    {
                        UserData = item.UserData,
                        AllocW = item.AllocW,
                        AllocH = item.AllocH,
                        NewAllocX = x,
                        NewAllocY = y,
                        NewAllocId = id,
                        IsSuccess = true
                    });
                }
                else
                {
                    plan.Allocations.Add(new RepackAllocation { UserData = item.UserData, IsSuccess = false });
                    isAllSuccess = false;
                }
            }

            plan.IsValid = isAllSuccess;
            plan.ExpectedUsage = _pendingRepackPacker.GetEstimatedUsage();
            return plan;
        }

        public void CommitRepack()
        {
            if (_pendingRepackPacker == null || !_pendingRepackPacker.IsCreated) return;
            if (_rectPacker != null && _rectPacker.IsCreated) _rectPacker.Dispose();
            _rectPacker = _pendingRepackPacker;
            _pendingRepackPacker = null;
        }

        public void AbortRepack()
        {
            if (_pendingRepackPacker != null && _pendingRepackPacker.IsCreated) _pendingRepackPacker.Dispose();
            _pendingRepackPacker = null;
        }

        private void OnDestroy()
        {
            if (_rectPacker != null && _rectPacker.IsCreated) _rectPacker.Dispose();
            if (_pendingRepackPacker != null && _pendingRepackPacker.IsCreated) _pendingRepackPacker.Dispose();
        }
    }
}