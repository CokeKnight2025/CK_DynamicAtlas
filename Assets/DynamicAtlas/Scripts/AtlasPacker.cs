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

        public bool IsRepacking { get; private set; } = false;

        public void Init(int atlasSize, int blockPadding)
        {
            _atlasSize = atlasSize;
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
            }
        }

        public void FreeAll()
        {
            if (_rectPacker != null && _rectPacker.IsCreated)
            {
                _rectPacker.FreeAll();
            }
            _pendingRequests.Clear();
        }

        // [新增] 透传底层 Packer 的实际面积占用率
        public float GetActualUsagePercentage()
        {
            return _rectPacker != null && _rectPacker.IsCreated ? _rectPacker.GetActualUsagePercentage() : 0f;
        }

        // [新增] 透传底层 Packer 的估算占用率 (包含死区)
        public float GetEstimatedUsage()
        {
            return _rectPacker != null && _rectPacker.IsCreated ? _rectPacker.GetEstimatedUsage() : 0f;
        }

        // 移除 out long newAllocatedArea
        public List<RepackItemResult> ExecuteRepack(List<RepackItemInfo> elements, out IBinPacker newPacker)
        {
            newPacker = CreateNewPackerInstance(_atlasSize);

            elements.Sort((a, b) => (b.AllocW * b.AllocH).CompareTo(a.AllocW * a.AllocH));

            var results = new List<RepackItemResult>(elements.Count);

            foreach (var item in elements)
            {
                if (newPacker.Allocate(item.AllocW, item.AllocH, out int x, out int y, out uint id))
                {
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
                    results.Add(new RepackItemResult { UserData = item.UserData, IsSuccess = false });
                }
            }

            return results;
        }

        public IBinPacker CreateNewPackerInstance(int atlasSize)
        {
            return new GuillotierePacker(atlasSize / 4, atlasSize / 4, Allocator.Persistent);
        }

        // 移除 long newAllocatedArea 参数
        public void ReplacePackerInstance(IBinPacker newPacker)
        {
            if (_rectPacker != null && _rectPacker.IsCreated)
            {
                _rectPacker.Dispose();
            }
            _rectPacker = newPacker;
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