using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Runtime.Streaming;
using CK.RuntimePacker;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    public interface IDynamicAtlasHandler
    {
        void OnDataLoaded(string atlasName, string spriteName, Texture2D atlasTexture, Rect pixelRect);
        void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlasTexture, Rect newPixelRect);
        void OnDataReleased(string atlasName, string spriteName);
    }

    internal enum RegionLoadState { Loading, Loaded, Failed }

    // --- 与 AtlasPacker 交互的契约结构 ---
    public struct RepackItemInfo
    {
        public object UserData; // 透传 AtlasRegionRecord 或 AssemblyTask
        public int AllocW;
        public int AllocH;
    }

    public struct RepackItemResult
    {
        public object UserData;
        public int AllocX;
        public int AllocY;
        public uint AllocId;
        public bool IsSuccess;
    }
    // -------------------------------------

    internal class AtlasRegionRecord
    {
        public string AtlasName;
        public string SpriteName;
        public RegionLoadState State;
        public List<Action<bool>> PendingCallbacks = new List<Action<bool>>();

        public int PixelWidth; public int PixelHeight;
        public int AllocW; public int AllocH;
        public int AllocX; public int AllocY;
        public uint AllocId;
        public int TempPixelX; public int TempPixelY;
    }

    internal class AssemblyTask
    {
        public string AtlasName;
        public string SpriteName;

        public bool IsIoReady = false;
        public Texture2D LoadedContainer;
        public int PixelWidth; public int PixelHeight;

        public bool IsPackReady = false;
        public bool PackSuccess = false;
        public int AllocW; public int AllocH;
        public int AllocX; public int AllocY;
        public uint AllocId;

        public bool IsFailed = false;
        public bool IsCancelled = false;

        public bool IsBothReady => IsIoReady && IsPackReady;
    }

    // 针对加载队列的高效排序结构
    internal struct LoadSortItem
    {
        public string AtlasName;
        public string SpriteName;
        public int Width;
        public int Height;
        public int MaxSide;
        public int Area;
        public int Diff;
    }

    [RequireComponent(typeof(AtlasPacker))]
    [RequireComponent(typeof(AsyncPaddedStreamer))]
    public class AtlasManager : MonoBehaviour
    {
        public IDynamicAtlasHandler Handler { get; set; }
        public AsyncPaddedStreamer PaddedStreamer { get; private set; }

        public ResidentBytesStreamer ResidentStreamer { get; private set; }

        private AtlasDataLoader _dataLoader;

        private Dictionary<(string, string), AtlasRegionRecord> _regionRecords = new Dictionary<(string, string), AtlasRegionRecord>();
        private Dictionary<string, HashSet<string>> _atlasToSpriteNames = new Dictionary<string, HashSet<string>>();

        public Texture2D runtimeAtlas;
        private AtlasPacker _atlasPacker;

        private int _atlasSize; private int _blockPadding; private TextureFormat _textureFormat;

        private List<AtlasIoContextPending> _currentIoBatch = new List<AtlasIoContextPending>();
        private struct AtlasIoContextPending { public AtlasLoadContext ctx; public AssemblyTask task; }
        private List<AtlasIoContextPending> _pendingIoRequests = new List<AtlasIoContextPending>();

        private bool _isIoCollecting = false;
        private bool _packingIo = false;
        private bool _needResort = false;

        private bool _isRescueRepacking = false;
        private Queue<AssemblyTask> _rescueQueue = new Queue<AssemblyTask>();
        private Queue<AssemblyTask> _deferredAssembliesDuringRepack = new Queue<AssemblyTask>();
        private Queue<Action> _pendingLoadsDuringRepack = new Queue<Action>();

        private struct RepackTempData
        {
            public int AllocX; public int AllocY; public int TempPixelX; public int TempPixelY; public uint AllocId;
        }

        [Header("Load Queue Settings")]
        public int MaxConcurrentLoadTasks = 50;
        private Queue<(string, string)> _loadTaskQueue = new Queue<(string, string)>();

        [Header("Repack Settings (Override)")]
        [Range(0f, 1f)] public float HighWatermark = 0.75f;
        [Range(0f, 1f)] public float LowWatermark = 0.25f;
        public int AsyncRepackProcessPerFrame = 20;

        private bool _hasHitHighWatermark = false;
        private bool _hasHitLowWatermark = false;

        private int _maxBatchCount = 50;
        private long _maxBatchSize = 1024 * 1024;
        private float _watermarkMonitorInterval = 1.0f;

        private Dictionary<(string, string), AssemblyTask> _activeAssemblyTasks = new Dictionary<(string, string), AssemblyTask>();

        public void Init(DynamicAtlasConfig cfg)
        {
            _atlasSize = cfg.atlasSize; _blockPadding = cfg.padding / 4; _textureFormat = cfg.GetPlatformTextureFormat();
            _maxBatchCount = cfg.maxBatchCount; _maxBatchSize = cfg.maxBatchSize; _watermarkMonitorInterval = cfg.watermarkCheckInterval;

            if (runtimeAtlas == null)
            {
                runtimeAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
                runtimeAtlas.Apply(false, true);
                runtimeAtlas.name = $"GlobalRuntimeAtlas_{GetInstanceID()}";
            }

#if UNITY_EDITOR
            AtlasDebugCanvas.Create(runtimeAtlas, _atlasSize);
#endif

            _atlasPacker = GetComponent<AtlasPacker>();
            if (_atlasPacker == null) _atlasPacker = gameObject.AddComponent<AtlasPacker>();
            _atlasPacker.Init(_atlasSize, _blockPadding);

            PaddedStreamer = GetComponent<AsyncPaddedStreamer>();
            if (PaddedStreamer == null) PaddedStreamer = gameObject.AddComponent<AsyncPaddedStreamer>();
            PaddedStreamer.Init(cfg);

            ResidentStreamer = GetComponent<ResidentBytesStreamer>();
            if (ResidentStreamer == null) ResidentStreamer = gameObject.AddComponent<ResidentBytesStreamer>();
            ResidentStreamer.Init(cfg);

            _dataLoader = new AtlasDataLoader(PaddedStreamer, ResidentStreamer);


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

                if (_hasHitLowWatermark && !_packingIo && !_atlasPacker.IsRepacking && !_isRescueRepacking && _activeAssemblyTasks.Count == 0)
                {
                    TriggerAsyncRepack();
                }
            }
        }

        public void EnsureRegionLoaded(string atlasName, string spriteName, Action<bool> onComplete)
        {
            if (_atlasPacker.IsRepacking || _isRescueRepacking)
            {
                _pendingLoadsDuringRepack.Enqueue(() => EnsureRegionLoaded(atlasName, spriteName, onComplete));
                return;
            }

            var key = (atlasName, spriteName);

            if (!_regionRecords.TryGetValue(key, out var record))
            {
                record = new AtlasRegionRecord
                {
                    AtlasName = atlasName,
                    SpriteName = spriteName,
                    State = RegionLoadState.Loading
                };
                _regionRecords[key] = record;
                _loadTaskQueue.Enqueue(key);
            }

            if (record.State == RegionLoadState.Loaded) onComplete?.Invoke(true);
            else if (record.State == RegionLoadState.Failed) onComplete?.Invoke(false);
            else record.PendingCallbacks.Add(onComplete);
        }

        private IEnumerator Co_ProcessLoadQueue()
        {
            while (true)
            {
                if (_atlasPacker.IsRepacking || _isRescueRepacking || _activeAssemblyTasks.Count > 0)
                {
                    yield return null; continue;
                }
                if (_hasHitLowWatermark)
                {
                    yield return null; continue;
                }

                List<LoadSortItem> batchToProcess = new List<LoadSortItem>();

                while (_loadTaskQueue.Count > 0 && batchToProcess.Count < MaxConcurrentLoadTasks)
                {
                    var key = _loadTaskQueue.Dequeue();
                    if (_regionRecords.TryGetValue(key, out var record))
                    {
                        if (_dataLoader.GetSpriteInfo(key.Item1, key.Item2, out var info))
                        {
                            int w = info.Width;
                            int h = info.Height;
                            batchToProcess.Add(new LoadSortItem
                            {
                                AtlasName = key.Item1,
                                SpriteName = key.Item2,
                                Width = w,
                                Height = h,
                                MaxSide = Mathf.Max(w, h),
                                Area = w * h,
                                Diff = Mathf.Abs(w - h) // 差值越小，越接近正方形
                            });
                        }
                        else
                        {
                            FailRecord(record);
                            _regionRecords.Remove(key);
                        }
                    }
                }

                if (batchToProcess.Count > 0)
                {
                    // 高效排序算法：最大边优先 -> 面积优先 -> 方形度优先（长宽差值越小优先级越高）
                    batchToProcess.Sort((a, b) =>
                    {
                        int maxCmp = b.MaxSide.CompareTo(a.MaxSide);
                        if (maxCmp != 0) return maxCmp;

                        int areaCmp = b.Area.CompareTo(a.Area);
                        if (areaCmp != 0) return areaCmp;

                        return a.Diff.CompareTo(b.Diff);
                    });

                    foreach (var item in batchToProcess)
                    {
                        LaunchParallelLoadAndPack(item.AtlasName, item.SpriteName, item.Width, item.Height);
                    }
                }

                yield return null;
            }
        }

        private void LaunchParallelLoadAndPack(string atlasName, string spriteName, int width, int height)
        {
            var key = (atlasName, spriteName);

            int blockW = (width + 3) / 4; int blockH = (height + 3) / 4;
            int allocW = blockW + _blockPadding * 2; int allocH = blockH + _blockPadding * 2;

            var task = new AssemblyTask
            {
                AtlasName = atlasName,
                SpriteName = spriteName,
                PixelWidth = width,
                PixelHeight = height,
                AllocW = allocW,
                AllocH = allocH
            };
            _activeAssemblyTasks[key] = task;

            var ioContext = new AtlasLoadContext
            {
                atlasName = atlasName,
                spriteName = spriteName,
                Width = width,
                Height = height,
                callBack = (container) => OnIoLoadedCallback(task, container)
            };
            _pendingIoRequests.Add(new AtlasIoContextPending { ctx = ioContext, task = task });
            _needResort = true;

            _atlasPacker.RequestPack(atlasName, spriteName, allocW, allocH, (packResult) => OnPackAllocatedCallback(task, packResult));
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

        private void OnPackAllocatedCallback(AssemblyTask task, PackRequestContext packResult)
        {
            if (task.IsCancelled || task.IsFailed)
            {
                if (packResult.IsSuccess) _atlasPacker.Free(packResult.AllocId, task.AllocW, task.AllocH);
                return;
            }

            if (!packResult.IsSuccess)
            {
                _rescueQueue.Enqueue(task);
                if (!_isRescueRepacking)
                {
                    Debug.LogWarning($"[AtlasManager] Space exhausted. Enqueuing task {task.SpriteName} and starting Global Rescue Flow.");
                    _isRescueRepacking = true;
                    StartCoroutine(Co_RescueRepackFlow());
                }
                return;
            }

            task.IsPackReady = true;
            task.PackSuccess = true;
            task.AllocX = packResult.AllocX;
            task.AllocY = packResult.AllocY;
            task.AllocId = packResult.AllocId;

            CheckAssemblyPoint(task);
        }

        private void CheckAssemblyPoint(AssemblyTask task)
        {
            if (task.IsBothReady)
            {
                if (_isRescueRepacking || _atlasPacker.IsRepacking)
                {
                    if (!_deferredAssembliesDuringRepack.Contains(task))
                        _deferredAssembliesDuringRepack.Enqueue(task);
                }
                else
                {
                    _activeAssemblyTasks.Remove((task.AtlasName, task.SpriteName));
                    ProcessFinalAssembly(task);
                }
            }
        }

        private void HandleTaskFailed(AssemblyTask task, string reason)
        {
            if (task.IsFailed) return;
            task.IsFailed = true;

            Debug.LogError($"[AtlasManager] Task aborted for {task.SpriteName}. Reason: {reason}");

            var key = (task.AtlasName, task.SpriteName);
            _activeAssemblyTasks.Remove(key);

            // [修复]：如果打包成功，释放后必须重置 PackSuccess 为 false，防止 Repack 时双重释放新 Packer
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

            if (_regionRecords.TryGetValue(key, out var record)) FailRecord(record);
        }

        private void ProcessFinalAssembly(AssemblyTask task)
        {
            var key = (task.AtlasName, task.SpriteName);

            if (!_regionRecords.TryGetValue(key, out var record))
            {
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                if (task.LoadedContainer != null) _dataLoader.UnloadContainer(task.LoadedContainer);
                return;
            }

            record.PixelWidth = task.PixelWidth; record.PixelHeight = task.PixelHeight;
            record.AllocW = task.AllocW; record.AllocH = task.AllocH;
            record.AllocId = task.AllocId; record.AllocX = task.AllocX; record.AllocY = task.AllocY;

            int blockX = task.AllocX + _blockPadding; int blockY = task.AllocY + _blockPadding;
            int copyX = task.AllocX * 4; int copyY = task.AllocY * 4;
            int copyW = task.AllocW * 4; int copyH = task.AllocH * 4;
            int pixelX = blockX * 4; int pixelY = blockY * 4;

            Graphics.CopyTexture(task.LoadedContainer, 0, 0, 0, 0, copyW, copyH, runtimeAtlas, 0, 0, copyX, copyY);
            _dataLoader.UnloadContainer(task.LoadedContainer);

            record.State = RegionLoadState.Loaded;

            if (!_atlasToSpriteNames.ContainsKey(task.AtlasName))
                _atlasToSpriteNames[task.AtlasName] = new HashSet<string>();
            _atlasToSpriteNames[task.AtlasName].Add(task.SpriteName);

            CheckHighWatermark();

            var callbacks = record.PendingCallbacks.ToList();
            record.PendingCallbacks.Clear();

            try
            {
                Rect rect = new Rect(pixelX, pixelY, task.PixelWidth, task.PixelHeight);
                Handler?.OnDataLoaded(task.AtlasName, task.SpriteName, runtimeAtlas, rect);
            }
            catch (Exception e)
            {
                Debug.LogError($"[AtlasManager] Handler.OnDataLoaded Exception: {e}");
            }

            foreach (var cb in callbacks) cb?.Invoke(true);
        }

        private void FailRecord(AtlasRegionRecord record)
        {
            record.State = RegionLoadState.Failed;
            var callbacks = record.PendingCallbacks.ToList();
            record.PendingCallbacks.Clear();
            foreach (var cb in callbacks) cb?.Invoke(false);
        }

        private IEnumerator Co_ProcessIoBatch()
        {
            while (true)
            {
                if (_atlasPacker.IsRepacking || _isRescueRepacking || _pendingIoRequests.Count == 0)
                {
                    yield return null; continue;
                }

                _packingIo = true;

                if (_needResort)
                {
                    _needResort = false;
                    _pendingIoRequests.Sort((a, b) =>
                    {
                        int c = string.Compare(a.ctx.atlasName, b.ctx.atlasName, StringComparison.Ordinal);
                        if (c != 0) return c;
                        return string.Compare(a.ctx.spriteName, b.ctx.spriteName, StringComparison.Ordinal);
                    });
                }

                List<AtlasLoadContext> currentIoSubBatch = new List<AtlasLoadContext>();
                int currentCount = 0; long currentSize = 0;

                while (_pendingIoRequests.Count > 0)
                {
                    var pendingObj = _pendingIoRequests[0];
                    if (pendingObj.task.IsFailed || pendingObj.task.IsCancelled)
                    {
                        _pendingIoRequests.RemoveAt(0); continue;
                    }

                    currentIoSubBatch.Add(pendingObj.ctx);
                    currentCount++;

                    long itemSize = 0;
                    if (_dataLoader.GetSpriteInfo(pendingObj.ctx.atlasName, pendingObj.ctx.spriteName, out var info)) itemSize = info.Length;

                    currentSize += itemSize;
                    _pendingIoRequests.RemoveAt(0);

                    if (currentCount >= _maxBatchCount || currentSize >= _maxBatchSize)
                    {
                        DispatchIoBatch(new List<AtlasLoadContext>(currentIoSubBatch));
                        currentIoSubBatch.Clear();
                        currentCount = 0; currentSize = 0;
                        while (_isIoCollecting) yield return null;
                    }
                }

                if (currentIoSubBatch.Count > 0)
                {
                    DispatchIoBatch(currentIoSubBatch);
                    while (_isIoCollecting) yield return null;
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
                    var key = (ctx.atlasName, ctx.spriteName);
                    if (_activeAssemblyTasks.TryGetValue(key, out var task) && !task.IsIoReady && !task.IsFailed && !task.IsCancelled)
                    {
                        HandleTaskFailed(task, "IO Batch finalized without setting Ready flag.");
                    }
                }
                _isIoCollecting = false;
            });
        }

        public void UnloadRegion(string atlasName, string spriteName)
        {
            var key = (atlasName, spriteName);
            if (_regionRecords.TryGetValue(key, out var record))
            {
                if (_activeAssemblyTasks.TryGetValue(key, out var task))
                {
                    task.IsCancelled = true;
                    _activeAssemblyTasks.Remove(key);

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
                    // 对于 Loading 或 Failed 状态，直接清空 PendingCallbacks 并移除记录
                    // 不通知回调失败，避免上层逻辑混乱
                    record.PendingCallbacks.Clear();
                    _regionRecords.Remove(key);
                }
            }
        }

        private void FreeRegionData(AtlasRegionRecord record, (string, string) key)
        {
            try
            {
                Handler?.OnDataReleased(record.AtlasName, record.SpriteName);
            }
            catch (Exception e)
            {
                Debug.LogError($"[AtlasManager] Handler.OnDataReleased Exception: {e}");
            }

            _atlasPacker.Free(record.AllocId, record.AllocW, record.AllocH);
            _regionRecords.Remove(key);

            if (_atlasToSpriteNames.TryGetValue(record.AtlasName, out var spriteSet))
            {
                spriteSet.Remove(record.SpriteName);
                if (spriteSet.Count == 0) _atlasToSpriteNames.Remove(record.AtlasName);
            }

            CheckLowWatermark();
        }

        private void CheckHighWatermark()
        {
            // 使用包含碎片化死区估算的百分比作为上限标准，提早进行 Repack 整理碎片
            float ratio = _atlasPacker.GetEstimatedUsage();
            if (ratio >= HighWatermark) _hasHitHighWatermark = true;
        }

        private void CheckLowWatermark()
        {
            if (!_hasHitHighWatermark || _atlasPacker.IsRepacking) return;

            // 使用实际像素占用百分比检测下限，实际有效像素变少时才触发重整降级
            float actualRatio = _atlasPacker.GetActualUsagePercentage();
            if (actualRatio <= LowWatermark)
            {
                Debug.Log($"[AtlasManager] Hit Low Watermark ({actualRatio:P0}).");
                _hasHitLowWatermark = true;
            }
        }

        private void TriggerAsyncRepack()
        {
            Debug.Log("Triggering Async Repack.");
            _hasHitHighWatermark = false; _hasHitLowWatermark = false;
            StartCoroutine(Co_RepackAsync());
        }

        private IEnumerator Co_RescueRepackFlow()
        {
            Debug.Log("[AtlasManager] Commencing Global Rescue Flow.");
            yield return StartCoroutine(Co_RepackAsync());

            _isRescueRepacking = false;

            while (_rescueQueue.Count > 0)
            {
                var task = _rescueQueue.Dequeue();
                if (task.IsCancelled || task.IsFailed) continue;

                _atlasPacker.RequestPack(task.AtlasName, task.SpriteName, task.AllocW, task.AllocH, (packResult) =>
                {
                    if (task.IsCancelled || task.IsFailed)
                    {
                        if (packResult.IsSuccess) _atlasPacker.Free(packResult.AllocId, task.AllocW, task.AllocH);
                        return;
                    }

                    if (!packResult.IsSuccess)
                    {
                        HandleTaskFailed(task, "One-Shot Rescue completely failed. Memory is absolutely exhausted.");
                    }
                    else
                    {
                        task.IsPackReady = true; task.PackSuccess = true;
                        task.AllocX = packResult.AllocX; task.AllocY = packResult.AllocY; task.AllocId = packResult.AllocId;
                        CheckAssemblyPoint(task);
                    }
                });
            }
        }

        public void RepackImmediate()
        {
            if (_atlasPacker.IsRepacking) return;

            _atlasPacker.SetRepackState(true);
            long startTime = System.Diagnostics.Stopwatch.GetTimestamp();

            var activeRecords = _regionRecords.Values.Where(r => r.State == RegionLoadState.Loaded).ToList();
            var floatingTasks = _activeAssemblyTasks.Values.Where(t => t.IsPackReady && !t.IsCancelled).Concat(_deferredAssembliesDuringRepack).ToList();

            var repackElements = new List<RepackItemInfo>(activeRecords.Count + floatingTasks.Count);
            foreach (var r in activeRecords) repackElements.Add(new RepackItemInfo { UserData = r, AllocW = r.AllocW, AllocH = r.AllocH });
            foreach (var f in floatingTasks) repackElements.Add(new RepackItemInfo { UserData = f, AllocW = f.AllocW, AllocH = f.AllocH });

            var repackResults = _atlasPacker.ExecuteRepack(repackElements, out IBinPacker newPacker);

            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true); newAtlas.name = $"GlobalRuntimeAtlas_{GetInstanceID()}";

            Dictionary<AtlasRegionRecord, RepackTempData> repackMap = new Dictionary<AtlasRegionRecord, RepackTempData>();
            Dictionary<AssemblyTask, RepackTempData> repackFloatingMap = new Dictionary<AssemblyTask, RepackTempData>();

            foreach (var result in repackResults)
            {
                if (!result.IsSuccess) continue;

                if (result.UserData is AtlasRegionRecord record)
                {
                    repackMap[record] = CopyRecordToNewAtlas(record, newAtlas, result.AllocX, result.AllocY, result.AllocId);
                }
                else if (result.UserData is AssemblyTask task)
                {
                    repackFloatingMap[task] = new RepackTempData { AllocX = result.AllocX, AllocY = result.AllocY, AllocId = result.AllocId };
                }
            }

            SwapAtlas(newAtlas, newPacker, activeRecords, repackMap, floatingTasks, repackFloatingMap);

            _atlasPacker.SetRepackState(false);
            FlushDeferredAssemblies();
            FlushPendingLoads();

            long elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - startTime) / 10000;
            Debug.Log($"[AtlasManager] Immediate Repack Complete in {elapsedMs}ms.");
        }

        private IEnumerator Co_RepackAsync()
        {
            while (_isIoCollecting) yield return null;

            _atlasPacker.SetRepackState(true);

            var activeRecords = _regionRecords.Values.Where(r => r.State == RegionLoadState.Loaded).ToList();
            var floatingTasks = _activeAssemblyTasks.Values.Where(t => t.IsPackReady && !t.IsCancelled).Concat(_deferredAssembliesDuringRepack).ToList();

            var repackElements = new List<RepackItemInfo>(activeRecords.Count + floatingTasks.Count);
            foreach (var r in activeRecords) repackElements.Add(new RepackItemInfo { UserData = r, AllocW = r.AllocW, AllocH = r.AllocH });
            foreach (var f in floatingTasks) repackElements.Add(new RepackItemInfo { UserData = f, AllocW = f.AllocW, AllocH = f.AllocH });

            var repackResults = _atlasPacker.ExecuteRepack(repackElements, out IBinPacker newPacker);

            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true); newAtlas.name = $"GlobalRuntimeAtlas_{GetInstanceID()}";

            Dictionary<AtlasRegionRecord, RepackTempData> repackMap = new Dictionary<AtlasRegionRecord, RepackTempData>();
            Dictionary<AssemblyTask, RepackTempData> repackFloatingMap = new Dictionary<AssemblyTask, RepackTempData>();

            int processedCount = 0;

            foreach (var result in repackResults)
            {
                if (!result.IsSuccess) continue;

                if (result.UserData is AtlasRegionRecord record)
                {
                    repackMap[record] = CopyRecordToNewAtlas(record, newAtlas, result.AllocX, result.AllocY, result.AllocId);

                    if (++processedCount >= AsyncRepackProcessPerFrame)
                    {
                        processedCount = 0;
                        yield return null;
                    }
                }
                else if (result.UserData is AssemblyTask task)
                {
                    repackFloatingMap[task] = new RepackTempData { AllocX = result.AllocX, AllocY = result.AllocY, AllocId = result.AllocId };
                }
            }

            SwapAtlas(newAtlas, newPacker, activeRecords, repackMap, floatingTasks, repackFloatingMap);

            _atlasPacker.SetRepackState(false);
            FlushDeferredAssemblies();
            FlushPendingLoads();

            Debug.Log("[AtlasManager] Async Repack Complete.");
        }

        private RepackTempData CopyRecordToNewAtlas(AtlasRegionRecord record, Texture2D newAtlas, int newAllocX, int newAllocY, uint newAllocId)
        {
            int copyX = newAllocX * 4; int copyY = newAllocY * 4;
            int copyW = record.AllocW * 4; int copyH = record.AllocH * 4;
            int oldPixelX = record.AllocX * 4; int oldPixelY = record.AllocY * 4;

            Graphics.CopyTexture(runtimeAtlas, 0, 0, oldPixelX, oldPixelY, copyW, copyH, newAtlas, 0, 0, copyX, copyY);

            return new RepackTempData
            {
                AllocX = newAllocX,
                AllocY = newAllocY,
                TempPixelX = (newAllocX + _blockPadding) * 4,
                TempPixelY = (newAllocY + _blockPadding) * 4,
                AllocId = newAllocId
            };
        }

        private void SwapAtlas(
          Texture2D newAtlas, IBinPacker newPacker,
          List<AtlasRegionRecord> recordsSnapshot, Dictionary<AtlasRegionRecord, RepackTempData> repackMap,
          List<AssemblyTask> floatingTasksSnapshot, Dictionary<AssemblyTask, RepackTempData> repackFloatingMap)
        {
            foreach (var fTask in floatingTasksSnapshot)
            {
                // Repack期间发生取消的Task，依然通过 Free 释放，Packer 内部会自动更新其实际占用
                if (fTask.IsCancelled && repackFloatingMap.TryGetValue(fTask, out var dataToKill))
                {
                    newPacker.Free(dataToKill.AllocId);
                    repackFloatingMap.Remove(fTask);
                }
            }

            _atlasPacker.ReplacePackerInstance(newPacker);
            Texture2D oldAtlas = runtimeAtlas; runtimeAtlas = newAtlas;

#if UNITY_EDITOR
            AtlasDebugCanvas.UpdateTexture(runtimeAtlas);
#endif

            foreach (var record in recordsSnapshot)
            {
                if (!repackMap.TryGetValue(record, out var tempData)) continue;
                if (!_regionRecords.ContainsKey((record.AtlasName, record.SpriteName)))
                {
                    _atlasPacker.Free(tempData.AllocId, record.AllocW, record.AllocH); continue;
                }

                record.AllocX = tempData.AllocX; record.AllocY = tempData.AllocY;
                record.TempPixelX = tempData.TempPixelX; record.TempPixelY = tempData.TempPixelY; record.AllocId = tempData.AllocId;

                try
                {
                    Rect rect = new Rect(record.TempPixelX, record.TempPixelY, record.PixelWidth, record.PixelHeight);
                    Handler?.OnDataRepacked(record.AtlasName, record.SpriteName, runtimeAtlas, rect);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[AtlasManager] Handler.OnDataRepacked Exception: {e}");
                }
            }

            foreach (var kvp in repackFloatingMap)
            {
                kvp.Key.AllocX = kvp.Value.AllocX;
                kvp.Key.AllocY = kvp.Value.AllocY;
                kvp.Key.AllocId = kvp.Value.AllocId;
            }

            Destroy(oldAtlas);
        }

        private void FlushDeferredAssemblies()
        {
            while (_deferredAssembliesDuringRepack.Count > 0)
            {
                var task = _deferredAssembliesDuringRepack.Dequeue();
                _activeAssemblyTasks.Remove((task.AtlasName, task.SpriteName));
                if (task.IsCancelled)
                {
                    // 这里就不会触发双重释放或者旧 ID 丢给新 Packer 了，因为前面已经重置了 PackSuccess = false
                    if (task.PackSuccess) _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                    if (task.LoadedContainer != null) _dataLoader.UnloadContainer(task.LoadedContainer);
                }
                else
                {
                    ProcessFinalAssembly(task);
                }
            }
        }

        private void FlushPendingLoads()
        {
            while (_pendingLoadsDuringRepack.Count > 0) _pendingLoadsDuringRepack.Dequeue()?.Invoke();
        }

        public List<string> GetDataList(string atlasName)
        {
            if (_atlasToSpriteNames.TryGetValue(atlasName, out var set)) return set.ToList();
            return null;
        }

        private void OnDestroy() { FreeAll(); }

        public void FreeAll()
        {
            _atlasPacker.FreeAll();
            _regionRecords.Clear(); _atlasToSpriteNames.Clear(); _activeAssemblyTasks.Clear();
            _pendingIoRequests.Clear(); _pendingLoadsDuringRepack.Clear(); _loadTaskQueue.Clear();
            _deferredAssembliesDuringRepack.Clear(); _rescueQueue.Clear();
            _hasHitHighWatermark = false; _isRescueRepacking = false;
        }
    }
}