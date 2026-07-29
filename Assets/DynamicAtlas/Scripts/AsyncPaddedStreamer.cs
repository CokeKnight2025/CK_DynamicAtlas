using CK.StreamingAssetStream;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CK.DynamicAtlas.Runtime
{
    public class AsyncPaddedStreamer : MonoBehaviour
    {
        public double LastBatchTotalTime { get; private set; }
        public double LastBatchMainThreadTime { get; private set; }

        public struct IORequest
        {
            public int Id;
            public string FilePath;
            public int Offset;
            public int CompressedSize;
            public int Width;
            public int Height;
            public long TotalFileSize;
        }

        public struct IOResult
        {
            public int Id;
            public int ImgWidth;
            public int ImgHeight;
            public int ContainerSize;
            public NativeArray<byte> Data;
        }

        private ConcurrentQueue<IORequest> _requestQueue = new ConcurrentQueue<IORequest>();
        private ConcurrentQueue<IOResult> _resultQueue = new ConcurrentQueue<IOResult>();
        private SemaphoreSlim _signal = new SemaphoreSlim(0);
        private volatile bool _isRunning = true;
        private volatile bool _ioThreadDied = false;
        private Task _ioTask;

        private Stopwatch _mainThreadSw = new Stopwatch();
        private Stopwatch _batchSw = new Stopwatch();
        private int _pendingCount = 0;
        private Action _onBatchComplete;
        private Action<int, int, NativeArray<byte>> _onDataReady;

        private int _blockSize;
        private int _bytesPerBlock;
        private int _minimumContainerSize;
        private int _initialReadBufferBytes;
        private int _maxReadBufferBytes;
        private int _resultDrainLimitPerFrame;
        private bool _useLZ4Compression;
        private bool _enableBatchLog;
        private NativeArrayOptions _nativeArrayOptions;

        public void Init(DynamicAtlasConfig cfg)
        {
            _blockSize = cfg.core.blockSize;
            _bytesPerBlock = cfg.core.bytesPerBlock;
            _minimumContainerSize = cfg.core.minimumContainerSize;
            _initialReadBufferBytes = cfg.streaming.initialReadBufferBytes;
            _maxReadBufferBytes = cfg.streaming.maxReadBufferBytes;
            _resultDrainLimitPerFrame = cfg.streaming.asyncResultDrainLimitPerFrame;
            _useLZ4Compression = cfg.streaming.useLZ4Compression;
            _enableBatchLog = cfg.debug.enableBatchLog;
            _nativeArrayOptions = cfg.memory.clearNativeMemoryOnAllocate ? NativeArrayOptions.ClearMemory : NativeArrayOptions.UninitializedMemory;
            _ioTask = Task.Run(IOThreadLoopGuarded);
        }

        private void OnDestroy()
        {
            _isRunning = false;
            // 释放足够信号量，确保线程能跳出 WaitAsync 并排空剩余队列
            try { _signal.Release(64); } catch (SemaphoreFullException) { }

            // 等待线程退出，避免 NativeArray 与文件流泄漏
            if (_ioTask != null)
            {
                if (!_ioTask.Wait(TimeSpan.FromSeconds(2)))
                {
                    Debug.LogWarning("[AsyncPaddedStreamer] IO thread did not exit within 2s during OnDestroy.");
                }
                _ioTask = null;
            }
            _signal.Dispose();
        }

        public void ProcessBatch(List<IORequest> requests, Action onComplete)
        {
            ProcessBatch(requests, null, onComplete);
        }

        public void ProcessBatch(List<IORequest> requests, Action<int, int, NativeArray<byte>> onDataReady, Action onComplete)
        {
            _pendingCount = requests.Count;
            _onBatchComplete = onComplete;
            _onDataReady = onDataReady;

            _mainThreadSw.Reset();
            _batchSw.Restart();

            foreach (var req in requests)
            {
                _requestQueue.Enqueue(req);
                _signal.Release();
            }
        }

        /// <summary>
        /// IO 线程守护包装：捕获任何未处理异常，防止线程静默死亡导致 _pendingCount 永不归零、批次永久悬挂。
        /// 线程死亡时会将所有排队中的请求以错误结果回吐，保证 Update 侧批次能正常完结。
        /// </summary>
        private async Task IOThreadLoopGuarded()
        {
            try
            {
                await IOThreadLoop();
            }
            catch (Exception fatal)
            {
                _ioThreadDied = true;
                Debug.LogError($"[AsyncPaddedStreamer] FATAL: IO thread died unexpectedly: {fatal}");

                // 回吐所有排队中的请求为错误结果，防止 _pendingCount 悬挂
                while (_requestQueue.TryDequeue(out var pending))
                {
                    _resultQueue.Enqueue(new IOResult
                    {
                        Id = pending.Id,
                        ContainerSize = 0,
                        Data = default
                    });
                }
            }
        }

        private async Task IOThreadLoop()
        {
            Dictionary<string, StreamingAssetStream> streams = new Dictionary<string, StreamingAssetStream>();

            byte[] readBuffer = new byte[Mathf.Max(1, _initialReadBufferBytes)];
            byte[] decompressBuffer = null;

            while (_isRunning)
            {
                await _signal.WaitAsync();
                if (!_isRunning) break; // OnDestroy 释放信号量后立即退出
                if (_requestQueue.TryDequeue(out IORequest req))
                {
                    try
                    {
                        int maxSide = Mathf.Max(req.Width, req.Height);
                        int containerSize = Mathf.NextPowerOfTwo(maxSide);
                        if (containerSize < _minimumContainerSize) containerSize = _minimumContainerSize;

                        int blocksAcross = containerSize / _blockSize;
                        int blocksDown = containerSize / _blockSize;
                        int totalBytes = blocksAcross * blocksDown * _bytesPerBlock;

                        NativeArray<byte> paddedData = new NativeArray<byte>(totalBytes, Allocator.Persistent, _nativeArrayOptions);

                        if (!streams.ContainsKey(req.FilePath))
                        {
                            streams[req.FilePath] = new StreamingAssetStream(req.FilePath);
                        }
                        StreamingAssetStream sas = streams[req.FilePath];

                        sas.Seek(req.Offset, SeekOrigin.Begin);

                        if (readBuffer.Length < req.CompressedSize)
                        {
                            int nextSize = Mathf.NextPowerOfTwo(req.CompressedSize);
                            if (_maxReadBufferBytes > 0) nextSize = Mathf.Min(nextSize, _maxReadBufferBytes);
                            readBuffer = new byte[Mathf.Max(req.CompressedSize, nextSize)];
                        }

                        if (_useLZ4Compression)
                        {
                            sas.Read(readBuffer, 0, req.CompressedSize);

                            int srcBlocksX = (req.Width + _blockSize - 1) / _blockSize;
                            int srcBlocksY = (req.Height + _blockSize - 1) / _blockSize;
                            int uncompressedPaddedSize = srcBlocksX * srcBlocksY * _bytesPerBlock;

                            if (req.Width == containerSize && req.Height == containerSize)
                            {
                                unsafe
                                {
                                    byte* dstPtr = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);
                                    fixed (byte* srcPtr = readBuffer)
                                    {
                                        K4os.Compression.LZ4.LZ4Codec.Decode(srcPtr, req.CompressedSize, dstPtr, totalBytes);
                                    }
                                }
                            }
                            else
                            {
                                if (decompressBuffer == null || decompressBuffer.Length < uncompressedPaddedSize)
                                {
                                    decompressBuffer = new byte[Mathf.NextPowerOfTwo(uncompressedPaddedSize)];
                                }

                                unsafe
                                {
                                    fixed (byte* srcPtr = readBuffer)
                                    fixed (byte* decPtr = decompressBuffer)
                                    {
                                        K4os.Compression.LZ4.LZ4Codec.Decode(srcPtr, req.CompressedSize, decPtr, uncompressedPaddedSize);
                                    }
                                }

                                int srcRowBytes = srcBlocksX * _bytesPerBlock;
                                int dstRowBytes = blocksAcross * _bytesPerBlock;

                                unsafe
                                {
                                    byte* dstBase = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);
                                    fixed (byte* srcBase = decompressBuffer)
                                    {
                                        for (int y = 0; y < srcBlocksY; y++)
                                        {
                                            byte* srcPtr = srcBase + (y * srcRowBytes);
                                            byte* dstPtr = dstBase + (y * dstRowBytes);
                                            UnsafeUtility.MemCpy(dstPtr, srcPtr, srcRowBytes);
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (req.Width == containerSize && req.Height == containerSize)
                            {
                                int actualRead = sas.Read(readBuffer, 0, req.CompressedSize);
                                NativeArray<byte>.Copy(readBuffer, 0, paddedData, 0, actualRead);
                            }
                            else
                            {
                                sas.Read(readBuffer, 0, req.CompressedSize);

                                int srcBlocksX = (req.Width + _blockSize - 1) / _blockSize;
                                int srcBlocksY = (req.Height + _blockSize - 1) / _blockSize;
                                int srcRowBytes = srcBlocksX * _bytesPerBlock;
                                int dstRowBytes = blocksAcross * _bytesPerBlock;

                                unsafe
                                {
                                    byte* dstBase = (byte*)NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(paddedData);
                                    fixed (byte* srcBase = readBuffer)
                                    {
                                        for (int y = 0; y < srcBlocksY; y++)
                                        {
                                            byte* srcPtr = srcBase + (y * srcRowBytes);
                                            byte* dstPtr = dstBase + (y * dstRowBytes);
                                            UnsafeUtility.MemCpy(dstPtr, srcPtr, srcRowBytes);
                                        }
                                    }
                                }
                            }
                        }

                        _resultQueue.Enqueue(new IOResult
                        {
                            Id = req.Id,
                            ImgWidth = req.Width,
                            ImgHeight = req.Height,
                            ContainerSize = containerSize,
                            Data = paddedData
                        });
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"[AsyncPaddedStreamer] IO Error on file {req.FilePath}: {e}");
                        _resultQueue.Enqueue(new IOResult
                        {
                            Id = req.Id,
                            ContainerSize = 0,
                            Data = default
                        });
                    }
                }
            }
            foreach (var s in streams.Values) s.Dispose();
        }

        private void Update()
        {
            if (_resultQueue.IsEmpty) return;

            // IO 线程死亡告警（仅记录一次）
            if (_ioThreadDied)
            {
                _ioThreadDied = false;
                Debug.LogError("[AsyncPaddedStreamer] IO thread is dead. All subsequent IO requests will fail immediately.");
            }

            _mainThreadSw.Start();

            int processedCount = 0;
            while ((_resultDrainLimitPerFrame <= 0 || processedCount < _resultDrainLimitPerFrame) && _resultQueue.TryDequeue(out IOResult res))
            {
                if (_onDataReady != null)
                {
                    _onDataReady(res.Id, res.ContainerSize, res.Data);
                }
                else
                {
                    if (res.Data.IsCreated) res.Data.Dispose();
                }

                _pendingCount--;
                processedCount++;
            }

            _mainThreadSw.Stop();

            if (_pendingCount <= 0 && _onBatchComplete != null)
            {
                _batchSw.Stop();
                LastBatchTotalTime = _batchSw.Elapsed.TotalMilliseconds;
                LastBatchMainThreadTime = _mainThreadSw.Elapsed.TotalMilliseconds;

                var callback = _onBatchComplete;
                _onBatchComplete = null;
                callback.Invoke();

                if (_enableBatchLog)
                {
                    Debug.Log($"Batch Complete! Total Time: {LastBatchTotalTime:F2} ms, Main Thread Time: {LastBatchMainThreadTime:F2} ms");
                }
            }
        }
    }
}