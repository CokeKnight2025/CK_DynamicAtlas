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
using CK.DynamicAtlas.Runtime;

namespace CK.DynamicAtlas.Runtime.Streaming
{
    public class AsyncPaddedStreamer : MonoBehaviour
    {
        // --- 统计数据 ---
        public double LastBatchTotalTime { get; private set; } // 从发起请求到全部完成的总挂钟时间
        public double LastBatchMainThreadTime { get; private set; } // 主线程耗时 (Load+Apply+Copy)

        // --- 内部结构 ---
        public struct IORequest
        {
            public int Id;
            public string FilePath;
            public int Offset;
            public int CompressedSize;
            public int Width;
            public int Height;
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

        private FixedTexturePool _pool;
        //public Texture2D AtlasTexture; // 外部赋值

        // 耗时统计
        private Stopwatch _mainThreadSw = new Stopwatch();
        private Stopwatch _batchSw = new Stopwatch();
        private int _pendingCount = 0;
        private Action _onBatchComplete;
        private Action<int, Texture2D> _onTextureReady;

        // DXT5 / ASTC 4x4 常量
        private const int BLOCK_SIZE = 4; // 4x4 pixels
        private const int BYTES_PER_BLOCK = 16; // 128 bits

        public void Init()
        {
            var cfg = DynamicAtlasConfig.Default;
            _pool = new FixedTexturePool(cfg.GetPlatformTextureFormat(), cfg.poolSizes, cfg.poolCounts);

            Task.Run(IOThreadLoop);
        }

        private void OnDestroy()
        {
            _isRunning = false;
            _signal.Release();
            _pool?.Dispose();
            //if (AtlasTexture) Destroy(AtlasTexture);
        }

        // --- 外部调用：开始一批任务 ---
        public void ProcessBatch(List<IORequest> requests, Action onComplete)
        {
            ProcessBatch(requests, null, onComplete);
        }

        public void ProcessBatch(List<IORequest> requests, Action<int, Texture2D> onTextureReady, Action onComplete)
        {
            _pendingCount = requests.Count;
            _onBatchComplete = onComplete;
            _onTextureReady = onTextureReady; // Custom handler

            _mainThreadSw.Reset();
            _batchSw.Restart();

            foreach (var req in requests)
            {
                _requestQueue.Enqueue(req);
                _signal.Release();
            }
        }

        // --- 1. 后台 IO 线程 (Padding 核心) ---
        private async Task IOThreadLoop()
        {
            var cfg = DynamicAtlasConfig.Default;
            Dictionary<string, StreamingAssetStream> streams = new Dictionary<string, StreamingAssetStream>();

            // 动态复用 Buffer，初始化为 256KB 并根据需要自动扩容
            byte[] readBuffer = new byte[512 * 512];
            byte[] decompressBuffer = null;

            while (_isRunning)
            {
                await _signal.WaitAsync();
                if (_requestQueue.TryDequeue(out IORequest req))
                {
                    try
                    {
                        // 计算容器尺寸 (64, 128, 256, 512)
                        int maxSide = Mathf.Max(req.Width, req.Height);
                        int containerSize = Mathf.NextPowerOfTwo(maxSide);
                        if (containerSize < 64) containerSize = 64;

                        // 计算 NativeArray 总大小
                        int blocksAcross = containerSize / BLOCK_SIZE;
                        int blocksDown = containerSize / BLOCK_SIZE;
                        int totalBytes = blocksAcross * blocksDown * BYTES_PER_BLOCK;

                        // 申请内存 (ClearMemory 保证 Padding 区域为全黑/全透)
                        NativeArray<byte> paddedData = new NativeArray<byte>(totalBytes, Allocator.Persistent, NativeArrayOptions.ClearMemory);

                        // 获取流
                        if (!streams.ContainsKey(req.FilePath))
                        {
                            streams[req.FilePath] = new StreamingAssetStream(req.FilePath);
                        }
                        StreamingAssetStream sas = streams[req.FilePath];

                        // IO 读取
                        sas.Seek(req.Offset, SeekOrigin.Begin);

                        // 动态安全保证：如果配置或文件偏大，扩容读缓存
                        if (readBuffer.Length < req.CompressedSize)
                        {
                            readBuffer = new byte[Mathf.NextPowerOfTwo(req.CompressedSize)];
                        }

                        if (cfg.useLZ4Compression)
                        {
                            // 1. 先读入 LZ4 压缩密文
                            sas.Read(readBuffer, 0, req.CompressedSize);

                            int srcBlocksX = (req.Width + BLOCK_SIZE - 1) / BLOCK_SIZE;
                            int srcBlocksY = (req.Height + BLOCK_SIZE - 1) / BLOCK_SIZE;
                            int uncompressedPaddedSize = srcBlocksX * srcBlocksY * BYTES_PER_BLOCK;

                            // 2. 区分尺寸完美匹配和需要再次补齐的情况
                            if (req.Width == containerSize && req.Height == containerSize)
                            {
                                // 完美匹配：直接将数据用指针解压到 NativeArray 中，0内存搬运开销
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
                                // 需要二次补齐：解压到复用的托管解压缓存，再按行复制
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
                            // --- 原始未压缩路径保持完全不变 ---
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
                        Debug.LogError($"IO Error: {e}");
                    }
                }
            }
            foreach (var s in streams.Values) s.Dispose();
        }

        // --- 2. 主线程 Update (上传 & Copy) ---
        private void Update()
        {
            if (_resultQueue.IsEmpty) return;

            // 开始计时 (只统计主线程操作耗时)
            _mainThreadSw.Start();

            while (_resultQueue.TryDequeue(out IOResult res))
            {
                int cSize;
                Texture2D container = _pool.GetContainer(res.ContainerSize, out cSize);

                if (container != null)
                {
                    // Upload (CPU -> GPU)
                    container.LoadRawTextureData(res.Data);
                    container.Apply(false, false); // 保持不可读写=false以复用

                    // Callback to handle the texture (e.g. Copy to Atlas or Individual Texture)
                    if (_onTextureReady != null)
                    {
                        _onTextureReady(res.Id, container);
                    }
                    //else if (AtlasTexture != null)
                    //{
                    //    // Fallback to old behavior (Test only)
                    //     Graphics.CopyTexture(container, 0, 0, 0, 0, res.ImgWidth, res.ImgHeight, AtlasTexture, 0, 0, 0, 0);
                    //}

                    // 归还
                    _pool.ReturnContainer(container);
                }

                res.Data.Dispose();
                _pendingCount--;
            }

            _mainThreadSw.Stop();

            // 检查批次是否完成
            if (_pendingCount <= 0 && _onBatchComplete != null)
            {
                _batchSw.Stop();
                LastBatchTotalTime = _batchSw.Elapsed.TotalMilliseconds;
                LastBatchMainThreadTime = _mainThreadSw.Elapsed.TotalMilliseconds;

                var callback = _onBatchComplete;
                _onBatchComplete = null;
                callback.Invoke();
                //输出耗时
                Debug.Log($"Batch Complete! Total Time: {LastBatchTotalTime:F2} ms, Main Thread Time: {LastBatchMainThreadTime:F2} ms");
            }
        }
    }
}