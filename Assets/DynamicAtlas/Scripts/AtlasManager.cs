using CK.DynamicAtlas.Runtime.Streaming;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering; // 引入 CommandBuffer

namespace CK.DynamicAtlas.Runtime
{
    [RequireComponent(typeof(AtlasPacker))]
    [RequireComponent(typeof(AsyncPaddedStreamer))]
    public class AtlasManager : MonoBehaviour
    {
        private IDynamicAtlasHandler _handler;
        /// <summary>
        /// 数据加载/重排/释放的回调处理器。只能赋值一次，防止外部意外替换导致事件丢失。
        /// </summary>
        public IDynamicAtlasHandler Handler
        {
            get => _handler;
            set
            {
                if (_handler != null && _handler != value)
                {
                    Debug.LogWarning("[AtlasManager] Handler is already assigned. Ignoring duplicate assignment. " +
                        "If you need to replace the handler, call FreeAll() first.");
                    return;
                }
                _handler = value;
            }
        }
        public AsyncPaddedStreamer PaddedStreamer { get; private set; }
        public ResidentBytesStreamer ResidentStreamer { get; private set; }

        public bool HasHitHighWatermark => _hasHitHighWatermark;
        public bool HasHitLowWatermark => _hasHitLowWatermark;
        public bool IsRepacking => (_atlasPacker != null && _atlasPacker.IsRepacking) || _isRescueRepacking;
        public float HighWatermark { get => _highWatermark; set => _highWatermark = Mathf.Clamp01(value); }
        public float LowWatermark { get => _lowWatermark; set => _lowWatermark = Mathf.Clamp01(value); }

        private AtlasDataLoader _dataLoader;
        private AtlasStateDatabase _database = new AtlasStateDatabase();

        private Texture2D _runtimeAtlas;
        /// <summary>
        /// 全局运行时图集纹理。只读访问，防止外部意外替换或置空。
        /// </summary>
        public Texture2D RuntimeAtlas => _runtimeAtlas;
        private AtlasPacker _atlasPacker;
        private int _atlasSize; private int _blockPadding; private TextureFormat _textureFormat;

        private struct AtlasIoContextPending { public AtlasLoadContext ctx; public AssemblyTask task; }
        private List<AtlasIoContextPending> _pendingIoRequests = new List<AtlasIoContextPending>();

        private bool _isIoCollecting = false;
        private bool _packingIo = false;
        private bool _needResort = false;

        private bool _isRescueRepacking = false;
        private Queue<AssemblyTask> _rescueQueue = new Queue<AssemblyTask>();
        private Queue<AssemblyTask> _deferredAssembliesDuringRepack = new Queue<AssemblyTask>();
        private HashSet<AssemblyTask> _deferredSet = new HashSet<AssemblyTask>(); // 判重，替代 Queue.Contains 的 O(n) 扫描
        private Queue<Action> _pendingLoadsDuringRepack = new Queue<Action>();

        private int _maxConcurrentLoadTasks;
        private Queue<AtlasKey> _loadTaskQueue = new Queue<AtlasKey>();

        private float _highWatermark;
        private float _lowWatermark;
        private int _asyncRepackProcessPerFrame;

        private bool _hasHitHighWatermark = false;
        private bool _hasHitLowWatermark = false;

        // 装配路径 CommandBuffer 累积：消除逐张 Graphics.CopyTexture 的 API 调用开销
        private CommandBuffer _assemblyCopyBuffer;
        private int _assemblyCopyCount;

        private int _maxBatchCount = 50;
        private long _maxBatchSize = 1024 * 1024;
        private float _watermarkMonitorInterval = 1.0f;
        private List<Action<bool>> _callbackBuffer = new List<Action<bool>>(16);
        private List<AtlasLoadContext> _currentIoSubBatch = new List<AtlasLoadContext>(64);

        // =========================================================================
        // [模块]: 初始化与生命周期
        // =========================================================================

