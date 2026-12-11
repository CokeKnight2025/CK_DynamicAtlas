using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering; // 引入 CommandBuffer

namespace CK.DynamicAtlas.Runtime
{
    [RequireComponent(typeof(AtlasPacker))]
    [RequireComponent(typeof(AsyncPaddedStreamer))]
    public partial class AtlasManager : MonoBehaviour
    {
        public IDynamicAtlasHandler Handler { get; set; }
        public AsyncPaddedStreamer PaddedStreamer { get; private set; }
        public ResidentBytesStreamer ResidentStreamer { get; private set; }

        /// <summary>Assign a fresh capture before requesting regions. Clear after completion to stop tracing new loads.</summary>
        public AtlasLoadProfile LoadProfile { get; set; }

        public bool HasHitHighWatermark => _hasHitHighWatermark;
        public bool HasHitLowWatermark => _hasHitLowWatermark;
        public bool IsRepacking => (_atlasPacker != null && _atlasPacker.IsRepacking) || _isRescueRepacking;

        private AtlasDataLoader _dataLoader;
        private AtlasStateDatabase _database = new AtlasStateDatabase();

        public Texture2D runtimeAtlas;
        private AtlasPacker _atlasPacker;
        private int _atlasSize; private int _blockPadding; private TextureFormat _textureFormat;

        private readonly List<AtlasLoadContext> _pendingIoRequests = new List<AtlasLoadContext>();

        private int _batchId;
        private bool _isIoCollecting = false;
        private bool _packingIo = false;
        private bool _needResort = false;

        private bool _isRescueRepacking = false;
        private bool _isDestroyed = false;
        private Queue<AssemblyTask> _rescueQueue = new Queue<AssemblyTask>();
        private Queue<AssemblyTask> _deferredAssembliesDuringRepack = new Queue<AssemblyTask>();
        private Queue<Action> _pendingLoadsDuringRepack = new Queue<Action>();

        [Header("Load Queue Settings")]
        public int MaxConcurrentLoadTasks = 50;
        private readonly Queue<(AtlasKey key, AtlasRegionRecord record)> _loadTaskQueue =
            new Queue<(AtlasKey, AtlasRegionRecord)>();

        [Header("Repack Settings")]
        [Range(0f, 1f)] public float HighWatermark = 0.75f;
        [Range(0f, 1f)] public float LowWatermark = 0.25f;
        public int AsyncRepackProcessPerFrame = 20;

        private bool _hasHitHighWatermark = false;
        private bool _hasHitLowWatermark = false;
        private int _maxBatchCount = 50;
        private long _maxBatchSize = 1024 * 1024;
        private float _watermarkMonitorInterval = 1.0f;

        // CO-10：Init 时创建的配置快照，由本组件持有并在 OnDestroy 中统一销毁，
        // 防止重复 Instantiate 无人释放（ScriptableObject 生命周期确定性）。
        private DynamicAtlasConfig _cfgSnapshot;

        // =========================================================================
        // [模块]: 初始化与生命周期
        // =========================================================================

