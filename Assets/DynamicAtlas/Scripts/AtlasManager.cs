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
    }

    /// <summary>
    /// 核心改造点 4 & 5：双端任务组装载体，记录IO与Pack的独立完成状态
    /// </summary>
    public class AssemblyTask
    {
        public string AtlasName;
        public string SpriteName;

        // IO 侧数据
        public bool IsIoReady = false;
        public Texture2D LoadedContainer;
        public int PixelWidth;
        public int PixelHeight;

        // Pack 侧数据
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
        private AtlasPacker _atlasPacker; // 替换原有的 _rectPacker

        private int _atlasSize;
        private int _blockPadding;
        private TextureFormat _textureFormat;

        // 加载队列管理
        private List<AtlasIoContextPending> _currentIoBatch = new List<AtlasIoContextPending>(); // 仅存IO队列
        private struct AtlasIoContextPending
        {
            public AtlasLoadContext ctx;
            public AssemblyTask task;
        }
        private List<AtlasIoContextPending> _pendingIoRequests = new List<AtlasIoContextPending>();
        private bool _isIoCollecting = false;
        private bool _packingIo = false;
        private bool _needResort = false;

        [Header("Repack Settings (Override)")]
        [Range(0f, 1f)] public float HighWatermark = 0.75f;
        [Range(0f, 1f)] public float LowWatermark = 0.25f;
        public int AsyncRepackProcessPerFrame = 20;

        private bool _hasHitHighWatermark = false;
        private bool _hasHitLowWatermark = false;

        private int _maxBatchCount = 50;
        private long _maxBatchSize = 1024 * 1024;
        private float _watermarkMonitorInterval = 1.0f;

        // 跟踪正在进行的会师任务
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

            // 初始化新增的 Packer 组件
            GameObject packerGo = new GameObject("AtlasPacker_Component");
            packerGo.transform.SetParent(transform);
            _atlasPacker = packerGo.AddComponent<AtlasPacker>();
            _atlasPacker.Init(_atlasSize, _blockPadding);

            AtlasDataLoader.Init();
            StartCoroutine(Co_ProcessIoBatch());
            StartCoroutine(Co_WatermarkMonitor());
        }

        private IEnumerator Co_WatermarkMonitor()
        {
            var wait = new WaitForSeconds(_watermarkMonitorInterval);
            while (true)
            {
                yield return wait;
                CheckLowWatermark();
                if (_hasHitLowWatermark && !_packingIo && !_atlasPacker.IsRepacking)
                {
                    TriggerAsyncRepack();
                }
            }
        }

        // ==========================================
        // 对外接口：加载与卸载
        // ==========================================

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

                // 核心改造点 3：发起双端齐步走任务
                LaunchParallelLoadAndPack(atlasName, spriteName);
            }

            record.RefCount++;

            if (record.State == SpriteLoadState.Loaded) onComplete?.Invoke(record.SpriteInstance);
            else if (record.State == SpriteLoadState.Failed) onComplete?.Invoke(null);
            else record.PendingCallbacks.Add(onComplete);
        }

        /// <summary>
        /// 核心改造点 1 & 3：并行发起 IO 请求与 Packer 请求
        /// </summary>
        private void LaunchParallelLoadAndPack(string atlasName, string spriteName)
        {
            var key = (atlasName, spriteName);

            // 如果获取不到元数据，直接宣告失败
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

            // 任务通道 A：投递到 IO 缓冲队列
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

            // 任务通道 B：直接投递给 AtlasPacker 请求分帧打包
            _atlasPacker.RequestPack(atlasName, spriteName, allocW, allocH, (packResult) => OnPackAllocatedCallback(task, packResult));
        }

        // ==========================================
        // 核心改造点 5：双端独立回调与会师处理
        // ==========================================

        private void OnIoLoadedCallback(AssemblyTask task, Texture2D container)
        {
            // 如果任务已经被判定失败（例如Pack侧彻底没空间了），直接丢弃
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

        /// <summary>
        /// 会师检查点：判断双端是否全部完成
        /// </summary>
        private void CheckAssemblyPoint(AssemblyTask task)
        {
            if (task.IsBothReady)
            {
                _activeAssemblyTasks.Remove((task.AtlasName, task.SpriteName));
                ProcessFinalAssembly(task);
            }
        }

        /// <summary>
        /// 核心改造点 6：鲁棒性处理。任意一端失败，需清理另一端的残留占用
        /// </summary>
        private void HandleTaskFailed(AssemblyTask task, string reason)
        {
            if (task.IsFailed) return;
            task.IsFailed = true;

            Debug.LogError($"[AtlasManager] Parallel task aborted for {task.SpriteName}. Reason: {reason}");

            var key = (task.AtlasName, task.SpriteName);
            _activeAssemblyTasks.Remove(key);

            // 如果 Pack 侧之前已经分配成功了，需回退释放内存块
            if (task.PackSuccess)
            {
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
            }

            if (_spriteRecords.TryGetValue(key, out var record))
            {
                FailRecord(record);
            }
        }

        /// <summary>
        /// 核心改造点 4：双边完成后的最终组装阶段
        /// </summary>
        private void ProcessFinalAssembly(AssemblyTask task)
        {
            var key = (task.AtlasName, task.SpriteName);

            // 边界检查：加载过程中UI可能被完全销毁并触发了 Release 导致记录被清空
            if (!_spriteRecords.TryGetValue(key, out var record) || record.RefCount <= 0)
            {
                // 自动执行垃圾回收占用
                _atlasPacker.Free(task.AllocId, task.AllocW, task.AllocH);
                if (record != null) _spriteRecords.Remove(key);
                return;
            }

            // 记录最终物理信息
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

            // 执行 GPU 拷贝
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

        // ==========================================
        // IO 批处理派发逻辑 (仅处理 IO 任务)
        // ==========================================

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
                    // 如果任务在缓冲期间已经失败，直接跳过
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
                    // 检查是否发生中途异常终止
                    if (_activeAssemblyTasks.TryGetValue(key, out var task) && !task.IsIoReady && !task.IsFailed)
                    {
                        // 说明回调层没收到有效贴图，触发失败逻辑
                        HandleTaskFailed(task, "IO Batch finalized without setting Ready flag.");
                    }
                }
                _isIoCollecting = false;
            });
        }

        // ==========================================
        // 资源释放逻辑
        // ==========================================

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
                    // 若图片此时还在双端齐步走的“等待组装”池中，标记失败，丢弃后续操作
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
                // 交由 AtlasPacker 回收空间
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

        // ==========================================
        // 重排机制同步适配 (委托给 AtlasPacker 协调)
        // ==========================================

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
            _atlasPacker.SetRepackState(true);

            long startTime = System.Diagnostics.Stopwatch.GetTimestamp();

            var activeRecords = GetSortedActiveRecords();
            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true);
            newAtlas.name = "GlobalRuntimeAtlas";

            IBinPacker newPacker = _atlasPacker.CreateNewPackerInstance(_atlasSize);
            long newAllocatedArea = 0;

            foreach (var record in activeRecords)
            {
                if (newPacker.Allocate(record.AllocW, record.AllocH, out int allocX, out int allocY, out uint allocId))
                {
                    CopyRecordToNewAtlas(record, newAtlas, allocX, allocY, allocId);
                    newAllocatedArea += (long)(record.AllocW * 4) * (record.AllocH * 4);
                }
                else
                {
                    Debug.LogError($"[AtlasManager] Immediate Repack Failed to fit {record.SpriteName}!");
                }
            }

            SwapAtlas(newAtlas, newPacker, newAllocatedArea, activeRecords);

            _atlasPacker.SetRepackState(false);
            long elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - startTime) / 10000;
            Debug.Log($"[AtlasManager] Immediate Repack Complete in {elapsedMs}ms.");
        }

        private IEnumerator Co_RepackAsync()
        {
            _atlasPacker.SetRepackState(true);

            var activeRecords = GetSortedActiveRecords();
            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true);
            newAtlas.name = "GlobalRuntimeAtlas";

            IBinPacker newPacker = _atlasPacker.CreateNewPackerInstance(_atlasSize);
            long newAllocatedArea = 0;

            int processedCount = 0;

            foreach (var record in activeRecords)
            {
                if (record.RefCount <= 0) continue;

                if (newPacker.Allocate(record.AllocW, record.AllocH, out int allocX, out int allocY, out uint allocId))
                {
                    CopyRecordToNewAtlas(record, newAtlas, allocX, allocY, allocId);
                    newAllocatedArea += (long)(record.AllocW * 4) * (record.AllocH * 4);
                }

                processedCount++;
                if (processedCount >= AsyncRepackProcessPerFrame)
                {
                    processedCount = 0;
                    yield return null;
                }
            }

            SwapAtlas(newAtlas, newPacker, newAllocatedArea, activeRecords);
            _atlasPacker.SetRepackState(false);
            Debug.Log("[AtlasManager] Async Repack Complete.");
        }

        private void CopyRecordToNewAtlas(SpriteRecord record, Texture2D newAtlas, int newAllocX, int newAllocY, uint newAllocId)
        {
            int copyX = newAllocX * 4;
            int copyY = newAllocY * 4;
            int copyW = record.AllocW * 4;
            int copyH = record.AllocH * 4;

            int oldPixelX = record.AllocX * 4;
            int oldPixelY = record.AllocY * 4;

            Graphics.CopyTexture(runtimeAtlas, 0, 0, oldPixelX, oldPixelY, copyW, copyH, newAtlas, 0, 0, copyX, copyY);

            record.AllocX = newAllocX;
            record.AllocY = newAllocY;
            record.TempPixelX = (newAllocX + _blockPadding) * 4;
            record.TempPixelY = (newAllocY + _blockPadding) * 4;
            record.AllocId = newAllocId;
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

        private void SwapAtlas(Texture2D newAtlas, IBinPacker newPacker, long newAllocatedArea, List<SpriteRecord> recordsSnapshot)
        {
            // 更新 Packer 的底层句柄
            _atlasPacker.ReplacePackerInstance(newPacker, newAllocatedArea);

            Texture2D oldAtlas = runtimeAtlas;
            runtimeAtlas = newAtlas;

#if UNITY_EDITOR
            AtlasDebugCanvas.UpdateTexture(runtimeAtlas);
#endif

            _spriteIdToKey.Clear();

            foreach (var record in recordsSnapshot)
            {
                if (record.RefCount <= 0) continue;

                Sprite oldSprite = record.SpriteInstance;
                if (oldSprite == null) continue;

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

                Destroy(oldSprite);
            }

            Destroy(oldAtlas);
        }

        // ==========================================
        // 生命周期与辅助接口
        // ==========================================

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
        }

        public void FreeAll()
        {
            _atlasPacker.FreeAll();
            _spriteRecords.Clear();
            _spriteIdToKey.Clear();
            _atlasToSpriteNames.Clear();
            _activeAssemblyTasks.Clear();
            _pendingIoRequests.Clear();
            _hasHitHighWatermark = false;
        }
    }
}