        public void Init(DynamicAtlasConfig cfg)
        {
            // 配置一致性校验：纹理格式与块压缩参数不匹配时立即报错，防止静默数据损坏
            cfg.ValidateBlockCompressionConfig();

            _atlasSize = cfg.core.atlasSize; _blockPadding = cfg.core.paddingPixels / 4; _textureFormat = cfg.GetPlatformTextureFormat();
            _maxBatchCount = cfg.loadQueue.maxIoBatchCount; _maxBatchSize = cfg.loadQueue.maxIoBatchBytes; _watermarkMonitorInterval = cfg.repack.watermarkCheckIntervalSeconds;
            _maxConcurrentLoadTasks = cfg.loadQueue.maxConcurrentLoadTasks;
            _highWatermark = cfg.repack.highWatermark; _lowWatermark = cfg.repack.lowWatermark; _asyncRepackProcessPerFrame = cfg.repack.asyncProcessPerFrame;

            if (_runtimeAtlas == null)
            {
                _runtimeAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false) { name = $"GlobalRuntimeAtlas_{GetInstanceID()}" };
                _runtimeAtlas.Apply(false, cfg.memory.makeRuntimeAtlasNoLongerReadable);
            }

#if UNITY_EDITOR
            if (cfg.debug.enableDebugCanvas)
            {
                AtlasDebugCanvas.Create(_runtimeAtlas, _atlasSize);
            }
#endif

            _atlasPacker = GetComponent<AtlasPacker>();
            if (_atlasPacker == null) _atlasPacker = gameObject.AddComponent<AtlasPacker>();
            _atlasPacker.Init(_atlasSize, cfg.packing);

            PaddedStreamer = GetComponent<AsyncPaddedStreamer>() ?? gameObject.AddComponent<AsyncPaddedStreamer>();
            PaddedStreamer.Init(cfg);
            ResidentStreamer = GetComponent<ResidentBytesStreamer>() ?? gameObject.AddComponent<ResidentBytesStreamer>();
            ResidentStreamer.Init(cfg);

            _dataLoader = new AtlasDataLoader(cfg, PaddedStreamer, ResidentStreamer);

            StartCoroutine(Co_ProcessIoBatch());
            StartCoroutine(Co_WatermarkMonitor());
            StartCoroutine(Co_ProcessLoadQueue());
        }

        private IEnumerator Co_WatermarkMonitor()
        {
            var wait = new WaitForSeconds(_watermarkMonitorInterval);
            while (true)
            {
                yield return wait;
                CheckLowWatermark();

                // 水位触发且 IO 稳定时启动异步重整
                if (_hasHitLowWatermark && !_packingIo && !_atlasPacker.IsRepacking && !_isRescueRepacking)
                {
                    TriggerAsyncRepack();
                }
            }
        }

        // =========================================================================
        // [模块]: 区域加载与管线装配
        // =========================================================================

        public void EnsureRegionLoaded(string atlasName, string spriteName, Action<bool> onComplete)
        {
            if (IsRepacking)
            {
                _pendingLoadsDuringRepack.Enqueue(() => EnsureRegionLoaded(atlasName, spriteName, onComplete));
                return;
            }

            var key = new AtlasKey(atlasName, spriteName);

            if (!_database.TryGetRecord(key, out var record))
            {
                record = new AtlasRegionRecord { AtlasName = atlasName, SpriteName = spriteName, State = RegionLoadState.Loading };
                _database.AddRecord(key, record);
                _loadTaskQueue.Enqueue(key);
            }

            if (record.State == RegionLoadState.Loaded) onComplete?.Invoke(true);
            else if (record.State == RegionLoadState.Failed) onComplete?.Invoke(false);
            else record.PendingCallbacks.Add(onComplete);
        }

        /// <summary>
        /// 加载队列协程。
        /// 【设计意图】低水位（_hasHitLowWatermark）期间完全暂停新加载，最长持续 watermarkCheckIntervalSeconds（默认 1s），
        /// 目的是让 IO 与 Packer 进入稳定状态后再触发异步 Repack，避免 Repack 期间数据竞争。
        /// 代价：滚动列表场景下用户可能感知到最长 1s 的加载停顿。
        /// 【已知权衡】若未来需要优化，可考虑：(a) 低水位期间仍放行高优先级请求；(b) 将 monitor 间隔与加载暂停解耦。
        /// 任何改动必须重新验证 Test 8/9（异步 Repack 与边界中断）的行为。
        /// </summary>
        private IEnumerator Co_ProcessLoadQueue()
        {
            List<LoadSortItem> batchToProcess = new List<LoadSortItem>(_maxConcurrentLoadTasks);

            while (true)
            {
                if (IsRepacking) { yield return null; continue; }
                if (_hasHitLowWatermark) { yield return null; continue; }

                batchToProcess.Clear();

                while (_loadTaskQueue.Count > 0 && batchToProcess.Count < _maxConcurrentLoadTasks)
                {
                    var key = _loadTaskQueue.Dequeue();
                    if (_database.TryGetRecord(key, out var record))
                    {
                        if (_dataLoader.GetSpriteInfo(key.AtlasName, key.SpriteName, out var info))
                        {
                            int w = info.Width; int h = info.Height;
                            batchToProcess.Add(new LoadSortItem
                            {
                                Key = key,
                                Width = w,
                                Height = h,
                                MaxSide = Mathf.Max(w, h),
                                Area = w * h,
                                Diff = Mathf.Abs(w - h)
                            });
                        }
                        else
                        {
                            FailRecord(record);
                            _database.RemoveRecord(key);
                        }
                    }
                }

                if (batchToProcess.Count > 0)
                {
                    batchToProcess.Sort(); // 利用 IComparable 进行零 GC 排序
                    for (int i = 0; i < batchToProcess.Count; i++)
                    {
                        var item = batchToProcess[i];
                        LaunchParallelLoadAndPack(item.Key, item.Width, item.Height);
                    }
                }

                yield return null;
            }
        }

