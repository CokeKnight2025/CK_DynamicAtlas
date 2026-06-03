using CK.DynamicAtlas.Runtime.Streaming;
using CK.RuntimePacker;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    // ==========================================
    // [新增] 动态图集数据处理接口与默认处理器
    // ==========================================
    public interface IDynamicAtlasHandler
    {
        void OnDataLoaded(string atlasName, string spriteName, Texture2D atlasTexture, Rect pixelRect);
        void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlasTexture, Rect newPixelRect);
        void OnDataReleased(string atlasName, string spriteName);
    }

    public enum RegionLoadState
    {
        Loading,
        Loaded,
        Failed
    }

    public class AtlasRegionRecord
    {
        public string AtlasName;
        public string SpriteName;
        public int RefCount;
        public RegionLoadState State;
        public List<Action<bool>> PendingCallbacks = new List<Action<bool>>();

        public int PixelWidth;
        public int PixelHeight;
        public int AllocW;
        public int AllocH;
        public int AllocX;
        public int AllocY;
        public uint AllocId;

        public int TempPixelX;
        public int TempPixelY;
    }

    public class AssemblyTask
    {
        public string AtlasName;
        public string SpriteName;

        public bool IsIoReady = false;
        public Texture2D LoadedContainer;
        public int PixelWidth;
        public int PixelHeight;

        public bool IsPackReady = false;
        public bool PackSuccess = false;
        public int AllocW;
        public int AllocH;
        public int AllocX;
        public int AllocY;
        public uint AllocId;

        public bool IsFailed = false;

        public bool IsBothReady => IsIoReady && IsPackReady;
    }

    [RequireComponent(typeof(AtlasPacker))]
    [RequireComponent(typeof(AsyncPaddedStreamer))]
    public class AtlasManager : MonoBehaviour
    {
        public IDynamicAtlasHandler Handler { get; set; }

        public AsyncPaddedStreamer PaddedStreamer { get; private set; }
        private AtlasDataLoader _dataLoader;

        // 解耦后只持有纯数据映射
        private Dictionary<(string, string), AtlasRegionRecord> _regionRecords = new Dictionary<(string, string), AtlasRegionRecord>();
        private Dictionary<string, HashSet<string>> _atlasToSpriteNames = new Dictionary<string, HashSet<string>>();

        public Texture2D runtimeAtlas;
        private AtlasPacker _atlasPacker;

        private int _atlasSize;
        private int _blockPadding;
        private TextureFormat _textureFormat;

        private List<AtlasIoContextPending> _currentIoBatch = new List<AtlasIoContextPending>();
        private struct AtlasIoContextPending
        {
            public AtlasLoadContext ctx;
            public AssemblyTask task;
        }
        private List<AtlasIoContextPending> _pendingIoRequests = new List<AtlasIoContextPending>();
        private bool _isIoCollecting = false;
        private bool _packingIo = false;
        private bool _needResort = false;

        private struct RepackTempData
        {
            public int AllocX;
            public int AllocY;
            public int TempPixelX;
            public int TempPixelY;
            public uint AllocId;
        }

        private Queue<Action> _pendingLoadsDuringRepack = new Queue<Action>();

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
            _atlasSize = cfg.atlasSize;
            _blockPadding = cfg.padding / 4;
            _textureFormat = cfg.GetPlatformTextureFormat();

            _maxBatchCount = cfg.maxBatchCount;
            _maxBatchSize = cfg.maxBatchSize;
            _watermarkMonitorInterval = cfg.watermarkCheckInterval;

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
            if (_atlasPacker == null)
            {
                _atlasPacker = gameObject.AddComponent<AtlasPacker>();
            }
            _atlasPacker.Init(_atlasSize, _blockPadding, RepackImmediate);

            PaddedStreamer = GetComponent<AsyncPaddedStreamer>();
            if (PaddedStreamer == null)
            {
                PaddedStreamer = gameObject.AddComponent<AsyncPaddedStreamer>();
            }
            PaddedStreamer.Init();

            _dataLoader = new AtlasDataLoader(PaddedStreamer);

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

                if (_hasHitLowWatermark && !_packingIo && !_atlasPacker.IsRepacking && _activeAssemblyTasks.Count == 0)
                {
                    TriggerAsyncRepack();
                }
            }
        }

        // [重构核心] 不再接收 Image 和 Sprite，只负责图集区域数据的计算与加载
        public void LoadRegion(string atlasName, string spriteName, Action<bool> onComplete)
        {
            if (_atlasPacker.IsRepacking)
            {
                _pendingLoadsDuringRepack.Enqueue(() => LoadRegion(atlasName, spriteName, onComplete));
                return;
            }

            var key = (atlasName, spriteName);

            if (!_regionRecords.TryGetValue(key, out var record))
            {
                record = new AtlasRegionRecord
                {
                    AtlasName = atlasName,
                    SpriteName = spriteName,
                    State = RegionLoadState.Loading,
                    RefCount = 0
                };
                _regionRecords[key] = record;

                _loadTaskQueue.Enqueue(key);
            }

            record.RefCount++;

            if (record.State == RegionLoadState.Loaded) onComplete?.Invoke(true);
            else if (record.State == RegionLoadState.Failed) onComplete?.Invoke(false);
            else record.PendingCallbacks.Add(onComplete);
        }

        private IEnumerator Co_ProcessLoadQueue()
        {
            while (true)
            {
                if (_atlasPacker.IsRepacking || _activeAssemblyTasks.Count > 0)
                {
                    yield return null;
                    continue;
                }

                if (_hasHitLowWatermark)
                {
                    yield return null;
                    continue;
                }

                int dispatchCount = 0;
                while (_loadTaskQueue.Count > 0 && dispatchCount < MaxConcurrentLoadTasks)
                {
                    var key = _loadTaskQueue.Dequeue();

                    if (_regionRecords.TryGetValue(key, out var record))
                    {
                        if (record.RefCount <= 0)
                        {
                            FailRecord(record);
                            _regionRecords.Remove(key);
                            continue;
                        }

                        LaunchParallelLoadAndPack(key.Item1, key.Item2);
                        dispatchCount++;
                    }
                }

                yield return null;
            }
        }

        private void LaunchParallelLoadAndPack(string atlasName, string spriteName)
        {
            var key = (atlasName, spriteName);

            if (!_dataLoader.GetSpriteInfo(atlasName, spriteName, out var info))
            {
                if (_regionRecords.TryGetValue(key, out var rec)) FailRecord(rec);
                return;
            }

            int width = info.Width;
            int height = info.Height;
            int blockW = (width + 3) / 4;
            int blockH = (height + 3) / 4;
            int allocW = blockW + _blockPadding * 2;
            int allocH = blockH + _blockPadding * 2;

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
            if (task.IsFailed) return;

            if (container == null)
            {
                HandleTaskFailed(task, "IO streaming returned null texture.");
                return;
            }

            task.IsIoReady = true;
            task.LoadedContainer = container;

            CheckAssemblyPoint(task);
        }

        private void OnPackAllocatedCallback(AssemblyTask task, PackRequestContext packResult)
        {
            if (task.IsFailed) return;

            if (!packResult.IsSuccess)
            {
                HandleTaskFailed(task, "Packer absolutely out of space.");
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
                _activeAssemblyTasks.Remove((task.AtlasName, task.SpriteName));
                ProcessFinalAssembly(task);
            }
        }

        private void HandleTaskFailed(AssemblyTask task, string reason)
        {
            if (task.IsFailed) return;
            task.IsFailed = true;

            Debug.LogError($"[AtlasManager] Parallel task aborted for {task.SpriteName}. Reason: {reason}");

            var key = (task.AtlasName, task.SpriteName);
            _activeAssemblyTasks.Remove(key);

            if (task.PackSuccess)
            {
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
            }

            if (_regionRecords.TryGetValue(key, out var record))
            {
                FailRecord(record);
            }
        }

        private void ProcessFinalAssembly(AssemblyTask task)
        {
            var key = (task.AtlasName, task.SpriteName);

            if (!_regionRecords.TryGetValue(key, out var record) || record.RefCount <= 0)
            {
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                if (record != null) _regionRecords.Remove(key);
                return;
            }

            record.PixelWidth = task.PixelWidth;
            record.PixelHeight = task.PixelHeight;
            record.AllocW = task.AllocW;
            record.AllocH = task.AllocH;
            record.AllocId = task.AllocId;
            record.AllocX = task.AllocX;
            record.AllocY = task.AllocY;

            int blockX = task.AllocX + _blockPadding;
            int blockY = task.AllocY + _blockPadding;
            int copyX = task.AllocX * 4;
            int copyY = task.AllocY * 4;
            int copyW = task.AllocW * 4;
            int copyH = task.AllocH * 4;
            int pixelX = blockX * 4;
            int pixelY = blockY * 4;

            Graphics.CopyTexture(task.LoadedContainer, 0, 0, 0, 0, copyW, copyH, runtimeAtlas, 0, 0, copyX, copyY);

            record.State = RegionLoadState.Loaded;

            if (!_atlasToSpriteNames.ContainsKey(task.AtlasName))
                _atlasToSpriteNames[task.AtlasName] = new HashSet<string>();
            _atlasToSpriteNames[task.AtlasName].Add(task.SpriteName);

            // [重构] 触发外部 Handler 回调构造Sprite实体
            Rect rect = new Rect(pixelX, pixelY, task.PixelWidth, task.PixelHeight);
            Handler?.OnDataLoaded(task.AtlasName, task.SpriteName, runtimeAtlas, rect);

            CheckHighWatermark();

            var callbacks = record.PendingCallbacks.ToList();
            record.PendingCallbacks.Clear();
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
                if (_atlasPacker.IsRepacking || _pendingIoRequests.Count == 0)
                {
                    yield return null;
                    continue;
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
                int currentCount = 0;
                long currentSize = 0;

                while (_pendingIoRequests.Count > 0)
                {
                    var pendingObj = _pendingIoRequests[0];
                    if (pendingObj.task.IsFailed)
                    {
                        _pendingIoRequests.RemoveAt(0);
                        continue;
                    }

                    currentIoSubBatch.Add(pendingObj.ctx);
                    currentCount++;

                    long itemSize = 0;
                    if (_dataLoader.GetSpriteInfo(pendingObj.ctx.atlasName, pendingObj.ctx.spriteName, out var info))
                    {
                        itemSize = info.Length;
                    }
                    currentSize += itemSize;
                    _pendingIoRequests.RemoveAt(0);

                    if (currentCount >= _maxBatchCount || currentSize >= _maxBatchSize)
                    {
                        DispatchIoBatch(new List<AtlasLoadContext>(currentIoSubBatch));
                        currentIoSubBatch.Clear();
                        currentCount = 0;
                        currentSize = 0;
                        while (_isIoCollecting) yield return null;
                    }
                }

                if (currentIoSubBatch.Count > 0)
                {
                    DispatchIoBatch(currentIoSubBatch);
                    while (_isIoCollecting) yield return null;
                }

                if (_pendingIoRequests.Count == 0)
                    _packingIo = false;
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
                    if (_activeAssemblyTasks.TryGetValue(key, out var task) && !task.IsIoReady && !task.IsFailed)
                    {
                        HandleTaskFailed(task, "IO Batch finalized without setting Ready flag.");
                    }
                }
                _isIoCollecting = false;
            });
        }

        public void ReleaseRegion(string atlasName, string spriteName)
        {
            var key = (atlasName, spriteName);
            if (_regionRecords.TryGetValue(key, out var record))
            {
                record.RefCount--;

                if (record.RefCount <= 0)
                {
                    if (_activeAssemblyTasks.TryGetValue(key, out var task))
                    {
                        task.IsFailed = true;
                        _activeAssemblyTasks.Remove(key);
                        if (task.PackSuccess) _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                    }

                    if (record.State == RegionLoadState.Loaded)
                    {
                        FreeRegionData(record, key);
                    }
                    else if (record.State == RegionLoadState.Failed)
                    {
                        _regionRecords.Remove(key);
                    }
                }
            }
        }

        private void FreeRegionData(AtlasRegionRecord record, (string, string) key)
        {
            // [重构] 通知外部卸载对应组件实体
            Handler?.OnDataReleased(record.AtlasName, record.SpriteName);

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
            float ratio = (float)_atlasPacker.AllocatedArea / _atlasPacker.TotalArea;
            if (ratio >= HighWatermark)
            {
                _hasHitHighWatermark = true;
            }
        }

        private void CheckLowWatermark()
        {
            if (!_hasHitHighWatermark || _atlasPacker.IsRepacking) return;

            float ratio = (float)_atlasPacker.AllocatedArea / _atlasPacker.TotalArea;
            if (ratio <= LowWatermark)
            {
                Debug.Log($"[AtlasManager] Hit Low Watermark ({ratio:P0}).");
                _hasHitLowWatermark = true;
            }
        }

        private void TriggerAsyncRepack()
        {
            Debug.Log("Triggering Async Repack.");
            _hasHitHighWatermark = false;
            _hasHitLowWatermark = false;
            StartCoroutine(Co_RepackAsync());
        }

        public void RepackImmediate()
        {
            if (_atlasPacker.IsRepacking) return;

            if (_activeAssemblyTasks.Count > 0 || _pendingIoRequests.Count > 0 || _isIoCollecting)
            {
                Debug.LogWarning("[AtlasManager] Cannot execute RepackImmediate while IO/Pack tasks are in-flight! Aborting.");
                return;
            }

            _atlasPacker.SetRepackState(true);

            long startTime = System.Diagnostics.Stopwatch.GetTimestamp();

            var activeRecords = GetSortedActiveRecords();
            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true);
            newAtlas.name = $"GlobalRuntimeAtlas_{GetInstanceID()}";

            IBinPacker newPacker = _atlasPacker.CreateNewPackerInstance(_atlasSize);
            long newAllocatedArea = 0;

            Dictionary<AtlasRegionRecord, RepackTempData> repackMap = new Dictionary<AtlasRegionRecord, RepackTempData>();

            foreach (var record in activeRecords)
            {
                if (record.RefCount <= 0) continue;

                if (newPacker.Allocate(record.AllocW, record.AllocH, out int allocX, out int allocY, out uint allocId))
                {
                    repackMap[record] = CopyRecordToNewAtlas(record, newAtlas, allocX, allocY, allocId);
                    newAllocatedArea += (long)(record.AllocW * 4) * (record.AllocH * 4);
                }
                else
                {
                    Debug.LogError($"[AtlasManager] Immediate Repack Failed to fit {record.SpriteName}!");
                }
            }

            SwapAtlas(newAtlas, newPacker, newAllocatedArea, activeRecords, repackMap);

            _atlasPacker.SetRepackState(false);
            FlushPendingLoads();

            long elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - startTime) / 10000;
            Debug.Log($"[AtlasManager] Immediate Repack Complete in {elapsedMs}ms.");
        }

        private IEnumerator Co_RepackAsync()
        {
            while (_activeAssemblyTasks.Count > 0 || _pendingIoRequests.Count > 0 || _isIoCollecting)
            {
                yield return null;
            }

            _atlasPacker.SetRepackState(true);

            var activeRecords = GetSortedActiveRecords();
            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true);
            newAtlas.name = $"GlobalRuntimeAtlas_{GetInstanceID()}";

            IBinPacker newPacker = _atlasPacker.CreateNewPackerInstance(_atlasSize);
            long newAllocatedArea = 0;
            int processedCount = 0;

            Dictionary<AtlasRegionRecord, RepackTempData> repackMap = new Dictionary<AtlasRegionRecord, RepackTempData>();

            foreach (var record in activeRecords)
            {
                if (record.RefCount <= 0) continue;

                if (newPacker.Allocate(record.AllocW, record.AllocH, out int allocX, out int allocY, out uint allocId))
                {
                    repackMap[record] = CopyRecordToNewAtlas(record, newAtlas, allocX, allocY, allocId);
                    newAllocatedArea += (long)(record.AllocW * 4) * (record.AllocH * 4);
                }

                processedCount++;
                if (processedCount >= AsyncRepackProcessPerFrame)
                {
                    processedCount = 0;
                    yield return null;
                }
            }

            SwapAtlas(newAtlas, newPacker, newAllocatedArea, activeRecords, repackMap);
            _atlasPacker.SetRepackState(false);

            FlushPendingLoads();

            Debug.Log("[AtlasManager] Async Repack Complete.");
        }

        private RepackTempData CopyRecordToNewAtlas(AtlasRegionRecord record, Texture2D newAtlas, int newAllocX, int newAllocY, uint newAllocId)
        {
            int copyX = newAllocX * 4;
            int copyY = newAllocY * 4;
            int copyW = record.AllocW * 4;
            int copyH = record.AllocH * 4;

            int oldPixelX = record.AllocX * 4;
            int oldPixelY = record.AllocY * 4;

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

        private List<AtlasRegionRecord> GetSortedActiveRecords()
        {
            var list = new List<AtlasRegionRecord>();
            foreach (var kvp in _regionRecords)
            {
                if (kvp.Value.State == RegionLoadState.Loaded && kvp.Value.RefCount > 0)
                {
                    list.Add(kvp.Value);
                }
            }
            list.Sort((a, b) => b.PixelHeight.CompareTo(a.PixelHeight) != 0 ?
                                b.PixelHeight.CompareTo(a.PixelHeight) :
                                b.PixelWidth.CompareTo(a.PixelWidth));
            return list;
        }

        private void SwapAtlas(Texture2D newAtlas, IBinPacker newPacker, long newAllocatedArea, List<AtlasRegionRecord> recordsSnapshot, Dictionary<AtlasRegionRecord, RepackTempData> repackMap)
        {
            _atlasPacker.ReplacePackerInstance(newPacker, newAllocatedArea);

            Texture2D oldAtlas = runtimeAtlas;
            runtimeAtlas = newAtlas;

#if UNITY_EDITOR
            AtlasDebugCanvas.UpdateTexture(runtimeAtlas);
#endif

            foreach (var record in recordsSnapshot)
            {
                if (!repackMap.TryGetValue(record, out var tempData)) continue;

                if (record.RefCount <= 0)
                {
                    _atlasPacker.Free(tempData.AllocId, record.AllocW, record.AllocH);
                    continue;
                }

                record.AllocX = tempData.AllocX;
                record.AllocY = tempData.AllocY;
                record.TempPixelX = tempData.TempPixelX;
                record.TempPixelY = tempData.TempPixelY;
                record.AllocId = tempData.AllocId;

                // [重构] 通知外部图集更新坐标进行重新网格挂载
                Rect rect = new Rect(record.TempPixelX, record.TempPixelY, record.PixelWidth, record.PixelHeight);
                Handler?.OnDataRepacked(record.AtlasName, record.SpriteName, runtimeAtlas, rect);
            }

            Destroy(oldAtlas);
        }

        private void FlushPendingLoads()
        {
            while (_pendingLoadsDuringRepack.Count > 0)
            {
                _pendingLoadsDuringRepack.Dequeue()?.Invoke();
            }
        }

        public List<string> GetDataList(string atlasName)
        {
            if (_atlasToSpriteNames.TryGetValue(atlasName, out var set)) return set.ToList();
            return null;
        }

        private void OnDestroy()
        {
            _regionRecords.Clear();
            _atlasToSpriteNames.Clear();
            _activeAssemblyTasks.Clear();
            _pendingIoRequests.Clear();
            _pendingLoadsDuringRepack.Clear();
            _loadTaskQueue.Clear();
        }

        public void FreeAll()
        {
            _atlasPacker.FreeAll();
            _regionRecords.Clear();
            _atlasToSpriteNames.Clear();
            _activeAssemblyTasks.Clear();
            _pendingIoRequests.Clear();
            _pendingLoadsDuringRepack.Clear();
            _loadTaskQueue.Clear();
            _hasHitHighWatermark = false;
        }
    }
}