        public void Init(DynamicAtlasConfig cfg)
        {
            cfg = cfg != null ? cfg : DynamicAtlasConfig.Default;

            // R-08 修复：非法配置在进入 IO/装箱/GPU 拷贝之前明确失败
            DynamicAtlasConfig.Validate(cfg, "AtlasManager.Init");
            if (cfg.atlasSize > SystemInfo.maxTextureSize)
                throw new ArgumentException($"AtlasManager.Init: atlasSize {cfg.atlasSize} exceeds the device limit {SystemInfo.maxTextureSize}.");

            _atlasSize = cfg.atlasSize; _blockPadding = cfg.padding / 4; _textureFormat = cfg.GetPlatformTextureFormat();
            _maxBatchCount = cfg.maxBatchCount; _maxBatchSize = cfg.maxBatchSize; _watermarkMonitorInterval = cfg.watermarkCheckInterval;

            // 从配置统合加载队列与水位参数（原 Inspector 写死值，默认值与之一致）
            MaxConcurrentLoadTasks = cfg.maxConcurrentLoadTasks;
            MaxUploadsPerFrame = cfg.maxUploadsPerFrame;
            HighWatermark = cfg.highWatermark;
            LowWatermark = cfg.lowWatermark;
            AsyncRepackProcessPerFrame = cfg.asyncRepackPerFrame;

            // R-02 修复：主线程把 cfg 拷贝成独立快照传入下游，
            // 之后 Loader / Streamer 不再依赖 DynamicAtlasConfig.Default，
            // Default 被替换或注入的 cfg 是 SOA 资源都不会造成路径/padding/LZ4/阈值不一致。
            // CO-10 修复：快照存入字段，OnDestroy 中统一销毁。
            _cfgSnapshot = UnityEngine.Object.Instantiate(cfg);
            _cfgSnapshot.name = "DynamicAtlasConfig_RuntimeSnapshot";

            if (runtimeAtlas == null)
            {
                runtimeAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false) { name = $"GlobalRuntimeAtlas_{GetInstanceID()}" };
                runtimeAtlas.Apply(false, true);
            }

#if UNITY_EDITOR
            // R-08 修复：enableDebugCanvas 声明后此前未判断，接通开关（关闭则不创建调试 Canvas）
            if (_cfgSnapshot.enableDebugCanvas)
                AtlasDebugCanvas.Create(runtimeAtlas, _atlasSize);
#endif

            _atlasPacker = GetComponent<AtlasPacker>();
            if (_atlasPacker == null) _atlasPacker = gameObject.AddComponent<AtlasPacker>();
            _atlasPacker.Init(_atlasSize, _blockPadding);

            PaddedStreamer = GetComponent<AsyncPaddedStreamer>() ?? gameObject.AddComponent<AsyncPaddedStreamer>();
            PaddedStreamer.Init(_cfgSnapshot);
            ResidentStreamer = GetComponent<ResidentBytesStreamer>() ?? gameObject.AddComponent<ResidentBytesStreamer>();
            ResidentStreamer.Init(_cfgSnapshot);

            _dataLoader = new AtlasDataLoader(PaddedStreamer, ResidentStreamer, _cfgSnapshot);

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
                if (_hasHitLowWatermark && !_packingIo && PendingUploadCount == 0 && !_atlasPacker.IsRepacking && !_isRescueRepacking)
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
            if (_isDestroyed)
            {
                onComplete?.Invoke(false);
                return;
            }

            if (IsRepacking)
            {
                _pendingLoadsDuringRepack.Enqueue(() => EnsureRegionLoaded(atlasName, spriteName, onComplete));
                return;
            }

            var key = new AtlasKey(atlasName, spriteName);

            if (!_database.TryGetRecord(key, out var record))
            {
                record = new AtlasRegionRecord { AtlasName = atlasName, SpriteName = spriteName, State = RegionLoadState.Loading };
                record.Trace = LoadProfile?.Enqueue(atlasName, spriteName);
                _database.AddRecord(key, record);
                _loadTaskQueue.Enqueue((key, record));
            }

            if (record.State == RegionLoadState.Loaded) onComplete?.Invoke(true);
            else if (record.State == RegionLoadState.Failed) onComplete?.Invoke(false);
            else record.PendingCallbacks.Add(onComplete);
        }

