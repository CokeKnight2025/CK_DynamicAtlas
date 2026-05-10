using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;
using CK.DynamicAtlas.Runtime;
using CK.RuntimePacker;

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

        // --- 重排机制专用变量 ---

        // 记录原始像素尺寸（用于重排时的降序排列）
        public int PixelWidth;
        public int PixelHeight;

        // 记录分配在 RectPacker 中的块尺寸（包含 Padding）
        public int AllocW;
        public int AllocH;

        // --- 新增：严格记录整数块坐标，防止浮点精度丢失 ---
        public int AllocX;
        public int AllocY;

        public uint AllocId;

        // 暂存异步重排期间分配的新坐标，等待 Swap 阶段生成新 Sprite
        public int TempPixelX;
        public int TempPixelY;

        // 追踪所有正在使用该 Sprite 的 Image 组件，重排完成后自动替换
        public HashSet<Image> ActiveImages = new HashSet<Image>();
    }

    public class AtlasManager : MonoBehaviour
    {
        // ==========================================
        // 核心数据结构与单例
        // ==========================================
        public static AtlasManager Instance { get; private set; }

        // 【优化】使用 ValueTuple (string, string) 作为 Key，消除装箱和字符串拼接的 GC
        private Dictionary<(string, string), SpriteRecord> _spriteRecords = new Dictionary<(string, string), SpriteRecord>();
        private Dictionary<string, HashSet<string>> _atlasToSpriteNames = new Dictionary<string, HashSet<string>>();
        // 【优化】反向查找同样使用元组
        private Dictionary<int, (string, string)> _spriteIdToKey = new Dictionary<int, (string, string)>();

        public Texture2D runtimeAtlas;
        private IBinPacker _rectPacker;

        // Config-based runtime parameters (cached for hot-path access)
        private int _atlasSize;
        private int _blockPadding;
        private TextureFormat _textureFormat;

        // ==========================================
        // 加载队列与状态控制
        // ==========================================
        private List<AtlasLoadContext> _currentBatch = new List<AtlasLoadContext>();
        private bool _isCollecting = false;
        private bool _packing = false;
        private bool _needResort = false;

        // ==========================================
        // 重排与水位线配置 (可从 Config 覆盖，Inspector 值仅作运行时覆盖)
        // ==========================================
        [Header("Repack Settings (Override)")]
        [Range(0f, 1f)] public float HighWatermark = 0.75f; // 高水位线 (默认 3/4)
        [Range(0f, 1f)] public float LowWatermark = 0.25f;  // 低水位线触发重排 (默认 1/4)
        public int AsyncRepackProcessPerFrame = 20;         // 异步重排时每帧拷贝的图片数量

        private bool _isRepacking = false;
        private long _totalArea;
        private long _allocatedArea = 0;
        private bool _hasHitHighWatermark = false;
        private bool _hasHitLowWatermark = false;

        // Config-driven batch limits
        private int _maxBatchCount = 50;
        private long _maxBatchSize = 1024 * 1024;
        private float _watermarkMonitorInterval = 1.0f;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else
            {
                Destroy(gameObject);
                return;
            }

            // Load config
            var cfg = DynamicAtlasConfig.Default;
            _atlasSize = cfg.atlasSize;
            _blockPadding = cfg.padding / 4; // blocks
            _textureFormat = cfg.GetPlatformTextureFormat();
            _totalArea = (long)_atlasSize * _atlasSize;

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

            _rectPacker = GetBinPacker();

            AtlasDataLoader.Init();
            StartCoroutine(Co());

            // 【新增】：启动水位线定时监控协程
            StartCoroutine(Co_WatermarkMonitor());
        }

        // ==========================================
        // 定时水位线监控
        // ==========================================
        private IEnumerator Co_WatermarkMonitor()
        {
            // 缓存 WaitForSeconds 避免每秒产生 GC
            var wait = new WaitForSeconds(_watermarkMonitorInterval);

            while (true)
            {
                yield return wait;
                // 再检查一次
                CheckLowWatermark();
                // 如果已经触发了低水位线，并且当前没有正在进行的操作，就触发异步重排
                if (_hasHitLowWatermark && !_packing)
                {
                    TriggerAsyncRepack();
                }
            }
        }

        private IBinPacker GetBinPacker()
        {
            //return new RectPacker(_atlasSize / 4, Allocator.Persistent);
            return new GuillotierePacker(_atlasSize / 4, _atlasSize / 4, Allocator.Persistent);
        }

        // ==========================================
        // 对外接口：加载与卸载
        // ==========================================

        /// <summary>
        /// 为 UI Image 加载 Sprite，并记录 Image 引用以支持重排无缝替换
        /// </summary>
        public void LoadSprite(string atlasName, string spriteName, Image image, Action callBack = null)
        {
            var key = (atlasName, spriteName);

            LoadSprite(atlasName, spriteName, (sprite) =>
            {
                if (image == null)
                {
                    // 如果由于异步加载 Image 已经被销毁了，它还未被加入到新 Record 中
                    // 所以这里直接释放就好，不需要传 image
                    if (sprite != null) ReleaseSprite(sprite);
                    return;
                }

                if (sprite != null)
                {
                    // 【修复】：替换图片前，如果要释放旧图集 Sprite，必须把当前的 image 传进去解绑！
                    if (image.sprite != null && image.sprite != sprite && image.sprite.texture == runtimeAtlas)
                    {
                        ReleaseSprite(image.sprite, image);
                    }

                    image.sprite = sprite;

                    // 注册新 Image 引用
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

                var context = new AtlasLoadContext
                {
                    atlasName = atlasName,
                    spriteName = spriteName,
                };
                var ctxRef = context;
                context.callBack = (container) => ProcessLoadedTexture(ctxRef, container);

                _currentBatch.Add(context);
                _needResort = true;
            }

            record.RefCount++;

            if (record.State == SpriteLoadState.Loaded) onComplete?.Invoke(record.SpriteInstance);
            else if (record.State == SpriteLoadState.Failed) onComplete?.Invoke(null);
            else record.PendingCallbacks.Add(onComplete);
        }

        // 提供给外部：通过名字释放（增加可选的 Image 参数解绑）
        public void ReleaseSprite(string atlasName, string spriteName, Image image = null)
        {
            ReleaseSpriteByKey((atlasName, spriteName), image);
        }

        // 提供给外部：通过实例释放（增加可选的 Image 参数解绑）
        public void ReleaseSprite(Sprite sprite, Image image = null)
        {
            if (sprite == null || sprite.texture != runtimeAtlas) return;

            if (_spriteIdToKey.TryGetValue(sprite.GetInstanceID(), out var key))
            {
                ReleaseSpriteByKey(key, image);
            }
        }

        // 【核心修复】：底层释放逻辑
        private void ReleaseSpriteByKey((string, string) key, Image image = null)
        {
            if (_spriteRecords.TryGetValue(key, out var record))
            {
                // 核心修复点：将该 Image 从引用追踪池中剔除
                if (image != null)
                {
                    record.ActiveImages.Remove(image);
                }

                record.RefCount--;

                if (record.RefCount <= 0)
                {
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
                // 1. 释放 RectPacker 空间
                int pixelX = (int)sprite.rect.x;
                int pixelY = (int)sprite.rect.y;

                int blockX = pixelX / 4;
                int blockY = pixelY / 4;
                int allocX = blockX - _blockPadding;
                int allocY = blockY - _blockPadding;

                if (allocX >= 0 && allocY >= 0)
                {
                    //_rectPacker.Free(allocX, allocY, record.AllocW, record.AllocH);
                    _rectPacker.Free(record.AllocId);
                }

                // 扣减已分配面积
                _allocatedArea -= (long)(record.AllocW * 4) * (record.AllocH * 4);

                // 2. 清理 ID 映射与销毁对象
                _spriteIdToKey.Remove(sprite.GetInstanceID());
                Destroy(sprite);
            }

            // 3. 从缓存中移除
            _spriteRecords.Remove(key);
            if (_atlasToSpriteNames.TryGetValue(record.AtlasName, out var spriteSet))
            {
                spriteSet.Remove(record.SpriteName);
                if (spriteSet.Count == 0) _atlasToSpriteNames.Remove(record.AtlasName);
            }

            // 4. 检查是否触发低水位线
            CheckLowWatermark();
        }

        // ==========================================
        // 异步批处理核心逻辑
        // ==========================================

        private IEnumerator Co()
        {
            while (true)
            {
                // 如果正在重排，或者队列为空，挂起当前队列处理
                if (_isRepacking || _currentBatch.Count == 0)
                {
                    yield return null;
                    continue;
                }

                _packing = true;

                if (_needResort)
                {
                    _needResort = false;
                    _currentBatch.Sort((a, b) =>
                    {
                        int c = string.Compare(a.atlasName, b.atlasName, StringComparison.Ordinal);
                        if (c != 0) return c;
                        return string.Compare(a.spriteName, b.spriteName, StringComparison.Ordinal);
                    });
                }

                List<AtlasLoadContext> currentSubBatch = new List<AtlasLoadContext>();
                int currentCount = 0;
                long currentSize = 0;

                while (_currentBatch.Count > 0)
                {
                    var req = _currentBatch[0];
                    currentSubBatch.Add(req);
                    currentCount++;
                    long itemSize = 0;
                    if (AtlasDataLoader.GetSpriteInfo(req.atlasName, req.spriteName, out var info))
                    {
                        itemSize = info.Length;
                    }
                    currentSize += itemSize;
                    _currentBatch.RemoveAt(0);

                    if (currentCount >= _maxBatchCount || currentSize >= _maxBatchSize)
                    {
                        DispatchBatch(new List<AtlasLoadContext>(currentSubBatch));
                        currentSubBatch.Clear();
                        currentCount = 0;
                        currentSize = 0;
                        while (_isCollecting) yield return null;
                    }
                }

                if (currentSubBatch.Count > 0)
                {
                    DispatchBatch(currentSubBatch);
                    while (_isCollecting) yield return null;
                }

                if (_currentBatch.Count == 0)
                    _packing = false;
            }
        }

        private void DispatchBatch(List<AtlasLoadContext> batch)
        {
            _isCollecting = true;
            AtlasDataLoader.Load(batch, () =>
            {
                foreach (var ctx in batch)
                {
                    var key = (ctx.atlasName, ctx.spriteName);
                    if (_spriteRecords.TryGetValue(key, out var record) && record.State == SpriteLoadState.Loading)
                    {
                        Debug.LogError($"Failed to load sprite (batch check): {ctx.atlasName}/{ctx.spriteName}");
                        FailRecord(record);
                    }
                }
                _isCollecting = false;
            });
        }

        private void ProcessLoadedTexture(AtlasLoadContext ctx, Texture2D container)
        {
            var key = (ctx.atlasName, ctx.spriteName);

            if (!_spriteRecords.TryGetValue(key, out var record) || record.RefCount <= 0)
            {
                if (record != null) _spriteRecords.Remove(key);
                return;
            }

            if (container == null)
            {
                FailRecord(record);
                return;
            }

            int width = ctx.Width;
            int height = ctx.Height;
            int blockW = (width + 3) / 4;
            int blockH = (height + 3) / 4;
            int allocW = blockW + _blockPadding * 2;
            int allocH = blockH + _blockPadding * 2;
            uint allocId;

            // 尝试分配，如果失败，触发触顶重排机制
            if (!_rectPacker.Allocate(allocW, allocH, out int allocX, out int allocY, out allocId))
            {
                Debug.LogWarning($"[AtlasManager] Allocation failed for {ctx.spriteName}. Triggering Immediate Repack!");
                RepackImmediate(); // 阻塞式重排尝试拯救空间

                // 重排后再次尝试
                if (!_rectPacker.Allocate(allocW, allocH, out allocX, out allocY, out allocId))
                {
                    Debug.LogError($"[AtlasManager] Global Atlas Full! Cannot pack {ctx.spriteName} even after repack.");
                    FailRecord(record);
                    return;
                }
            }

            // 记录物理信息，用于重排排序和面积计算
            record.PixelWidth = width;
            record.PixelHeight = height;
            record.AllocW = allocW;
            record.AllocH = allocH;
            record.AllocId = allocId;

            // 【新增】保存精确的块坐标
            record.AllocX = allocX;
            record.AllocY = allocY;

            int blockX = allocX + _blockPadding;
            int blockY = allocY + _blockPadding;
            int copyX = allocX * 4;
            int copyY = allocY * 4;
            int copyW = allocW * 4;
            int copyH = allocH * 4;
            int pixelX = blockX * 4;
            int pixelY = blockY * 4;

            Graphics.CopyTexture(container, 0, 0, 0, 0, copyW, copyH, runtimeAtlas, 0, 0, copyX, copyY);

            Rect rect = new Rect(pixelX, pixelY, width, height);
            Sprite sprite = Sprite.Create(runtimeAtlas, rect, new Vector2(0.5f, 0.5f), 100.0f, 0, SpriteMeshType.FullRect);
            sprite.name = ctx.spriteName;

            record.SpriteInstance = sprite;
            record.State = SpriteLoadState.Loaded;
            _spriteIdToKey[sprite.GetInstanceID()] = key;

            if (!_atlasToSpriteNames.ContainsKey(ctx.atlasName))
                _atlasToSpriteNames[ctx.atlasName] = new HashSet<string>();
            _atlasToSpriteNames[ctx.atlasName].Add(ctx.spriteName);

            // 更新分配面积并检查高水位线
            _allocatedArea += (long)(allocW * 4) * (allocH * 4);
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
        // 重排与内存整理核心逻辑
        // ==========================================

        private void CheckHighWatermark()
        {
            float ratio = (float)_allocatedArea / _totalArea;
            if (ratio >= HighWatermark)
            {
                _hasHitHighWatermark = true;
            }
        }

        private void CheckLowWatermark()
        {
            if (!_hasHitHighWatermark || _isRepacking) return;

            float ratio = (float)_allocatedArea / _totalArea;
            if (ratio <= LowWatermark)
            {
                Debug.Log($"[AtlasManager] Hit Low Watermark ({ratio:P0}).");
                _hasHitLowWatermark = true;
            }
        }

        private void TriggerAsyncRepack()
        {
            Debug.Log("Triggering Async Repack.");
            _hasHitHighWatermark = false; // 触发后重置
            _hasHitLowWatermark = false;
            StartCoroutine(Co_RepackAsync());
        }

        /// <summary>
        /// 功能1/2：手动触发，或触顶时自动触发的【阻塞式重排】
        /// </summary>
        public void RepackImmediate()
        {
            if (_isRepacking) return;
            _isRepacking = true;

            long startTime = System.Diagnostics.Stopwatch.GetTimestamp();

            var activeRecords = GetSortedActiveRecords();
            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true);
            newAtlas.name = "GlobalRuntimeAtlas";
            IBinPacker newPacker = GetBinPacker();

            foreach (var record in activeRecords)
            {
                if (newPacker.Allocate(record.AllocW, record.AllocH, out int allocX, out int allocY, out uint allocId))
                {
                    CopyRecordToNewAtlas(record, newAtlas, allocX, allocY, allocId);
                }
                else
                {
                    Debug.LogError($"[AtlasManager] Immediate Repack Failed to fit {record.SpriteName}! Storage is absolutely full.");
                }
            }

            SwapAtlas(newAtlas, newPacker, activeRecords);

            _isRepacking = false;
            long elapsedMs = (System.Diagnostics.Stopwatch.GetTimestamp() - startTime) / 10000;
            Debug.Log($"[AtlasManager] Immediate Repack Complete in {elapsedMs}ms.");
        }

        private void CopyRecordToNewAtlas(SpriteRecord record, Texture2D newAtlas, int newAllocX, int newAllocY, uint newAllocId)
        {
            int copyX = newAllocX * 4;
            int copyY = newAllocY * 4;
            int copyW = record.AllocW * 4;
            int copyH = record.AllocH * 4;

            // 【修复】直接使用记录的块坐标计算旧像素位置，彻底杜绝 float -> int 的精度偏移
            int oldPixelX = record.AllocX * 4;
            int oldPixelY = record.AllocY * 4;

            // GPU 像素搬运
            Graphics.CopyTexture(runtimeAtlas, 0, 0, oldPixelX, oldPixelY, copyW, copyH, newAtlas, 0, 0, copyX, copyY);

            // 【新增】更新记录里的块坐标，防止如果触发连续两次重排导致坐标错乱
            record.AllocX = newAllocX;
            record.AllocY = newAllocY;

            // 暂存新像素起始坐标，供 Swap 时生成新 Sprite
            record.TempPixelX = (newAllocX + _blockPadding) * 4;
            record.TempPixelY = (newAllocY + _blockPadding) * 4;

            record.AllocId = newAllocId;
        }

        /// <summary>
        /// 功能3：触发低水位线时自动执行的【分帧异步双缓冲重排】
        /// </summary>
        private IEnumerator Co_RepackAsync()
        {
            _isRepacking = true;

            var activeRecords = GetSortedActiveRecords();
            Texture2D newAtlas = new Texture2D(_atlasSize, _atlasSize, _textureFormat, false);
            newAtlas.Apply(false, true);
            newAtlas.name = "GlobalRuntimeAtlas";
            IBinPacker newPacker = GetBinPacker();

            int processedCount = 0;

            foreach (var record in activeRecords)
            {
                // 防御：在分帧期间，图片可能被卸载
                if (record.RefCount <= 0) continue;

                if (newPacker.Allocate(record.AllocW, record.AllocH, out int allocX, out int allocY, out uint allocId))
                {
                    CopyRecordToNewAtlas(record, newAtlas, allocX, allocY, allocId);
                }

                processedCount++;
                if (processedCount >= AsyncRepackProcessPerFrame)
                {
                    processedCount = 0;
                    yield return null; // 跑完一定数量让出 CPU
                }
            }

            // 在同一帧内完成无缝替换
            SwapAtlas(newAtlas, newPacker, activeRecords);
            _isRepacking = false;
            Debug.Log("[AtlasManager] Async Repack Complete.");
        }

        // 按高度降序，宽度降序排列（优化装箱率）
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

        private void SwapAtlas(Texture2D newAtlas, IBinPacker newPacker, List<SpriteRecord> recordsSnapshot)
        {
            if (_rectPacker.IsCreated) _rectPacker.Dispose();
            _rectPacker = newPacker;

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

                // 【核心修复】：完美继承原有 Sprite 的 Pivot、Border 和 PPU
                // oldSprite.pivot 返回的是相对于 Rect 的像素坐标，而 Sprite.Create 需要 0~1 的归一化坐标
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

                // 基于暂存的坐标创建新 Sprite
                Rect rect = new Rect(record.TempPixelX, record.TempPixelY, record.PixelWidth, record.PixelHeight);

                // 使用克隆的参数创建
                Sprite newSprite = Sprite.Create(
                    runtimeAtlas, rect, pivot, ppu, 0, SpriteMeshType.FullRect, border
                );
                newSprite.name = record.SpriteName;

                _spriteIdToKey[newSprite.GetInstanceID()] = (record.AtlasName, record.SpriteName);
                record.SpriteInstance = newSprite;

                // 无缝替换所有挂载了该图片的 UI 组件
                record.ActiveImages.RemoveWhere(img => img == null);
                foreach (var img in record.ActiveImages)
                {
                    img.sprite = newSprite;
                    // 【修复】强制 CanvasRenderer 标记为脏，确保 UV 立刻刷新
                    img.SetAllDirty();
                }

                Destroy(oldSprite);
            }

            Destroy(oldAtlas); // 销毁旧内存
        }

        // ==========================================
        // 生命周期与清理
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
            if (_rectPacker.IsCreated) _rectPacker.Dispose();
            _spriteRecords.Clear();
            _spriteIdToKey.Clear();
            _atlasToSpriteNames.Clear();
        }

        public void FreeAll()
        {
            _rectPacker.FreeAll();
            _spriteRecords.Clear();
            _spriteIdToKey.Clear();
            _atlasToSpriteNames.Clear();
            _allocatedArea = 0;
            _hasHitHighWatermark = false;
        }
    }
}
