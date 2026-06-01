using CK.RuntimePacker;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Runtime
{
    public enum SpriteLoadState
    {
        Loading,
        Loaded,
        Failed
    }

    public class SpriteRecord
    {
        public string AtlasName;
        public string SpriteName;
        public Sprite SpriteInstance;
        public int RefCount;
        public SpriteLoadState State;
        public List<Action<Sprite>> PendingCallbacks = new List<Action<Sprite>>();

        public int PixelWidth;
        public int PixelHeight;
        public int AllocW;
        public int AllocH;
        public int AllocX;
        public int AllocY;
        public uint AllocId;

        public int TempPixelX;
        public int TempPixelY;

        public HashSet<Image> ActiveImages = new HashSet<Image>();

        public Action<Sprite, Sprite> OnSpriteReplaced;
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

    public class AtlasManager : MonoBehaviour
    {
        public static AtlasManager Instance { get; private set; }

        private Dictionary<(string, string), SpriteRecord> _spriteRecords = new Dictionary<(string, string), SpriteRecord>();
        private Dictionary<string, HashSet<string>> _atlasToSpriteNames = new Dictionary<string, HashSet<string>>();
        private Dictionary<int, (string, string)> _spriteIdToKey = new Dictionary<int, (string, string)>();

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

        // [优化 1]：排队系统配置参数与队列定义
        [Header("Load Queue Settings")]
        public int MaxConcurrentLoadTasks = 50; // 单批次下发阈值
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

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else
            {
                Destroy(gameObject);
                return;
            }

            var cfg = DynamicAtlasConfig.Default;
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
                runtimeAtlas.name = "GlobalRuntimeAtlas";
            }

#if UNITY_EDITOR
            AtlasDebugCanvas.Create(runtimeAtlas, _atlasSize);
#endif

            GameObject packerGo = new GameObject("AtlasPacker_Component");
            packerGo.transform.SetParent(transform);
            _atlasPacker = packerGo.AddComponent<AtlasPacker>();
            _atlasPacker.Init(_atlasSize, _blockPadding);

            AtlasDataLoader.Init();
            StartCoroutine(Co_ProcessIoBatch());
            StartCoroutine(Co_WatermarkMonitor());

            // [优化 2]：启动排队系统消费协程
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

        public void LoadSprite(string atlasName, string spriteName, Image image, Action callBack = null)
        {
            var key = (atlasName, spriteName);

            LoadSprite(atlasName, spriteName, (sprite) =>
            {
                if (image == null)
                {
                    if (sprite != null) ReleaseSprite(sprite);
                    return;
                }

                if (sprite != null)
                {
                    if (image.sprite != null && image.sprite != sprite && image.sprite.texture == runtimeAtlas)
                    {
                        ReleaseSprite(image.sprite, image);
                    }

                    image.sprite = sprite;

                    if (_spriteRecords.TryGetValue(key, out var record))
                    {
                        record.ActiveImages.RemoveWhere(img => img == null);
                        record.ActiveImages.Add(image);
                    }
                }
                else
                {
                    Debug.LogError($"Sprite not found or failed to load: {atlasName}/{spriteName}");
                }

                callBack?.Invoke();
            });
        }

        private void LoadSprite(string atlasName, string spriteName, Action<Sprite> onComplete)
        {
            if (_atlasPacker.IsRepacking)
            {
                _pendingLoadsDuringRepack.Enqueue(() => LoadSprite(atlasName, spriteName, onComplete));
                return;
            }

            var key = (atlasName, spriteName);

            if (!_spriteRecords.TryGetValue(key, out var record))
            {
                record = new SpriteRecord
                {
                    AtlasName = atlasName,
                    SpriteName = spriteName,
                    State = SpriteLoadState.Loading,
                    RefCount = 0
                };
                _spriteRecords[key] = record;

                // [优化 3]：不再直接瞬间下发导致并发爆满，而是将请求推入缓存队列
                _loadTaskQueue.Enqueue(key);
            }

            record.RefCount++;

            if (record.State == SpriteLoadState.Loaded) onComplete?.Invoke(record.SpriteInstance);
            else if (record.State == SpriteLoadState.Failed) onComplete?.Invoke(null);
            else record.PendingCallbacks.Add(onComplete);
        }

        // [优化 4]：新增排队系统核心协程
        private IEnumerator Co_ProcessLoadQueue()
        {
            while (true)
            {
                // 屏障拦截 1：如果正在重排，或者当前批次仍有会师任务在途（保证严格的一批一批执行），则等待
                if (_atlasPacker.IsRepacking || _activeAssemblyTasks.Count > 0)
                {
                    yield return null;
                    continue;
                }

                // 屏障拦截 2：如果已经触发了水位线警告，说明图集已高度碎片化急需重排。
                // 挂起新批次下发，把执行权让给 Monitor 协程，让它发现 _activeAssemblyTasks 为 0 后顺利触发 Repack。
                if (_hasHitLowWatermark)
                {
                    yield return null;
                    continue;
                }

                int dispatchCount = 0;
                while (_loadTaskQueue.Count > 0 && dispatchCount < MaxConcurrentLoadTasks)
                {
                    var key = _loadTaskQueue.Dequeue();

                    if (_spriteRecords.TryGetValue(key, out var record))
                    {
                        // 隐性防御拦截：如果该图片在排队等待期间，外部的引用就被释放了(RefCount <= 0)
                        // 直接终止分配流程，释放占用记录，从而节省极大的图集无用 Alloc 开销。
                        if (record.RefCount <= 0)
                        {
                            FailRecord(record);
                            _spriteRecords.Remove(key);
                            continue;
                        }

                        // 真正推给底层系统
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

            if (!AtlasDataLoader.GetSpriteInfo(atlasName, spriteName, out var info))
            {
                if (_spriteRecords.TryGetValue(key, out var rec)) FailRecord(rec);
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

            if (_spriteRecords.TryGetValue(key, out var record))
            {
                FailRecord(record);
            }
        }

        private void ProcessFinalAssembly(AssemblyTask task)
        {
            var key = (task.AtlasName, task.SpriteName);

            if (!_spriteRecords.TryGetValue(key, out var record) || record.RefCount <= 0)
            {
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                if (record != null) _spriteRecords.Remove(key);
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

            Rect rect = new Rect(pixelX, pixelY, task.PixelWidth, task.PixelHeight);
            Sprite sprite = Sprite.Create(runtimeAtlas, rect, new Vector2(0.5f, 0.5f), 100.0f, 0, SpriteMeshType.FullRect);
            sprite.name = task.SpriteName;

            record.SpriteInstance = sprite;
            record.State = SpriteLoadState.Loaded;
            _spriteIdToKey[sprite.GetInstanceID()] = key;

            if (!_atlasToSpriteNames.ContainsKey(task.AtlasName))
                _atlasToSpriteNames[task.AtlasName] = new HashSet<string>();
            _atlasToSpriteNames[task.AtlasName].Add(task.SpriteName);

            CheckHighWatermark();

            var callbacks = record.PendingCallbacks.ToList();
            record.PendingCallbacks.Clear();
            foreach (var cb in callbacks) cb?.Invoke(sprite);
        }

        private void FailRecord(SpriteRecord record)
        {
            record.State = SpriteLoadState.Failed;
            var callbacks = record.PendingCallbacks.ToList();
            record.PendingCallbacks.Clear();
            foreach (var cb in callbacks) cb?.Invoke(null);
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
                    if (AtlasDataLoader.GetSpriteInfo(pendingObj.ctx.atlasName, pendingObj.ctx.spriteName, out var info))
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
            AtlasDataLoader.Load(batch, () =>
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

        public void ReleaseSprite(string atlasName, string spriteName, Image image = null)
        {
            ReleaseSpriteByKey((atlasName, spriteName), image);
        }

        public void ReleaseSprite(Sprite sprite, Image image = null)
        {
            if (sprite == null || sprite.texture != runtimeAtlas) return;

            if (_spriteIdToKey.TryGetValue(sprite.GetInstanceID(), out var key))
            {
                ReleaseSpriteByKey(key, image);
            }
        }

        private void ReleaseSpriteByKey((string, string) key, Image image = null)
        {
            if (_spriteRecords.TryGetValue(key, out var record))
            {
                if (image != null)
                {
                    record.ActiveImages.Remove(image);
                }

                record.RefCount--;

                if (record.RefCount <= 0)
                {
                    if (_activeAssemblyTasks.TryGetValue(key, out var task))
                    {
                        task.IsFailed = true;
                        _activeAssemblyTasks.Remove(key);
                        if (task.PackSuccess) _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                    }

                    if (record.State == SpriteLoadState.Loaded)
                    {
                        FreeSpriteData(record, key);
                    }
                    else if (record.State == SpriteLoadState.Failed)
                    {
                        _spriteRecords.Remove(key);
                    }
                }
            }
        }

        private void FreeSpriteData(SpriteRecord record, (string, string) key)
        {
            Sprite sprite = record.SpriteInstance;
            if (sprite != null)
            {
                _atlasPacker.Free(record.AllocId, record.AllocW, record.AllocH);
                _spriteIdToKey.Remove(sprite.GetInstanceID());
                Destroy(sprite);
            }

            _spriteRecords.Remove(key);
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
            newAtlas.name = "GlobalRuntimeAtlas";

            IBinPacker newPacker = _atlasPacker.CreateNewPackerInstance(_atlasSize);
            long newAllocatedArea = 0;

            Dictionary<SpriteRecord, RepackTempData> repackMap = new Dictionary<SpriteRecord, RepackTempData>();

            foreach (var record in activeRecords)
            {
                if (record.RefCount <= 0) continue;
                if (record.SpriteInstance == null || record.SpriteInstance.texture == null) continue;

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
            newAtlas.name = "GlobalRuntimeAtlas";

            IBinPacker newPacker = _atlasPacker.CreateNewPackerInstance(_atlasSize);
            long newAllocatedArea = 0;
            int processedCount = 0;

            Dictionary<SpriteRecord, RepackTempData> repackMap = new Dictionary<SpriteRecord, RepackTempData>();

            foreach (var record in activeRecords)
            {
                if (record.RefCount <= 0) continue;
                if (record.SpriteInstance == null || record.SpriteInstance.texture == null) continue;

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

        private RepackTempData CopyRecordToNewAtlas(SpriteRecord record, Texture2D newAtlas, int newAllocX, int newAllocY, uint newAllocId)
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

        private List<SpriteRecord> GetSortedActiveRecords()
        {
            var list = new List<SpriteRecord>();
            foreach (var kvp in _spriteRecords)
            {
                if (kvp.Value.State == SpriteLoadState.Loaded && kvp.Value.RefCount > 0)
                {
                    list.Add(kvp.Value);
                }
            }
            list.Sort((a, b) => b.PixelHeight.CompareTo(a.PixelHeight) != 0 ?
                                b.PixelHeight.CompareTo(a.PixelHeight) :
                                b.PixelWidth.CompareTo(a.PixelWidth));
            return list;
        }

        private void SwapAtlas(Texture2D newAtlas, IBinPacker newPacker, long newAllocatedArea, List<SpriteRecord> recordsSnapshot, Dictionary<SpriteRecord, RepackTempData> repackMap)
        {
            _atlasPacker.ReplacePackerInstance(newPacker, newAllocatedArea);

            Texture2D oldAtlas = runtimeAtlas;
            runtimeAtlas = newAtlas;

#if UNITY_EDITOR
            AtlasDebugCanvas.UpdateTexture(runtimeAtlas);
#endif

            _spriteIdToKey.Clear();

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

                Sprite oldSprite = record.SpriteInstance;
                if (oldSprite == null || oldSprite.texture == null) continue;

                Vector2 pivot = new Vector2(0.5f, 0.5f);
                if (oldSprite.rect.width > 0 && oldSprite.rect.height > 0)
                {
                    pivot = new Vector2(
                        oldSprite.pivot.x / oldSprite.rect.width,
                        oldSprite.pivot.y / oldSprite.rect.height
                    );
                }
                float ppu = oldSprite.pixelsPerUnit;
                Vector4 border = oldSprite.border;

                Rect rect = new Rect(record.TempPixelX, record.TempPixelY, record.PixelWidth, record.PixelHeight);

                Sprite newSprite = Sprite.Create(
                    runtimeAtlas, rect, pivot, ppu, 0, SpriteMeshType.FullRect, border
                );
                newSprite.name = record.SpriteName;

                _spriteIdToKey[newSprite.GetInstanceID()] = (record.AtlasName, record.SpriteName);
                record.SpriteInstance = newSprite;

                record.ActiveImages.RemoveWhere(img => img == null);
                foreach (var img in record.ActiveImages)
                {
                    img.sprite = newSprite;
                    img.SetAllDirty();
                }

                record.OnSpriteReplaced?.Invoke(oldSprite, newSprite);

                Destroy(oldSprite);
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

        public Sprite GetSprite(string atlasName, string spriteName)
        {
            var key = (atlasName, spriteName);
            if (_spriteRecords.TryGetValue(key, out var record) && record.State == SpriteLoadState.Loaded)
            {
                return record.SpriteInstance;
            }
            return null;
        }

        private void OnDestroy()
        {
            _spriteRecords.Clear();
            _spriteIdToKey.Clear();
            _atlasToSpriteNames.Clear();
            _activeAssemblyTasks.Clear();
            _pendingIoRequests.Clear();
            _pendingLoadsDuringRepack.Clear();
            _loadTaskQueue.Clear(); // [优化清理]
        }

        public void FreeAll()
        {
            _atlasPacker.FreeAll();
            _spriteRecords.Clear();
            _spriteIdToKey.Clear();
            _atlasToSpriteNames.Clear();
            _activeAssemblyTasks.Clear();
            _pendingIoRequests.Clear();
            _pendingLoadsDuringRepack.Clear();
            _loadTaskQueue.Clear(); // [优化清理]
            _hasHitHighWatermark = false;
        }
    }
}