using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Debug = UnityEngine.Debug;
using UnityEngine;
using CK.SAS;
using CK.DynamicAtlas.Runtime.Testing;

namespace CK.DynamicAtlas.Runtime
{
    public class ResidentBytesStreamer : MonoBehaviour
    {
        [Header("Cache Settings")]
        public float autoReleaseSeconds = 30f;

        // --- Testing seams (optional, T2) ---
        // 时钟注入点：默认系统时钟（行为与现状一致），测试可注入可控时钟。
        public IAtlasClock Clock { get; set; } = SystemAtlasClock.Instance;

        // 字节流源注入点：默认 StreamingAssetStream（行为与现状一致），测试可注入短读/损坏流。
        public IStreamingSource Source { get; set; } = DefaultStreamingSource.Instance;

        private const int BYTES_PER_BLOCK = AtlasDataLayout.BytesPerBlock;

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

        private bool _isRunning = true;

        // R17-05：在飞「检查门闩→写队列/缓存」交接临界计数。
        // Volatile 只保证标志可见，不保证检查+交接原子；OnDestroy 先关门闩，
        // 再有界等待该计数归零，之后才 drain/清缓存——销毁后不再有任何写入。
        private int _inflightHandoff;

        private long _releaseTicks;
        private int _minContainerSize = 64;
        private int _atlasSize = 4096;
        private bool _useLZ4Compression = true;

        public void Init(DynamicAtlasConfig cfg)
        {
            // 优先使用配置统合的自动释放秒数（默认值与原写字段一致）
            autoReleaseSeconds = cfg.residentAutoReleaseSeconds;
            // R-01 修复：把 autoReleaseSeconds 换算成当前时钟的 tick 阈值，
            // 否则 _releaseTicks 恒为 0，Update 第一帧就会驱逐刚写入的缓存。
            _releaseTicks = Clock.TicksFromSeconds(autoReleaseSeconds);
            // R-02 修复：主线程快照配置，后台线程不再读 DynamicAtlasConfig.Default
            _minContainerSize = cfg.minContainerSize;
            _atlasSize = cfg.atlasSize;
            _useLZ4Compression = cfg.useLZ4Compression;
        }

