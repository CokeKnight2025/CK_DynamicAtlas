using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using CK.RuntimePacker;

namespace CK.DynamicAtlas.Runtime
{
    public class PackRequestContext
    {
        public string AtlasName;
        public string SpriteName;
        public int AllocW;
        public int AllocH;

        public bool IsSuccess;
        public int AllocX;
        public int AllocY;
        public uint AllocId;

        public Action<PackRequestContext> OnComplete;
    }

    public class AtlasPacker : MonoBehaviour
    {
        private IBinPacker _rectPacker;
        private List<PackRequestContext> _pendingRequests = new List<PackRequestContext>();

        private int _atlasSize;
        private long _totalArea;
        private long _allocatedArea = 0;
        public long AllocatedArea => _allocatedArea;
        public long TotalArea => _totalArea;

        public bool IsRepacking { get; private set; } = false;

        // 【规则1】去掉了 _onRescueRepackRequired 委托，初始化回归极简
        public void Init(int atlasSize, int blockPadding)
        {
            _atlasSize = atlasSize;
            _totalArea = (long)atlasSize * atlasSize;
            _rectPacker = new GuillotierePacker(atlasSize / 4, atlasSize / 4, Allocator.Persistent);
            StartCoroutine(Co_ProcessPackBatch());
        }

        public void RequestPack(string atlasName, string spriteName, int allocW, int allocH, Action<PackRequestContext> onComplete)
        {
            var req = new PackRequestContext
            {
                AtlasName = atlasName,
                SpriteName = spriteName,
                AllocW = allocW,
                AllocH = allocH,
                OnComplete = onComplete
            };
            _pendingRequests.Add(req);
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
                var currentBatch = new List<PackRequestContext>(batchCount);
                for (int i = 0; i < batchCount; i++)
                {
                    currentBatch.Add(_pendingRequests[i]);
                }
                _pendingRequests.RemoveRange(0, batchCount);

                NativeArray<int2> sizes = new NativeArray<int2>(batchCount, Allocator.TempJob);
                NativeArray<int2> outPositions = new NativeArray<int2>(batchCount, Allocator.TempJob);
                NativeArray<uint> outAllocIds = new NativeArray<uint>(batchCount, Allocator.TempJob);

                for (int i = 0; i < batchCount; i++)
                {
                    sizes[i] = new int2(currentBatch[i].AllocW, currentBatch[i].AllocH);
                }

                int successCount = _rectPacker.AllocateBatch(sizes, outPositions, outAllocIds);

                // 【规则1】只做执行者，成功则赋值，失败则 IsSuccess = false，完全移除了抢救死锁悖论
                for (int i = 0; i < batchCount; i++)
                {
                    var req = currentBatch[i];
                    int2 pos = outPositions[i];

                    if (pos.x != -1 && pos.y != -1)
                    {
                        req.IsSuccess = true;
                        req.AllocX = pos.x;
                        req.AllocY = pos.y;
                        req.AllocId = outAllocIds[i];
                        _allocatedArea += (long)(req.AllocW * 4) * (req.AllocH * 4);
                    }
                    else
                    {
                        req.IsSuccess = false;
                    }
                }

                sizes.Dispose();
                outPositions.Dispose();
                outAllocIds.Dispose();

                foreach (var req in currentBatch)
                {
                    try
                    {
                        req.OnComplete?.Invoke(req);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[AtlasPacker] Error in callback: {ex}");
                    }
                }

                yield return null;
            }
        }

        public void Free(uint allocId, int allocW, int allocH)
        {
            if (_rectPacker != null && _rectPacker.IsCreated)
            {
                _rectPacker.Free(allocId);
                _allocatedArea -= (long)(allocW * 4) * (allocH * 4);
            }
        }

        public void FreeAll()
        {
            if (_rectPacker != null && _rectPacker.IsCreated)
            {
                _rectPacker.FreeAll();
            }
            _allocatedArea = 0;
            _pendingRequests.Clear();
        }

        public List<RepackItemResult> ExecuteRepack(List<RepackItemInfo> elements, out IBinPacker newPacker, out long newAllocatedArea)
        {
            // 1. 根据你的需求，内部仍然可以通过你现有的逻辑创建新实例
            newPacker = CreateNewPackerInstance(_atlasSize);
            newAllocatedArea = 0;

            // 如果算法在重排时需要先对 item 进行严格的排序 (例如面积降序) 来获得更优空间
            // 这里可以在执行实际分配前，按照 Pack 算法偏好将 elements 重排序
            elements.Sort((a, b) => (b.AllocW * b.AllocH).CompareTo(a.AllocW * a.AllocH));

            var results = new List<RepackItemResult>(elements.Count);

            foreach (var item in elements)
            {
                if (newPacker.Allocate(item.AllocW, item.AllocH, out int x, out int y, out uint id))
                {
                    newAllocatedArea += (long)(item.AllocW * 4) * (item.AllocH * 4);
                    results.Add(new RepackItemResult
                    {
                        UserData = item.UserData,
                        AllocX = x,
                        AllocY = y,
                        AllocId = id,
                        IsSuccess = true
                    });
                }
                else
                {
                    // 在极端挤占情况下的防御兜底
                    results.Add(new RepackItemResult { UserData = item.UserData, IsSuccess = false });
                }
            }

            return results;
        }

        public IBinPacker CreateNewPackerInstance(int atlasSize)
        {
            return new GuillotierePacker(atlasSize / 4, atlasSize / 4, Allocator.Persistent);
        }

        public void ReplacePackerInstance(IBinPacker newPacker, long newAllocatedArea)
        {
            if (_rectPacker != null && _rectPacker.IsCreated)
            {
                _rectPacker.Dispose();
            }
            _rectPacker = newPacker;
            _allocatedArea = newAllocatedArea;
        }

        public void SetRepackState(bool state)
        {
            IsRepacking = state;
        }

        private void OnDestroy()
        {
            if (_rectPacker != null && _rectPacker.IsCreated)
            {
                _rectPacker.Dispose();
            }
        }
    }
}