        private void LaunchParallelLoadAndPack(AtlasKey key, int width, int height)
        {
            int blockW = (width + 3) / 4; int blockH = (height + 3) / 4;
            int allocW = blockW + _blockPadding * 2; int allocH = blockH + _blockPadding * 2;

            var task = new AssemblyTask
            {
                AtlasName = key.AtlasName,
                SpriteName = key.SpriteName,
                PixelWidth = width,
                PixelHeight = height,
                AllocW = allocW,
                AllocH = allocH,
                AssemblyCheckCallback = CheckAssemblyPoint // 直接挂载回调，消除闭包
            };
            _database.AddTask(key, task);

            var ioContext = new AtlasLoadContext
            {
                atlasName = key.AtlasName,
                spriteName = key.SpriteName,
                Width = width,
                Height = height,
                callBack = (container) => OnIoLoadedCallback(task, container)
            };
            _pendingIoRequests.Add(new AtlasIoContextPending { ctx = ioContext, task = task });
            _needResort = true;

            // 提交接口请求给 Packer
            _atlasPacker.RequestPack(task);
        }

        private void OnIoLoadedCallback(AssemblyTask task, Texture2D container)
        {
            if (task.IsCancelled || task.IsFailed)
            {
                if (container != null) _dataLoader.UnloadContainer(container);
                return;
            }
            if (container == null)
            {
                HandleTaskFailed(task, "IO streaming returned null texture."); return;
            }

            task.IsIoReady = true;
            task.LoadedContainer = container;
            CheckAssemblyPoint(task);
        }

        private void CheckAssemblyPoint(AssemblyTask task)
        {
            if (!task.IsBothReady)
            {
                if (task.IsPackReady && !task.PackSuccess)
                {
                    _rescueQueue.Enqueue(task);
                    if (!_isRescueRepacking)
                    {
                        Debug.LogWarning($"[AtlasManager] Space exhausted. Enqueuing task {task.SpriteName} and starting Global Rescue Flow.");
                        _isRescueRepacking = true;
                        StartCoroutine(Co_RescueRepackFlow());
                    }
                }
                return;
            }

            if (IsRepacking)
            {
                if (_deferredSet.Add(task)) _deferredAssembliesDuringRepack.Enqueue(task);
            }
            else
            {
                _database.RemoveTask(new AtlasKey(task.AtlasName, task.SpriteName));
                ProcessFinalAssembly(task);
            }
        }