        private void Update()
        {
            // R-03：销毁后 ThreadPool 任务仍会投递迟到结果，兜底回收 NativeArray 防泄漏
            if (!_isRunning)
            {
                DrainResultQueue(drainOnly: true);
                return;
            }

            // 1. 处理主线程回调分发 (无锁，极速)
            DrainResultQueue();

            // 2. 缓存清理 (利用 ConcurrentDictionary 的安全枚举器，避免每帧分配 List)
            long currentTick = Clock.GetTimestamp();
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

        /// <summary>分发结果队列；销毁路径（drainOnly=true）只回收 NativeArray 不触发回调。</summary>
        private void DrainResultQueue(bool drainOnly = false)
        {
            while (_resultQueue.TryDequeue(out var res))
            {
                if (drainOnly)
                {
                    // R-03：对象销毁后不再有消费者，迟到结果的 NativeArray 必须当场回收
                    if (res.Data.IsCreated) res.Data.Dispose();
                    continue;
                }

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
        }

        private void OnDestroy()
        {
            // R17-05：先关门闩阻止新的交接，再有界等待在飞临界退出。
            // 交接段只有一次字典写/入队（微秒级），1s 上限足够；超时仅报错不阻塞退出。
            // 配置快照销毁责任：快照由 AtlasManager 持有，须在最后一个后台使用者
            // （本组件与 AsyncPaddedStreamer）退出后销毁。
            Volatile.Write(ref _isRunning, false);
            var waitWatch = System.Diagnostics.Stopwatch.StartNew();
            while (Volatile.Read(ref _inflightHandoff) > 0 && waitWatch.ElapsedMilliseconds < 1000)
                Thread.SpinWait(100);
            if (Volatile.Read(ref _inflightHandoff) > 0)
                Debug.LogError("[ResidentBytesStreamer] OnDestroy 等待在飞交接超时，可能有迟到结果未按协议终结。");
            DrainResultQueue(drainOnly: true);
            _memoryCache.Clear();
        }

        /// <summary>
        /// R17-05：进入交接临界。返回 true 表示持有门闩内许可，调用方必须配对 ExitHandoff；
        /// 返回 false 表示组件已停止/正在销毁——调用方不得再写队列或缓存，须自行终结资源与批次。
        /// </summary>
        private bool TryEnterHandoff()
        {
            if (!Volatile.Read(ref _isRunning)) return false;
            Interlocked.Increment(ref _inflightHandoff);
            if (Volatile.Read(ref _isRunning)) return true;
            // 关门闩与自增之间存在交错：退出计数并拒绝
            Interlocked.Decrement(ref _inflightHandoff);
            return false;
        }

        private void ExitHandoff() => Interlocked.Decrement(ref _inflightHandoff);

        /// <summary>销毁后批次收尾：只减计数，不触发业务回调（已无消费者）。</summary>
        private static void FinalizeBatchSilently(BatchContext batch)
        {
            Interlocked.Decrement(ref batch.PendingCount);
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

            // R-02 修复：使用 Init 时快照的配置，不再现读 DynamicAtlasConfig.Default
            bool useLZ4 = _useLZ4Compression;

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
            // CO-01：NativeArray 所有权明确——分配后异常或已停止时必须在本层释放
            NativeArray<byte> paddedData = default(NativeArray<byte>);
            bool dataOwned = false;
            try
            {
                int containerSize = AtlasDataLayout.GetContainerSize(req, _minContainerSize, _atlasSize);
                if (req.TotalFileSize <= 0 || req.TotalFileSize > int.MaxValue)
                    throw new InvalidDataException($"Invalid resident file length {req.TotalFileSize} for {req.FilePath}");

                AtlasDataLayout.ValidateReadRange(req.Offset, req.CompressedSize, req.TotalFileSize, req.FilePath);
                AtlasDataLayout.ValidatePayloadLength(req, useLZ4);
                ResidentBlob blob;

                // 第一阶段：多线程安全的防穿透缓存读取
                bool cached = _memoryCache.TryGetValue(req.FilePath, out blob);
                if (!cached)
                {
                    var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var actualTask = _pendingReads.GetOrAdd(req.FilePath, tcs.Task);

                    if (actualTask == tcs.Task) // 我是第一个到达的线程，由我执行真实 IO
                    {
                        try
                        {
                            // 校验：声明的文件大小与流源实际长度一致（默认路径两者等价）
                            long sourceLength = Source.GetLength(req.FilePath);
                            if (sourceLength < req.TotalFileSize)
                            {
                                throw new InvalidDataException(
                                    $"[ResidentBytesStreamer] Source length {sourceLength} < declared TotalFileSize {req.TotalFileSize} for {req.FilePath}");
                            }

                            byte[] fileData = new byte[req.TotalFileSize];
                            using (var stream = Source.Open(req.FilePath))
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

                                // 短读校验：读不满声明长度视为损坏，而不是把尾部垃圾字节当有效数据
                                if (remaining > 0)
                                {
                                    throw new InvalidDataException(
                                        $"[ResidentBytesStreamer] Short read for {req.FilePath}: expected {req.TotalFileSize} bytes, got {offset}");
                                }
                            }

                            blob = new ResidentBlob
                            {
                                Data = fileData,
                                LastAccessTick = Clock.GetTimestamp()
                            };
                            // R17-05：缓存写入纳入交接临界——销毁后不再重新填充缓存
                            if (TryEnterHandoff())
                            {
                                try { _memoryCache.TryAdd(req.FilePath, blob); }
                                finally { ExitHandoff(); }
                            }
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
                req.Trace?.ReadComplete(cached);
                Interlocked.Exchange(ref blob.LastAccessTick, Clock.GetTimestamp());

                // 快速路径：已停止则不分配，自行静默终结批次（不写队列）
                if (!Volatile.Read(ref _isRunning))
                {
                    FinalizeBatchSilently(batchCtx);
                    return;
                }

                // 第二阶段：尺寸计算与内存分配 (完全在后台线程)
                AtlasDataLayout.ValidateReadRange(req.Offset, req.CompressedSize, blob.Data.Length, req.FilePath);
                int totalBytes = AtlasDataLayout.SpriteBytes(containerSize, containerSize);

                // NativeArray 允许在子线程 Allocator.Persistent
                paddedData = new NativeArray<byte>(totalBytes, Allocator.Persistent, NativeArrayOptions.ClearMemory);
                dataOwned = true;

                // 第三阶段：解压与 Padding 组装
                ProcessDecompression(blob.Data, paddedData, req, containerSize, useLZ4, totalBytes);
                req.Trace?.Decoded();

                // R17-05：检查门闩 + 入队必须原子（交接临界）。
                // 销毁后任务自行 Dispose 并静默终结批次，不再写无消费者队列。
                if (!TryEnterHandoff())
                {
                    if (dataOwned && paddedData.IsCreated)
                    {
                        paddedData.Dispose();
                        dataOwned = false;
                    }
                    FinalizeBatchSilently(batchCtx);
                    return;
                }
                try
                {
                    _resultQueue.Enqueue(new ResultItem
                    {
                        Id = req.Id,
                        ContainerSize = containerSize,
                        Data = paddedData,
                        Batch = batchCtx,
                        IsError = false
                    });
                    dataOwned = false; // 所有权已转移给结果队列消费者
                }
                finally
                {
                    ExitHandoff();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ResidentBytesStreamer] Processing failed for {req.FilePath}: {ex}");
                // CO-01：异常路径释放已分配数组
                if (dataOwned && paddedData.IsCreated)
                {
                    paddedData.Dispose();
                    dataOwned = false;
                }
                // R17-05：错误结果同样走交接临界；销毁后静默终结批次
                if (!TryEnterHandoff())
                {
                    FinalizeBatchSilently(batchCtx);
                    return;
                }
                try
                {
                    _resultQueue.Enqueue(new ResultItem { Id = req.Id, Batch = batchCtx, IsError = true });
                }
                finally
                {
                    ExitHandoff();
                }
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
            // R17-04：所有 unsafe 入口统一前置校验——非负偏移、正长度、源界限。
            // 非法 manifest（负偏移/负长度）不得进入 unsafe 层。
            if (req.Offset < 0 || req.CompressedSize <= 0 ||
                (long)req.Offset + req.CompressedSize > sourceData.Length)
                throw new InvalidDataException(
                    $"[ResidentBytesStreamer] 非法读取范围：offset={req.Offset}, size={req.CompressedSize}, source={sourceData.Length} ({req.FilePath})");

            // 核心优化：使用 ArrayPool 替代 new byte[]，彻底消灭解压时的 GC Alloc 尖峰
            byte[] rentedBuffer = null;

            try
            {
                if (useLZ4)
                {
                    int srcBlocksX = AtlasDataLayout.Blocks(req.Width);
                    int srcBlocksY = AtlasDataLayout.Blocks(req.Height);
                    int uncompressedPaddedSize = AtlasDataLayout.SpriteBytes(req.Width, req.Height);

                    if (req.Width == containerSize && req.Height == containerSize)
                    {
                        // CO-05：unsafe 读取前边界校验
                        if ((long)req.Offset + req.CompressedSize > sourceData.Length)
                            throw new InvalidDataException(
                                $"[ResidentBytesStreamer] Out-of-range read: offset {req.Offset} + length {req.CompressedSize} > source {sourceData.Length}");
                        unsafe
                        {
                            byte* dstPtr = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);
                            fixed (byte* srcBase = sourceData)
                            {
                                byte* srcPtr = srcBase + req.Offset;
                                // CO-05：校验 LZ4 解码返回值
                                int decoded = K4os.Compression.LZ4.LZ4Codec.Decode(srcPtr, req.CompressedSize, dstPtr, totalBytes);
                                if (decoded != totalBytes)
                                    throw new InvalidDataException(
                                        $"[ResidentBytesStreamer] LZ4 decode failed: expected {totalBytes} bytes, got {decoded}");
                            }
                        }
                    }
                    else
                    {
                        // CO-05：unsafe 读取前边界校验
                        if ((long)req.Offset + req.CompressedSize > sourceData.Length)
                            throw new InvalidDataException(
                                $"[ResidentBytesStreamer] Out-of-range read: offset {req.Offset} + length {req.CompressedSize} > source {sourceData.Length}");
                        // 改用内存池租赁
                        rentedBuffer = ArrayPool<byte>.Shared.Rent(uncompressedPaddedSize);
                        unsafe
                        {
                            fixed (byte* srcBase = sourceData)
                            fixed (byte* decPtr = rentedBuffer)
                            {
                                byte* srcPtr = srcBase + req.Offset;
                                // CO-05：校验 LZ4 解码返回值
                                int decoded = K4os.Compression.LZ4.LZ4Codec.Decode(srcPtr, req.CompressedSize, decPtr, uncompressedPaddedSize);
                                if (decoded != uncompressedPaddedSize)
                                    throw new InvalidDataException(
                                        $"[ResidentBytesStreamer] LZ4 decode failed: expected {uncompressedPaddedSize} bytes, got {decoded}");
                            }

                            int srcRowBytes = srcBlocksX * BYTES_PER_BLOCK;
                            int dstRowBytes = AtlasDataLayout.Blocks(containerSize) * BYTES_PER_BLOCK;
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
                        // R17-04：raw 直拷前校验目标容量，防止非法长度写出 paddedData 边界
                        if (req.CompressedSize > totalBytes)
                            throw new InvalidDataException(
                                $"[ResidentBytesStreamer] raw 长度 {req.CompressedSize} 超过目标容量 {totalBytes} ({req.FilePath})");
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
                        int srcBlocksX = AtlasDataLayout.Blocks(req.Width);
                        int srcBlocksY = AtlasDataLayout.Blocks(req.Height);
                        int srcRowBytes = srcBlocksX * BYTES_PER_BLOCK;
                        int dstRowBytes = AtlasDataLayout.Blocks(containerSize) * BYTES_PER_BLOCK;

                        // R17-04：raw 逐行拷前校验源界限（声明尺寸所需字节不得超过条目长度）
                        if ((long)srcBlocksX * srcBlocksY * BYTES_PER_BLOCK > req.CompressedSize)
                            throw new InvalidDataException(
                                $"[ResidentBytesStreamer] raw 声明尺寸所需 {srcBlocksX * srcBlocksY * BYTES_PER_BLOCK} 字节超过条目长度 {req.CompressedSize} ({req.FilePath})");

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