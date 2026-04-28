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
public class FixedTexturePool
{
    // 定义容器的规格 (必须是2的幂次方，对应 ASTC/DXT 的 Block 对齐)
    private readonly int[] _sizes = { 64, 128, 256, 512 };

    // 每个尺寸预分配的数量
    // 64x64: 小图标，给多点 (30个)
    // 512x512: 大图，给少点 (5个)
    private readonly int[] _counts = { 30, 20, 10, 5 };

    // 核心存储结构：Key = 尺寸, Value = 纹理队列
    private Dictionary<int, Queue<Texture2D>> _pool = new Dictionary<int, Queue<Texture2D>>();
    private TextureFormat _format;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="format">纹理格式，必须与你的资源文件格式一致 (如 DXT5 或 ASTC_4x4)</param>
    public FixedTexturePool(TextureFormat format)
    {
        _format = format;

        // 初始化字典
        foreach (int size in _sizes)
        {
            _pool[size] = new Queue<Texture2D>();
        }

        Initialize();
    }

    private void Initialize()
    {
        for (int i = 0; i < _sizes.Length; i++)
        {
            int size = _sizes[i];
            int count = _counts[i];

            for (int j = 0; j < count; j++)
            {
                // 创建纹理
                // mipChain: false (UI通常不需要mipmap)
                // linear: false (通常 UI 是 sRGB，根据你项目设置调整)
                var tex = new Texture2D(size, size, _format, false);
                tex.name = $"Pool_{size}_{j}";
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                // 预先 Apply 防止刚创建时不可读的警告，同时保留 CPU 可写 (makeNoLongerReadable=false)
                tex.Apply(false, false);

                _pool[size].Enqueue(tex);
            }
        }
    }

    /// <summary>
    /// 获取一个能装下指定尺寸的容器
    /// </summary>
    /// <param name="requiredSize">需要的尺寸 (会自动向上匹配到 64/128/256/512)</param>
    /// <param name="actualSize">返回容器的实际物理尺寸</param>
    /// <returns></returns>
    public Texture2D GetContainer(int requiredSize, out int actualSize)
    {
        // 1. 找到合适的尺寸桶
        actualSize = 0;
        foreach (int s in _sizes)
        {
            if (s >= requiredSize)
            {
                actualSize = s;
                break;
            }
        }

        // 如果需要的尺寸超过了 512，这里直接返回 null 或者你需要扩充 _sizes 数组
        if (actualSize == 0)
        {
            Debug.LogError($"[FixedTexturePool] Requested size {requiredSize} is too large for the pool!");
            return null;
        }

        // 2. 从队列取
        if (_pool.TryGetValue(actualSize, out var queue) && queue.Count > 0)
        {
            return queue.Dequeue();
        }

        // 3. 兜底策略：如果池子空了，临时创建一个 (会有 GC 和 显存分配，应尽量避免)
        Debug.LogWarning($"[FixedTexturePool] Pool exhausted for size {actualSize}, creating temp texture.");
        return new Texture2D(actualSize, actualSize, _format, false);
    }

    /// <summary>
    /// 归还容器
    /// </summary>
    public void ReturnContainer(Texture2D tex)
    {
        if (tex == null) return;

        int size = tex.width;

        // 只有符合池子规格的才回收，临时创建的直接销毁
        if (_pool.ContainsKey(size))
        {
            _pool[size].Enqueue(tex);
        }
        else
        {
            UnityEngine.Object.Destroy(tex);
        }
    }

    /// <summary>
    /// 销毁池子 (场景切换或退出时调用)
    /// </summary>
    public void Dispose()
    {
        foreach (var queue in _pool.Values)
        {
            while (queue.Count > 0)
            {
                UnityEngine.Object.Destroy(queue.Dequeue());
            }
        }
        _pool.Clear();
    }
}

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

    // DXT5 / ASTC 4x4 常量
    private const int BLOCK_SIZE = 4; // 4x4 pixels
    private const int BYTES_PER_BLOCK = 16; // 128 bits

    public void Init()
    {
        // 初始化 2048x2048 的目标图集
        //AtlasTexture = new Texture2D(2048, 2048, TextureFormat.DXT5, false);

        //添加对Android和iOS的ASTC4*4
#if UNITY_STANDALONE
        _pool = new FixedTexturePool(TextureFormat.DXT5);
#elif UNITY_ANDROID || UNITY_IOS
        _pool = new FixedTexturePool(TextureFormat.ASTC_4x4);
#endif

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

    private Action<int, Texture2D> _onTextureReady;

    // --- 1. 后台 IO 线程 (Padding 核心) ---
    private async Task IOThreadLoop()
    {
        Dictionary<string, StreamingAssetStream> streams = new Dictionary<string, StreamingAssetStream>();
        // 复用读取 Buffer (最大 512x512 DXT5 = 256KB)
        byte[] readBuffer = new byte[512 * 512];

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
                        //streams[req.FilePath] = new FileStream(req.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.RandomAccess);
                        streams[req.FilePath] = new StreamingAssetStream(req.FilePath);
                    }
                    StreamingAssetStream sas = streams[req.FilePath];

                    // IO 读取
                    sas.Seek(req.Offset, SeekOrigin.Begin);

                    // 核心优化：如果尺寸完美匹配，无需 Padding 循环
                    if (req.Width == containerSize && req.Height == containerSize)
                    {
                        int actualRead = sas.Read(readBuffer, 0, req.CompressedSize);
                        NativeArray<byte>.Copy(readBuffer, 0, paddedData, 0, actualRead);
                    }
                    else
                    {
                        // 需要 Padding：先读入 Buffer
                        sas.Read(readBuffer, 0, req.CompressedSize);

                        // 执行行对齐拷贝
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
                //    // Fallback to old behavior (Test only)
                //     Graphics.CopyTexture(container, 0, 0, 0, 0, res.ImgWidth, res.ImgHeight, AtlasTexture, 0, 0, 0, 0);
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

