using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Debug = UnityEngine.Debug;
using UnityEngine;
using CK.SAS;

namespace CK.DynamicAtlas.Runtime
{
    public class ResidentBytesStreamer : MonoBehaviour
    {
        [Header("Cache Settings")]
        public float autoReleaseSeconds = 30f;

        private const int BLOCK_SIZE = 4;
        private const int BYTES_PER_BLOCK = 16;

        private class ResidentBlob
        {
            public byte[] Data;
            // 弃用 Time.time，改用线程安全的 TickCount64 以支持多线程更新
            public long LastAccessTick;
        }

        // 用于追踪一个批次的状态
        private class BatchContext
        {
            public Action<int, int, NativeArray<byte>> OnDataLoaded;
            public Action OnBatchComplete;
            public int PendingCount;
        }

        private struct ResultItem
        {
            public int Id;
            public int ContainerSize;
            public NativeArray<byte> Data;
            public BatchContext Batch;
            public bool IsError;
        }

        private ConcurrentDictionary<string, ResidentBlob> _memoryCache = new ConcurrentDictionary<string, ResidentBlob>();
        // 使用 TaskCompletionSource 来实现无锁的单次 IO 屏障
        private ConcurrentDictionary<string, Task<byte[]>> _pendingReads = new ConcurrentDictionary<string, Task<byte[]>>();
        private ConcurrentQueue<ResultItem> _resultQueue = new ConcurrentQueue<ResultItem>();

        private long _releaseTicks;

        public void Init(DynamicAtlasConfig cfg)
        {
            // 优先使用配置统合的自动释放秒数（默认值与原写字段一致）
            autoReleaseSeconds = cfg.residentAutoReleaseSeconds;
        }

        private void Update()
        {
            // 1. 处理主线程回调分发 (无锁，极速)
            while (_resultQueue.TryDequeue(out var res))
            {
                if (!res.IsError)
                {
                    res.Batch.OnDataLoaded?.Invoke(res.Id, res.ContainerSize, res.Data);
                }
                else
                {
                    res.Batch.OnDataLoaded?.Invoke(res.Id, 0, default);
                }

                if (Interlocked.Decrement(ref res.Batch.PendingCount) == 0)
                {
                    res.Batch.OnBatchComplete?.Invoke();
                }
            }

            // 2. 缓存清理 (利用 ConcurrentDictionary 的安全枚举器，避免每帧分配 List)
            long currentTick = System.Diagnostics.Stopwatch.GetTimestamp();

            foreach (var kvp in _memoryCache)
            {
                // 逻辑不变，但比较的单位变成了高精度 Ticks
                if (currentTick - kvp.Value.LastAccessTick > _releaseTicks)
                {
                    if (_memoryCache.TryRemove(kvp.Key, out _))
                    {
                        Debug.Log($"[ResidentBytesStreamer] Auto released resident atlas: {kvp.Key}");
                    }
                }
            }
        }

        public void ProcessBatch(
          List<AsyncPaddedStreamer.IORequest> requests,
          Action<int, int, NativeArray<byte>> onDataLoaded,
          Action onBatchComplete)
        {
            if (requests == null || requests.Count == 0)
            {
                onBatchComplete?.Invoke();
                return;
            }

            var batchCtx = new BatchContext
            {
                OnDataLoaded = onDataLoaded,
                OnBatchComplete = onBatchComplete,
                PendingCount = requests.Count
            };

            var cfg = DynamicAtlasConfig.Default;
            bool useLZ4 = cfg.useLZ4Compression;

            // 彻底抛弃协程，将每个请求压入 ThreadPool 并行处理
            foreach (var req in requests)
            {
                Task.Run(() => ProcessSingleRequestAsync(req, batchCtx, useLZ4));
            }
        }