        private IEnumerator Co_ProcessLoadQueue()
        {
            List<LoadSortItem> batchToProcess = new List<LoadSortItem>(MaxConcurrentLoadTasks);

            while (true)
            {
                if (IsRepacking) { yield return null; continue; }
                if (_hasHitLowWatermark) { yield return null; continue; }

                batchToProcess.Clear();

                while (_loadTaskQueue.Count > 0 && batchToProcess.Count < MaxConcurrentLoadTasks)
                {
                    var (key, queued) = _loadTaskQueue.Dequeue();
                    // An unload and re-request in the same frame leaves the old key in the FIFO.
                    if (_database.TryGetRecord(key, out var record) && ReferenceEquals(record, queued))
                    {
                        if (_dataLoader.GetSpriteInfo(key.AtlasName, key.SpriteName, out var info))
                        {
                            int w = info.Width; int h = info.Height;
                            batchToProcess.Add(new LoadSortItem
                            {
                                Key = key,
                                Record = record,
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
                        LaunchParallelLoadAndPack(item.Key, item.Width, item.Height, item.Record);
                    }
                }

                yield return null;
            }
        }

        private void LaunchParallelLoadAndPack(AtlasKey key, int width, int height, AtlasRegionRecord record)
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
                Record = record,
                Task = task,
                callBack = (container) => OnIoLoadedCallback(task, container)
            };
            _pendingIoRequests.Add(ioContext);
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
                if (!_deferredAssembliesDuringRepack.Contains(task)) _deferredAssembliesDuringRepack.Enqueue(task);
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

            Graphics.CopyTexture(task.LoadedContainer, 0, 0, 0, 0, task.AllocW * 4, task.AllocH * 4, runtimeAtlas, 0, 0, copyX, copyY);
            _dataLoader.UnloadContainer(task.LoadedContainer);

            record.Trace?.Assembled();
            record.Trace = null;
            record.State = RegionLoadState.Loaded;
            _database.LinkSpriteToAtlas(task.AtlasName, task.SpriteName);
            CheckHighWatermark();

            var callbacks = record.PendingCallbacks.ToList();
            record.PendingCallbacks.Clear();

            try
            {
                Rect rect = new Rect(pixelX, pixelY, task.PixelWidth, task.PixelHeight);
                Handler?.OnDataLoaded(task.AtlasName, task.SpriteName, runtimeAtlas, rect);
            }
            catch (Exception e) { Debug.LogError($"[AtlasManager] Handler Exception: {e}"); }

            foreach (var cb in callbacks) cb?.Invoke(true);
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
            var callbacks = record.PendingCallbacks.ToList();
            record.PendingCallbacks.Clear();
            foreach (var cb in callbacks) cb?.Invoke(false);
        }

        // =========================================================================
        // [模块]: IO 批处理控制
        // =========================================================================

        // Allow the next IO batch to overlap pending uploads, but never accumulate
        // an unbounded number of decoded NativeArrays when uploads are throttled.
        private bool WaitForIoCapacity => _isIoCollecting || PendingUploadCount >= _maxBatchCount;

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
                        int c = string.CompareOrdinal(a.atlasName, b.atlasName);
                        return c != 0 ? c : string.CompareOrdinal(a.spriteName, b.spriteName);
                    });
                }

                List<AtlasLoadContext> currentIoSubBatch = new List<AtlasLoadContext>();
                int currentCount = 0; long currentSize = 0;

                while (_pendingIoRequests.Count > 0)
                {
                    var pendingObj = _pendingIoRequests[0];
                    if (pendingObj.Task.IsFailed || pendingObj.Task.IsCancelled)
                    {
                        _pendingIoRequests.RemoveAt(0); continue;
                    }

                    currentIoSubBatch.Add(pendingObj);
                    currentCount++;

                    long itemSize = 0;
                    if (_dataLoader.GetSpriteInfo(pendingObj.atlasName, pendingObj.spriteName, out var info)) itemSize = info.Length;

                    currentSize += itemSize;
                    _pendingIoRequests.RemoveAt(0);

                    if (currentCount >= _maxBatchCount || currentSize >= _maxBatchSize)
                    {
                        DispatchIoBatch(new List<AtlasLoadContext>(currentIoSubBatch));
                        currentIoSubBatch.Clear();
                        currentCount = 0; currentSize = 0;
                        while (WaitForIoCapacity) yield return null;
                    }
                }

                if (currentIoSubBatch.Count > 0)
                {
                    DispatchIoBatch(currentIoSubBatch);
                    while (WaitForIoCapacity) yield return null;
                }

                if (_pendingIoRequests.Count == 0) _packingIo = false;
            }
        }

        private void DispatchIoBatch(List<AtlasLoadContext> batch)
        {
            _isIoCollecting = true;
            ++_batchId;
            foreach (var ctx in batch) ctx.Trace?.Dispatch(_batchId);
            _dataLoader.Load(batch, () =>
            {
                foreach (var ctx in batch)
                {
                    // A decoded result can wait several frames for its upload slot.
                    if (!ctx.ResultReceived && !ctx.Task.IsFailed && !ctx.Task.IsCancelled)
                        HandleTaskFailed(ctx.Task, "IO batch completed without returning a result.");
                }
                _isIoCollecting = false;
            }, AcceptDecodedSprite);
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
                    DiscardPendingUpload(task);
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

        private void CheckHighWatermark() { if (_atlasPacker.GetEstimatedUsage() >= HighWatermark) _hasHitHighWatermark = true; }
        private void CheckLowWatermark()
        {
            if (!_hasHitHighWatermark || _atlasPacker.IsRepacking) return;
            if (_atlasPacker.GetActualUsagePercentage() <= LowWatermark) _hasHitLowWatermark = true;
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
            while (_isIoCollecting || PendingUploadCount > 0) yield return null;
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

                    if (++processedCount >= AsyncRepackProcessPerFrame)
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
                if (caughtException == null && processedCount >= AsyncRepackProcessPerFrame)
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

            cb.CopyTexture(runtimeAtlas, 0, 0, oldPixelX, oldPixelY, alloc.AllocW * 4, alloc.AllocH * 4, targetAtlas, 0, 0, alloc.NewAllocX * 4, alloc.NewAllocY * 4);
        }

        private void SwapAndNotify(Texture2D newAtlas, List<RepackAllocation> allocations)
        {
            Texture2D oldAtlas = runtimeAtlas;
            runtimeAtlas = newAtlas;

#if UNITY_EDITOR
            AtlasDebugCanvas.UpdateTexture(runtimeAtlas);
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
                        Handler?.OnDataRepacked(record.AtlasName, record.SpriteName, runtimeAtlas, rect);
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

        private void OnDestroy()
        {
            // R-03 修复：销毁路径完整回收。
            // 修复前只调 FreeAll()：未 Init 时 _atlasPacker 为空直接 NRE；
            // 后台 IO 未收尾、结果队列未派发 NativeArray、纹理池与运行时图集无人释放。
            _isDestroyed = true;
            StopAllCoroutines();
            FreeAll();

            // 销毁纹理池与运行时图集（未 Init 时均为 null，安全跳过）
            _dataLoader?.DisposeContainers();
            if (runtimeAtlas != null) { Destroy(runtimeAtlas); runtimeAtlas = null; }
            _dataLoader = null;

            // CO-10：销毁配置快照（所有后台消费者已停止后）
            if (_cfgSnapshot != null) { Destroy(_cfgSnapshot); _cfgSnapshot = null; }
        }

        public void FreeAll()
        {
            // R-03：未 Init / 已销毁状态下保持安全，不访问空组件
            _atlasPacker?.FreeAll();
            _database.ClearAll();
            DiscardPendingUploads();
            _pendingIoRequests.Clear(); _pendingLoadsDuringRepack.Clear(); _loadTaskQueue.Clear();
            _deferredAssembliesDuringRepack.Clear(); _rescueQueue.Clear();
            _hasHitHighWatermark = false; _isRescueRepacking = false;
            // R-03：释放纹理池容器（OnDestroy 之后 _dataLoader 已置空，安全跳过）
            _dataLoader?.DisposeContainers();
        }
    }
}