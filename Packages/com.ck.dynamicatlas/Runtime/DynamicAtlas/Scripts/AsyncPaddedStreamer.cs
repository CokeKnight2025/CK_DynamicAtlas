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
using CK.SAS;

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
        private bool _isRunning = true;

        private Stopwatch _mainThreadSw = new Stopwatch();
        private Stopwatch _batchSw = new Stopwatch();
        private int _pendingCount = 0;
        private Action _onBatchComplete;
        private Action<int, int, NativeArray<byte>> _onDataReady;

        private const int BLOCK_SIZE = 4;
        private const int BYTES_PER_BLOCK = 16;

        public void Init(DynamicAtlasConfig cfg)
        {
            Task.Run(IOThreadLoop);
        }

        private void OnDestroy()
        {
            _isRunning = false;
            _signal.Release();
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

        private async Task IOThreadLoop()
        {
            var cfg = DynamicAtlasConfig.Default;
            Dictionary<string, StreamingAssetStream> streams = new Dictionary<string, StreamingAssetStream>();

            byte[] readBuffer = new byte[cfg.ioReadBufferSize];
            byte[] decompressBuffer = null;

            while (_isRunning)
            {
                await _signal.WaitAsync();
                if (_requestQueue.TryDequeue(out IORequest req))
                {
                    try
                    {
                        int maxSide = Mathf.Max(req.Width, req.Height);
                        int containerSize = Mathf.NextPowerOfTwo(maxSide);
                        if (containerSize < cfg.minContainerSize) containerSize = cfg.minContainerSize;

                        int blocksAcross = containerSize / BLOCK_SIZE;
                        int blocksDown = containerSize / BLOCK_SIZE;
                        int totalBytes = blocksAcross * blocksDown * BYTES_PER_BLOCK;

                        NativeArray<byte> paddedData = new NativeArray<byte>(totalBytes, Allocator.Persistent, NativeArrayOptions.ClearMemory);

                        if (!streams.ContainsKey(req.FilePath))
                        {
                            streams[req.FilePath] = new StreamingAssetStream(req.FilePath);
                        }
                        StreamingAssetStream sas = streams[req.FilePath];

                        sas.Seek(req.Offset, SeekOrigin.Begin);

                        if (readBuffer.Length < req.CompressedSize)
                        {
                            readBuffer = new byte[Mathf.NextPowerOfTwo(req.CompressedSize)];
                        }

                        if (cfg.useLZ4Compression)
                        {
                            sas.Read(readBuffer, 0, req.CompressedSize);

                            int srcBlocksX = (req.Width + BLOCK_SIZE - 1) / BLOCK_SIZE;
                            int srcBlocksY = (req.Height + BLOCK_SIZE - 1) / BLOCK_SIZE;
                            int uncompressedPaddedSize = srcBlocksX * srcBlocksY * BYTES_PER_BLOCK;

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

                                int srcRowBytes = srcBlocksX * BYTES_PER_BLOCK;
                                int dstRowBytes = blocksAcross * BYTES_PER_BLOCK;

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

                                int srcBlocksX = (req.Width + BLOCK_SIZE - 1) / BLOCK_SIZE;
                                int srcBlocksY = (req.Height + BLOCK_SIZE - 1) / BLOCK_SIZE;
                                int srcRowBytes = srcBlocksX * BYTES_PER_BLOCK;
                                int dstRowBytes = blocksAcross * BYTES_PER_BLOCK;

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

            _mainThreadSw.Start();

            while (_resultQueue.TryDequeue(out IOResult res))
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

                Debug.Log($"Batch Complete! Total Time: {LastBatchTotalTime:F2} ms, Main Thread Time: {LastBatchMainThreadTime:F2} ms");
            }
        }
    }
}