        private void ProcessFinalAssembly(AssemblyTask task)
        {
            var key = new AtlasKey(task.AtlasName, task.SpriteName);

            if (!_database.TryGetRecord(key, out var record))
            {
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                if (task.LoadedContainer != null) _dataLoader.UnloadContainer(task.LoadedContainer);
                return;
            }

            record.PixelWidth = task.PixelWidth; record.PixelHeight = task.PixelHeight;
            record.AllocW = task.AllocW; record.AllocH = task.AllocH;
            record.AllocId = task.AllocId; record.AllocX = task.AllocX; record.AllocY = task.AllocY;

            int copyX = task.AllocX * 4; int copyY = task.AllocY * 4;
            int pixelX = (task.AllocX + _blockPadding) * 4; int pixelY = (task.AllocY + _blockPadding) * 4;

            // 累积到 CommandBuffer，在 LateUpdate 统一提交，避免逐张 API 调用
            if (_assemblyCopyBuffer == null)
            {
                _assemblyCopyBuffer = new CommandBuffer { name = "AtlasAssemblyCopy" };
            }
            _assemblyCopyBuffer.CopyTexture(task.LoadedContainer, 0, 0, 0, 0, task.AllocW * 4, task.AllocH * 4, _runtimeAtlas, 0, 0, copyX, copyY);
            _assemblyCopyCount++;

            _dataLoader.UnloadContainer(task.LoadedContainer);

            record.State = RegionLoadState.Loaded;
            _database.LinkSpriteToAtlas(task.AtlasName, task.SpriteName);
            CheckHighWatermark();

            CopyAndClearCallbacks(record);

            try
            {
                Rect rect = new Rect(pixelX, pixelY, task.PixelWidth, task.PixelHeight);
                Handler?.OnDataLoaded(task.AtlasName, task.SpriteName, _runtimeAtlas, rect);
            }
            catch (Exception e) { Debug.LogError($"[AtlasManager] Handler Exception: {e}"); }

            for (int i = 0; i < _callbackBuffer.Count; i++) _callbackBuffer[i]?.Invoke(true);
            _callbackBuffer.Clear();
        }

        private void HandleTaskFailed(AssemblyTask task, string reason)
        {
            if (task.IsFailed) return;
            task.IsFailed = true;

            var key = new AtlasKey(task.AtlasName, task.SpriteName);
            _database.RemoveTask(key);

            if (task.PackSuccess)
            {
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                task.PackSuccess = false;
            }

            if (task.LoadedContainer != null)
            {
                _dataLoader.UnloadContainer(task.LoadedContainer);
                task.LoadedContainer = null;
            }

            if (_database.TryGetRecord(key, out var record)) FailRecord(record);
        }

        private void FailRecord(AtlasRegionRecord record)
        {
            record.State = RegionLoadState.Failed;
            CopyAndClearCallbacks(record);
            for (int i = 0; i < _callbackBuffer.Count; i++) _callbackBuffer[i]?.Invoke(false);
            _callbackBuffer.Clear();
        }

        private void CopyAndClearCallbacks(AtlasRegionRecord record)
        {
            _callbackBuffer.Clear();
            foreach (var cb in record.PendingCallbacks) _callbackBuffer.Add(cb);
            record.PendingCallbacks.Clear();
        }

        // =========================================================================
        // [模块]: IO 批处理控制
        // =========================================================================

        private IEnumerator Co_ProcessIoBatch()
        {
            while (true)
            {
                if (IsRepacking || _pendingIoRequests.Count == 0) { yield return null; continue; }

                _packingIo = true;
                if (_needResort)
                {
                    _needResort = false;
                    _pendingIoRequests.Sort((a, b) => {
                        int c = string.CompareOrdinal(a.ctx.atlasName, b.ctx.atlasName);
                        return c != 0 ? c : string.CompareOrdinal(a.ctx.spriteName, b.ctx.spriteName);
                    });
                }

                _currentIoSubBatch.Clear();
                int currentCount = 0; long currentSize = 0;

                // 用头指针遍历替代 RemoveAt(0)，消除 O(n) 元素搬移
                int head = 0;
                while (head < _pendingIoRequests.Count)
                {
                    var pendingObj = _pendingIoRequests[head];
                    head++;
                    if (pendingObj.task.IsFailed || pendingObj.task.IsCancelled)
                    {
                        continue;
                    }

                    _currentIoSubBatch.Add(pendingObj.ctx);
                    currentCount++;

                    long itemSize = 0;
                    if (_dataLoader.GetSpriteInfo(pendingObj.ctx.atlasName, pendingObj.ctx.spriteName, out var info)) itemSize = info.Length;

                    currentSize += itemSize;

                    if (currentCount >= _maxBatchCount || currentSize >= _maxBatchSize)
                    {
                        DispatchIoBatch(_currentIoSubBatch);
                        currentCount = 0; currentSize = 0;
                        while (_isIoCollecting) yield return null;
                        _currentIoSubBatch.Clear();
                    }
                }

                // 批次处理完毕后统一清空已消费部分
                _pendingIoRequests.RemoveRange(0, head);

                if (_currentIoSubBatch.Count > 0)
                {
                    DispatchIoBatch(_currentIoSubBatch);
                    while (_isIoCollecting) yield return null;
                    _currentIoSubBatch.Clear();
                }

                if (_pendingIoRequests.Count == 0) _packingIo = false;
            }
        }