        private async Task ProcessSingleRequestAsync(
          AsyncPaddedStreamer.IORequest req,
          BatchContext batchCtx,
          bool useLZ4)
        {
            try
            {
                ResidentBlob blob;

                // 第一阶段：多线程安全的防穿透缓存读取
                if (!_memoryCache.TryGetValue(req.FilePath, out blob))
                {
                    var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var actualTask = _pendingReads.GetOrAdd(req.FilePath, tcs.Task);

                    if (actualTask == tcs.Task) // 我是第一个到达的线程，由我执行真实 IO
                    {
                        try
                        {
                            byte[] fileData = new byte[req.TotalFileSize];
                            using (var stream = new StreamingAssetStream(req.FilePath))
                            {
                                int offset = 0;
                                int remaining = (int)req.TotalFileSize;
                                while (remaining > 0)
                                {
                                    int read = stream.Read(fileData, offset, remaining);
                                    if (read <= 0) break;
                                    offset += read;
                                    remaining -= read;
                                }
                            }

                            blob = new ResidentBlob
                            {
                                Data = fileData,
                                LastAccessTick = System.Diagnostics.Stopwatch.GetTimestamp()
                            };
                            _memoryCache.TryAdd(req.FilePath, blob);
                            tcs.SetResult(fileData);
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"[ResidentBytesStreamer] IO failed for {req.FilePath}: {e}");
                            tcs.SetException(e);
                        }
                        finally
                        {
                            _pendingReads.TryRemove(req.FilePath, out _);
                        }
                    }

                    // 等待 IO 完成（可能是当前线程，也可能是其他线程的 Task）
                    byte[] data = await actualTask;
                    if (blob == null) _memoryCache.TryGetValue(req.FilePath, out blob);
                }

                // 刷新访问时间 (线程安全的原子赋值)
                Interlocked.Exchange(ref blob.LastAccessTick, System.Diagnostics.Stopwatch.GetTimestamp());

                // 第二阶段：尺寸计算与内存分配 (完全在后台线程)
                int maxSide = Mathf.Max(req.Width, req.Height);
                int containerSize = Mathf.NextPowerOfTwo(maxSide);
                if (containerSize < DynamicAtlasConfig.Default.minContainerSize) containerSize = DynamicAtlasConfig.Default.minContainerSize;

                int blocksAcross = containerSize / BLOCK_SIZE;
                int blocksDown = containerSize / BLOCK_SIZE;
                int totalBytes = blocksAcross * blocksDown * BYTES_PER_BLOCK;

                // NativeArray 允许在子线程 Allocator.Persistent
                NativeArray<byte> paddedData = new NativeArray<byte>(totalBytes, Allocator.Persistent, NativeArrayOptions.ClearMemory);

                // 第三阶段：解压与 Padding 组装
                ProcessDecompression(blob.Data, paddedData, req, containerSize, useLZ4, totalBytes);

                _resultQueue.Enqueue(new ResultItem
                {
                    Id = req.Id,
                    ContainerSize = containerSize,
                    Data = paddedData,
                    Batch = batchCtx,
                    IsError = false
                });
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ResidentBytesStreamer] Processing failed for {req.FilePath}: {ex}");
                _resultQueue.Enqueue(new ResultItem { Id = req.Id, Batch = batchCtx, IsError = true });
            }
        }

        private void ProcessDecompression(
          byte[] sourceData,
          NativeArray<byte> paddedData,
          AsyncPaddedStreamer.IORequest req,
          int containerSize,
          bool useLZ4,
          int totalBytes)
        {
            // 核心优化：使用 ArrayPool 替代 new byte[]，彻底消灭解压时的 GC Alloc 尖峰
            byte[] rentedBuffer = null;

            try
            {
                if (useLZ4)
                {
                    int srcBlocksX = (req.Width + BLOCK_SIZE - 1) / BLOCK_SIZE;
                    int srcBlocksY = (req.Height + BLOCK_SIZE - 1) / BLOCK_SIZE;
                    int uncompressedPaddedSize = srcBlocksX * srcBlocksY * BYTES_PER_BLOCK;

                    if (req.Width == containerSize && req.Height == containerSize)
                    {
                        unsafe
                        {
                            byte* dstPtr = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);
                            fixed (byte* srcBase = sourceData)
                            {
                                byte* srcPtr = srcBase + req.Offset;
                                K4os.Compression.LZ4.LZ4Codec.Decode(srcPtr, req.CompressedSize, dstPtr, totalBytes);
                            }
                        }
                    }
                    else
                    {
                        // 改用内存池租赁
                        rentedBuffer = ArrayPool<byte>.Shared.Rent(uncompressedPaddedSize);
                        unsafe
                        {
                            fixed (byte* srcBase = sourceData)
                            fixed (byte* decPtr = rentedBuffer)
                            {
                                byte* srcPtr = srcBase + req.Offset;
                                K4os.Compression.LZ4.LZ4Codec.Decode(srcPtr, req.CompressedSize, decPtr, uncompressedPaddedSize);
                            }

                            int srcRowBytes = srcBlocksX * BYTES_PER_BLOCK;
                            int dstRowBytes = (containerSize / BLOCK_SIZE) * BYTES_PER_BLOCK;
                            byte* dstBase = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);

                            fixed (byte* srcBaseDec = rentedBuffer)
                            {
                                for (int y = 0; y < srcBlocksY; y++)
                                {
                                    byte* sPtr = srcBaseDec + (y * srcRowBytes);
                                    byte* dPtr = dstBase + (y * dstRowBytes);
                                    UnsafeUtility.MemCpy(dPtr, sPtr, srcRowBytes);
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (req.Width == containerSize && req.Height == containerSize)
                    {
                        unsafe
                        {
                            byte* dstPtr = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);
                            fixed (byte* srcBase = sourceData)
                            {
                                byte* srcPtr = srcBase + req.Offset;
                                UnsafeUtility.MemCpy(dstPtr, srcPtr, req.CompressedSize);
                            }
                        }
                    }
                    else
                    {
                        int srcBlocksX = (req.Width + BLOCK_SIZE - 1) / BLOCK_SIZE;
                        int srcBlocksY = (req.Height + BLOCK_SIZE - 1) / BLOCK_SIZE;
                        int srcRowBytes = srcBlocksX * BYTES_PER_BLOCK;
                        int dstRowBytes = (containerSize / BLOCK_SIZE) * BYTES_PER_BLOCK;

                        unsafe
                        {
                            byte* dstBase = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);
                            fixed (byte* srcBaseArr = sourceData)
                            {
                                byte* srcBase = srcBaseArr + req.Offset;
                                for (int y = 0; y < srcBlocksY; y++)
                                {
                                    byte* sPtr = srcBase + (y * srcRowBytes);
                                    byte* dPtr = dstBase + (y * dstRowBytes);
                                    UnsafeUtility.MemCpy(dPtr, sPtr, srcRowBytes);
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                // 必须在 finally 中归还租赁的内存池
                if (rentedBuffer != null)
                {
                    ArrayPool<byte>.Shared.Return(rentedBuffer);
                }
            }
        }
    }
}