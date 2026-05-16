using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using CK.RuntimePacker;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// 包装需要进行批处理分配的上下文请求
    /// </summary>
    public class PackRequestContext
    {
        public string AtlasName;
        public string SpriteName;
        public int AllocW;
        public int AllocH;

        // 分配结果
        public bool IsSuccess;
        public int AllocX;
        public int AllocY;
        public uint AllocId;

        public Action<PackRequestContext> OnComplete;
    }

    public class AtlasPacker : MonoBehaviour
    {
        public static AtlasPacker Instance { get; private set; }

        private IBinPacker _rectPacker;
        private List<PackRequestContext> _pendingRequests = new List<PackRequestContext>();
        private bool _isProcessingBatch = false;

        // 水位线与面积统计
        private long _totalArea;
        private long _allocatedArea = 0;
        public long AllocatedArea => _allocatedArea;
        public long TotalArea => _totalArea;

        public bool IsRepacking { get; private set; } = false;

        public void Init(int atlasSize, int blockPadding)
        {
            Instance = this;
            _totalArea = (long)atlasSize * atlasSize;

            // 按照原逻辑初始化 GuillotierePacker
            _rectPacker = new GuillotierePacker(atlasSize / 4, atlasSize / 4, Allocator.Persistent);
            StartCoroutine(Co_ProcessPackBatch());
        }

        /// <summary>
        /// 提交一个打包请求，等待分帧批处理
        /// </summary>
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

        /// <summary>
        /// 核心改造点 2：采用协程每一帧处理一批数据（暂时不设上限）
        /// </summary>
        private IEnumerator Co_ProcessPackBatch()
        {
            while (true)
            {
                // 如果当前没有请求，或者正在进行重排，则挂起
                if (_pendingRequests.Count == 0 || IsRepacking)
                {
                    yield return null;
                    continue;
                }

                _isProcessingBatch = true;

                // 暂不设上限，将当前队列里的所有任务作为一批处理
                int batchCount = _pendingRequests.Count;
                var currentBatch = new List<PackRequestContext>(batchCount);
                for (int i = 0; i < batchCount; i++)
                {
                    currentBatch.Add(_pendingRequests[i]);
                }
                _pendingRequests.RemoveRange(0, batchCount);

                // 构建 NativeArray 供 AllocateBatch 使用
                NativeArray<int2> sizes = new NativeArray<int2>(batchCount, Allocator.TempJob);
                NativeArray<int2> outPositions = new NativeArray<int2>(batchCount, Allocator.TempJob);
                NativeArray<uint> outAllocIds = new NativeArray<uint>(batchCount, Allocator.TempJob);

                for (int i = 0; i < batchCount; i++)
                {
                    sizes[i] = new int2(currentBatch[i].AllocW, currentBatch[i].AllocH);
                }

                // 调用 IBinPacker 的批量分配接口
                int successCount = _rectPacker.AllocateBatch(sizes, outPositions, outAllocIds);

                bool needRescueRepack = false;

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
                        needRescueRepack = true; // 只要有一个失败，说明空间触顶，需要触发紧急重排
                    }
                }

                // 释放 Native 内存
                sizes.Dispose();
                outPositions.Dispose();
                outAllocIds.Dispose();

                // 边界处理：如果出现分配失败，在此处触发阻塞式重排拯救空间，并对失败的块进行二次重试
                if (needRescueRepack)
                {
                    Debug.LogWarning("[AtlasPacker] Batch allocation hit full space. Triggering immediate rescue repack.");
                    // 通知 Manager 执行紧急重排 (同步阻塞式)
                    AtlasManager.Instance.RepackImmediate();

                    // 重排后，对刚才失败的请求进行单点抢救尝试
                    foreach (var req in currentBatch)
                    {
                        if (!req.IsSuccess)
                        {
                            if (_rectPacker.Allocate(req.AllocW, req.AllocH, out int x, out int y, out uint id))
                            {
                                req.IsSuccess = true;
                                req.AllocX = x;
                                req.AllocY = y;
                                req.AllocId = id;
                                _allocatedArea += (long)(req.AllocW * 4) * (req.AllocH * 4);
                            }
                            else
                            {
                                Debug.LogError($"[AtlasPacker] Fatal: Cannot fit {req.SpriteName} even after rescue repack.");
                            }
                        }
                    }
                }

                // 派发回调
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

                _isProcessingBatch = false;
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

        // ==========================================
        // 开放给 AtlasManager 重排专用的底层接口
        // ==========================================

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