        private void DispatchIoBatch(List<AtlasLoadContext> batch)
        {
            _isIoCollecting = true;
            _dataLoader.Load(batch, () =>
            {
                foreach (var ctx in batch)
                {
                    var key = new AtlasKey(ctx.atlasName, ctx.spriteName);
                    if (_database.TryGetTask(key, out var task) && !task.IsIoReady && !task.IsFailed && !task.IsCancelled)
                    {
                        HandleTaskFailed(task, "IO Batch finalized without setting Ready flag.");
                    }
                }
                _isIoCollecting = false;
            });
        }

        // =========================================================================
        // [模块]: 卸载与内存回收
        // =========================================================================

        public void UnloadRegion(string atlasName, string spriteName)
        {
            var key = new AtlasKey(atlasName, spriteName);
            if (_database.TryGetRecord(key, out var record))
            {
                if (_database.TryGetTask(key, out var task))
                {
                    task.IsCancelled = true;
                    _database.RemoveTask(key);

                    if (task.IsPackReady && task.PackSuccess)
                    {
                        _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                        task.PackSuccess = false;
                    }

                    if (task.IsIoReady && task.LoadedContainer != null)
                    {
                        _dataLoader.UnloadContainer(task.LoadedContainer);
                        task.LoadedContainer = null;
                    }
                }

                if (record.State == RegionLoadState.Loaded)
                {
                    FreeRegionData(record, key);
                }
                else
                {
                    record.PendingCallbacks.Clear();
                    _database.RemoveRecord(key);
                }
            }
        }

        private void FreeRegionData(AtlasRegionRecord record, AtlasKey key)
        {
            try { Handler?.OnDataReleased(record.AtlasName, record.SpriteName); }
            catch (Exception e) { Debug.LogError($"[AtlasManager] OnDataReleased Exception: {e}"); }

            _atlasPacker.Free(record.AllocId, record.AllocW, record.AllocH);
            _database.RemoveRecord(key);
            _database.UnlinkSprite(record.AtlasName, record.SpriteName);

            CheckLowWatermark();
        }

        // =========================================================================
        // [模块]: 图集重整管线 (Repack Pipeline) & CommandBuffer GPU 提交
        // =========================================================================

        private void CheckHighWatermark() { if (_atlasPacker.GetEstimatedUsage() >= _highWatermark) _hasHitHighWatermark = true; }
        private void CheckLowWatermark()
        {
            if (!_hasHitHighWatermark || _atlasPacker.IsRepacking) return;
            if (_atlasPacker.GetActualUsagePercentage() <= _lowWatermark) _hasHitLowWatermark = true;
        }

        private void TriggerAsyncRepack()
        {
            _hasHitHighWatermark = false; _hasHitLowWatermark = false;
            StartCoroutine(Co_RepackAsync());
        }

        private IEnumerator Co_RescueRepackFlow()
        {
            yield return StartCoroutine(Co_RepackAsync());
            _isRescueRepacking = false;

            while (_rescueQueue.Count > 0)
            {
                var task = _rescueQueue.Dequeue();
                if (task.IsCancelled || task.IsFailed) continue;

                _atlasPacker.RequestPack(task);
            }
        }

        public void RepackImmediate()
        {
            if (_atlasPacker.IsRepacking) return;
            _atlasPacker.SetRepackState(true);
            long startTime = System.Diagnostics.Stopwatch.GetTimestamp();

            var repackElements = new List<RepackItemInfo>();
            _database.FillRepackElements(repackElements, _deferredAssembliesDuringRepack); // 无 LINQ、无 GC 拉取

            RepackPlan plan = _atlasPacker.PrepareRepackPlan(repackElements);
            if (!plan.IsValid)
            {
                _atlasPacker.AbortRepack();
                _atlasPacker.SetRepackState(false);
                return;
            }

            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false) { name = $"GlobalRuntimeAtlas_{GetInstanceID()}_{Time.frameCount}" };
            newAtlas.Apply(false, true);

            try
            {
                // [优化]: 立即执行使用 CommandBuffer 以优化 CPU 端耗时和图形驱动同步
                CommandBuffer cb = new CommandBuffer { name = "AtlasImmediateRepackCopy" };
                for (int i = 0; i < plan.Allocations.Count; i++) AddCopyCommandToBuffer(cb, plan.Allocations[i], newAtlas);
                Graphics.ExecuteCommandBuffer(cb);
                cb.Release();

                _atlasPacker.CommitRepack();
                SwapAndNotify(newAtlas, plan.Allocations);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AtlasManager] Repack exception: {ex}\nExecuting Safe Rollback.");
                _atlasPacker.AbortRepack();
                if (newAtlas != null) Destroy(newAtlas);
            }
            finally
            {
                _atlasPacker.SetRepackState(false);
                FlushDeferredAssemblies();
                FlushPendingLoads();
                long elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - startTime) / 10000;
                Debug.Log($"[AtlasManager] Immediate Repack Complete in {elapsedMs}ms.");
            }
        }

        private IEnumerator Co_RepackAsync()
        {
            while (_isIoCollecting) yield return null;
            _atlasPacker.SetRepackState(true);

            var repackElements = new List<RepackItemInfo>();
            _database.FillRepackElements(repackElements, _deferredAssembliesDuringRepack);

            RepackPlan plan = _atlasPacker.PrepareRepackPlan(repackElements);
            if (!plan.IsValid)
            {
                _atlasPacker.AbortRepack();
                _atlasPacker.SetRepackState(false);
                yield break;
            }

            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false) { name = $"GlobalRuntimeAtlas_{GetInstanceID()}_{Time.frameCount}" };
            newAtlas.Apply(false, true);

            bool executionSuccess = true;
            Exception caughtException = null;

            CommandBuffer cb = new CommandBuffer { name = "AtlasAsyncRepackCopy" };
            int processedCount = 0;

            // 1. 遍历组装与分帧提交
            for (int i = 0; i < plan.Allocations.Count; i++)
            {
                try
                {
                    AddCopyCommandToBuffer(cb, plan.Allocations[i], newAtlas);

                    if (++processedCount >= _asyncRepackProcessPerFrame)
                    {
                        Graphics.ExecuteCommandBuffer(cb);
                        cb.Clear(); // 清理当前缓冲，留待下帧
                    }
                }
                catch (Exception ex)
                {
                    caughtException = ex;
                    break; // 发生异常，立即跳出循环，不要再 yield 了
                }

                // 【核心修复】：将 yield 移出 try-catch 块
                // 如果缓冲刚好被清理，说明这一帧的任务做完了，需要让出 CPU
                if (caughtException == null && processedCount >= _asyncRepackProcessPerFrame)
                {
                    processedCount = 0; // 重置计数器
                    yield return null;
                }
            }

            // 2. 循环结束后，如果没有发生异常，提交剩余指令并替换图集
            if (caughtException == null)
            {
                try
                {
                    if (processedCount > 0) Graphics.ExecuteCommandBuffer(cb);

                    _atlasPacker.CommitRepack();
                    SwapAndNotify(newAtlas, plan.Allocations);
                }
                catch (Exception ex)
                {
                    caughtException = ex;
                }
            }

            // 释放 CommandBuffer 内存
            cb.Release();

            // 3. 统一异常处理与回滚 (替代原来的 catch 块)
            if (caughtException != null)
            {
                executionSuccess = false;
                Debug.LogError($"[AtlasManager] Async Repack exception: {caughtException}. Rolling back.");
                _atlasPacker.AbortRepack();
                if (newAtlas != null) Destroy(newAtlas);
            }

            // 4. 统一清理工作 (替代原来的 finally 块)
            _atlasPacker.SetRepackState(false);
            if (executionSuccess)
            {
                FlushDeferredAssemblies();
                FlushPendingLoads();
                Debug.Log("[AtlasManager] Async Repack Complete.");
            }
        }

        private void AddCopyCommandToBuffer(CommandBuffer cb, RepackAllocation alloc, Texture2D targetAtlas)
        {
            int oldPixelX = 0, oldPixelY = 0;
            if (alloc.UserData is AtlasRegionRecord record) { oldPixelX = record.AllocX * 4; oldPixelY = record.AllocY * 4; }
            else if (alloc.UserData is AssemblyTask task) { oldPixelX = task.AllocX * 4; oldPixelY = task.AllocY * 4; }

            cb.CopyTexture(_runtimeAtlas, 0, 0, oldPixelX, oldPixelY, alloc.AllocW * 4, alloc.AllocH * 4, targetAtlas, 0, 0, alloc.NewAllocX * 4, alloc.NewAllocY * 4);
        }

        private void SwapAndNotify(Texture2D newAtlas, List<RepackAllocation> allocations)
        {
            Texture2D oldAtlas = _runtimeAtlas;
            _runtimeAtlas = newAtlas;

#if UNITY_EDITOR
            AtlasDebugCanvas.UpdateTexture(_runtimeAtlas);
#endif

            for (int i = 0; i < allocations.Count; i++)
            {
                var alloc = allocations[i];
                if (alloc.UserData is AtlasRegionRecord record)
                {
                    var key = new AtlasKey(record.AtlasName, record.SpriteName);
                    if (!_database.TryGetRecord(key, out _))
                    {
                        _atlasPacker.Free(alloc.NewAllocId, alloc.AllocW, alloc.AllocH); continue;
                    }

                    record.AllocX = alloc.NewAllocX; record.AllocY = alloc.NewAllocY; record.AllocId = alloc.NewAllocId;
                    record.TempPixelX = (alloc.NewAllocX + _blockPadding) * 4; record.TempPixelY = (alloc.NewAllocY + _blockPadding) * 4;

                    try
                    {
                        Rect rect = new Rect(record.TempPixelX, record.TempPixelY, record.PixelWidth, record.PixelHeight);
                        Handler?.OnDataRepacked(record.AtlasName, record.SpriteName, _runtimeAtlas, rect);
                    }
                    catch (Exception e) { Debug.LogError($"[AtlasManager] OnDataRepacked Exception: {e}"); }
                }
                else if (alloc.UserData is AssemblyTask task)
                {
                    task.AllocX = alloc.NewAllocX; task.AllocY = alloc.NewAllocY; task.AllocId = alloc.NewAllocId;
                }
            }

            Destroy(oldAtlas);
        }

        private void FlushDeferredAssemblies()
        {
            _deferredSet.Clear(); // 清空判重集合，与 Queue 同步
            while (_deferredAssembliesDuringRepack.Count > 0)
            {
                var task = _deferredAssembliesDuringRepack.Dequeue();
                _database.RemoveTask(new AtlasKey(task.AtlasName, task.SpriteName));

                if (task.IsCancelled)
                {
                    if (task.PackSuccess) _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                    if (task.LoadedContainer != null) _dataLoader.UnloadContainer(task.LoadedContainer);
                }
                else
                {
                    ProcessFinalAssembly(task);
                }
            }
        }

        private void FlushPendingLoads() { while (_pendingLoadsDuringRepack.Count > 0) _pendingLoadsDuringRepack.Dequeue()?.Invoke(); }

        public float GetActualUsagePercentage() => _atlasPacker != null ? _atlasPacker.GetActualUsagePercentage() : 0f;
        public float GetEstimatedUsagePercentage() => _atlasPacker != null ? _atlasPacker.GetEstimatedUsage() : 0f;
        public List<string> GetDataList(string atlasName) => _database.GetSpriteList(atlasName);

        private void LateUpdate()
        {
            // 统一提交本帧累积的装配拷贝指令
            if (_assemblyCopyBuffer != null && _assemblyCopyCount > 0)
            {
                Graphics.ExecuteCommandBuffer(_assemblyCopyBuffer);
                _assemblyCopyBuffer.Clear();
                _assemblyCopyCount = 0;
            }
        }

        private void OnDestroy()
        {
            FreeAll();

            // 销毁全局图集纹理，避免 GPU 内存泄漏
            if (_runtimeAtlas != null)
            {
                Destroy(_runtimeAtlas);
                _runtimeAtlas = null;
            }

            // 释放装配 CommandBuffer
            if (_assemblyCopyBuffer != null)
            {
                _assemblyCopyBuffer.Release();
                _assemblyCopyBuffer = null;
            }

            // 清理纹理容器池中的所有 Texture2D
            _dataLoader?.Dispose();
            _dataLoader = null;

#if UNITY_EDITOR
            AtlasDebugCanvas.Destroy();
#endif
        }

        public void FreeAll()
        {
            if (_atlasPacker != null) _atlasPacker.FreeAll();
            _database.ClearAll();
            _pendingIoRequests.Clear(); _pendingLoadsDuringRepack.Clear(); _loadTaskQueue.Clear();
            _deferredAssembliesDuringRepack.Clear(); _deferredSet.Clear(); _rescueQueue.Clear();
            _hasHitHighWatermark = false; _hasHitLowWatermark = false; _isRescueRepacking = false;
        }
    }
}