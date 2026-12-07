using CK.DynamicAtlas.Runtime;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
/// <summary>
/// 逻辑/缓存层：负责管理 Sprite 实例的生命周期、引用计数以及响应底层物理事件
/// </summary>
internal class SpriteAssetCache : IDynamicAtlasHandler
{
    private class CacheEntry
    {
        public Sprite Sprite;
        public int RefCount;
        public List<Action<bool>> PendingCallbacks = new List<Action<bool>>();
    }

    private readonly AtlasManager _atlasManager;
    private readonly Func<string, string, Vector4> _spriteBorder;
    private readonly Dictionary<(string, string), CacheEntry> _cache = new Dictionary<(string, string), CacheEntry>();

    public event Action<string, string, Sprite> OnSpriteUpdated;
    internal int PreviewVersion { get; private set; }

    internal IEnumerable<Sprite> GetPackedSprites()
    {
        foreach (var entry in _cache.Values)
            if (entry.Sprite != null) yield return entry.Sprite;
    }

    public SpriteAssetCache(AtlasManager atlasManager, Func<string, string, Vector4> spriteBorder = null)
    {
        _atlasManager = atlasManager;
        _spriteBorder = spriteBorder;
    }

    /// <summary>
    /// 增加引用计数，如果是首次引用则触发底层物理加载
    /// </summary>
    public void Retain(string atlasName, string spriteName, Action<bool> onComplete)
    {
        var key = (atlasName, spriteName);

        if (!_cache.TryGetValue(key, out var entry))
        {
            entry = new CacheEntry { RefCount = 0 };
            _cache[key] = entry;
        }

        entry.RefCount++;

        if (entry.RefCount == 1)
        {
            entry.PendingCallbacks.Add(onComplete);

            // 首次引用，触发底层物理加载
            _atlasManager.EnsureRegionLoaded(atlasName, spriteName, (success) =>
            {
                if (_cache.TryGetValue(key, out var currentEntry) && ReferenceEquals(currentEntry, entry))
                {
                    bool isSpriteReady = success && currentEntry.Sprite != null;
                    var callbacks = currentEntry.PendingCallbacks.ToArray();
                    currentEntry.PendingCallbacks.Clear();

                    // 【修复 1】如果物理加载失败，必须销毁当前的僵尸缓存占位，允许后续重新发起加载
                    if (!isSpriteReady)
                    {
                        _cache.Remove(key);
                    }

                    foreach (var cb in callbacks)
                    {
                        // 【修复增强】加上 try-catch 防止某一个外部回调报错中断了整个回调队列
                        try { cb?.Invoke(isSpriteReady); }
                        catch (Exception e) { Debug.LogError(e); }
                    }
                }
            });
        }
        else
        {
            // 已经存在，立即回调还是等待加载完成
            if (entry.Sprite != null)
            {
                onComplete?.Invoke(true);
            }
            else
            {
                // 正在物理加载中，我们在缓存层挂起，等待其一起回调
                entry.PendingCallbacks.Add(onComplete);
            }
        }
    }

    /// <summary>
    /// 减少引用计数，如果降为0则销毁 Sprite 实例并触发底层物理卸载
    /// </summary>
    public void Release(string atlasName, string spriteName)
    {
        var key = (atlasName, spriteName);

        if (_cache.TryGetValue(key, out var entry))
        {
            entry.RefCount--;

            if (entry.RefCount <= 0)
            {
                // 销毁 Sprite 实例
                if (entry.Sprite != null)
                {
                    UnityEngine.Object.Destroy(entry.Sprite);
                    PreviewVersion++;
                }
                // 【修复 2】如果在加载过程中引用计数就归零了，需要清空挂起的回调并通知失败，防止外部逻辑永久死锁
                else if (entry.PendingCallbacks.Count > 0)
                {
                    var callbacks = entry.PendingCallbacks.ToArray();
                    entry.PendingCallbacks.Clear();
                    foreach (var cb in callbacks)
                    {
                        try { cb?.Invoke(false); }
                        catch (Exception e) { Debug.LogError(e); }
                    }
                }

                _cache.Remove(key);

                // 通知底层物理层卸载
                _atlasManager.UnloadRegion(atlasName, spriteName);
            }
        }
    }

    /// <summary>
    /// 获取当前缓存的 Sprite 实例
    /// </summary>
    public Sprite GetSprite(string atlasName, string spriteName)
    {
        var key = (atlasName, spriteName);
        if (_cache.TryGetValue(key, out var entry))
        {
            return entry.Sprite;
        }
        return null;
    }

    /// <summary>
    /// 清空所有缓存
    /// </summary>
    public void FreeAll()
    {
        if (_cache.Count != 0) PreviewVersion++;
        foreach (var entry in _cache.Values)
        {
            if (entry.Sprite != null)
            {
                UnityEngine.Object.Destroy(entry.Sprite);
            }
        }
        _cache.Clear();
    }

    // ============================================
    // IDynamicAtlasHandler 接口实现
    // ============================================

    public void OnDataLoaded(string atlasName, string spriteName, Texture2D atlasTexture, Rect pixelRect)
    {
        var key = (atlasName, spriteName);
        if (_cache.TryGetValue(key, out var entry))
        {
            Vector4 border = _spriteBorder?.Invoke(atlasName, spriteName) ?? Vector4.zero;
            var sprite = Sprite.Create(atlasTexture, pixelRect, new Vector2(0.5f, 0.5f), DynamicAtlasConfig.Default.defaultPixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            sprite.name = spriteName;
            entry.Sprite = sprite;
            PreviewVersion++;

            OnSpriteUpdated?.Invoke(atlasName, spriteName, sprite);
        }
    }

    public void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlasTexture, Rect newPixelRect)
    {
        var key = (atlasName, spriteName);
        if (_cache.TryGetValue(key, out var entry) && entry.Sprite != null)
        {
            var oldSprite = entry.Sprite;

            Vector2 pivot = new Vector2(0.5f, 0.5f);
            if (oldSprite.rect.width > 0 && oldSprite.rect.height > 0)
            {
                pivot = new Vector2(oldSprite.pivot.x / oldSprite.rect.width, oldSprite.pivot.y / oldSprite.rect.height);
            }
            float ppu = oldSprite.pixelsPerUnit;
            Vector4 border = oldSprite.border;

            var newSprite = Sprite.Create(newAtlasTexture, newPixelRect, pivot, ppu, 0, SpriteMeshType.FullRect, border);
            newSprite.name = spriteName;

            entry.Sprite = newSprite;
            PreviewVersion++;

            OnSpriteUpdated?.Invoke(atlasName, spriteName, newSprite);

            UnityEngine.Object.Destroy(oldSprite);
        }
    }

    public void OnDataReleased(string atlasName, string spriteName)
    {
        // 物理层释放事件，缓存层不需要响应（已经在 Release 中处理）
    }
}

/// <summary>
/// 表现/视图层：负责管理 Image 与 Sprite 的绑定关系，处理 UI 层的异步竞态
/// </summary>
public class SpriteHandler
{
    private readonly AtlasManager _atlasManager;
    private readonly SpriteAssetCache _cache;

    // 记录 Image 当前正在请求的最新的 Key（处理竞态：加载过程中又加载新图）
    private readonly Dictionary<Image, (string atlasName, string spriteName)> _pendingRequests = new Dictionary<Image, (string, string)>();

    // 记录 Image 当前真正显示/绑定的 Key（用于在新图加载完后，无缝释放老图）
    private readonly Dictionary<Image, (string atlasName, string spriteName)> _boundImages = new Dictionary<Image, (string, string)>();

    // 记录每个 Key 对应的所有激活的 Image 集合（用于 Repack 时批量更新）
    private readonly Dictionary<(string, string), HashSet<Image>> _activeImages = new Dictionary<(string, string), HashSet<Image>>();

    public SpriteHandler(AtlasManager manager)
    {
        _atlasManager = manager;
        _cache = new SpriteAssetCache(manager);
        _atlasManager.Handler = _cache;

        // 订阅缓存层的 Sprite 更新事件
        _cache.OnSpriteUpdated += OnCacheSpriteUpdated;
    }

    public void LoadSprite(string atlasName, string spriteName, Image image, Action onComplete)
    {
        var key = (atlasName, spriteName);
        bool hasImage = image != null;

        // Fast Path: 如果该 Image 已经绑定了相同的资源，且没有其他挂起请求，直接返回
        if (hasImage)
        {
            bool alreadyBound = _boundImages.TryGetValue(image, out var boundKey) && boundKey == key;
            bool hasDifferentPendingRequest = _pendingRequests.TryGetValue(image, out var pendingKey) && pendingKey != key;

            if (alreadyBound && !hasDifferentPendingRequest)
            {
                // 已经是目标图片，无需重复加载
                onComplete?.Invoke();
                return;
            }

            // 每次调用都刷新该 Image 最新期望的 Key，覆盖之前的请求记录
            _pendingRequests[image] = key;
        }

        // 委托缓存层请求引用
        _cache.Retain(atlasName, spriteName, (success) =>
        {
            if (hasImage)
            {
                // 1. 如果在异步加载期间，Image 所在的 GameObject 已经被销毁了
                if (image == null)
                {
                    _pendingRequests.Remove(image);
                    _boundImages.Remove(image);
                    _cache.Release(atlasName, spriteName); // 释放这次无用的加载
                    onComplete?.Invoke();
                    return;
                }

                // 2. 竞态检查：Image 在加载期间是否又请求了其他图片？
                bool isPending = _pendingRequests.TryGetValue(image, out var expectedKey);
                if (!isPending || expectedKey != key)
                {
                    // 这个加载回调对应的图片，已经不再是该 Image 所期望的图了
                    // 直接抛弃，并且立刻释放缓存层的引用计数
                    _cache.Release(atlasName, spriteName);
                    onComplete?.Invoke();
                    return;
                }

                // 确认为有效且期望的加载后，移除等待状态
                _pendingRequests.Remove(image);

                // 3. 释放老图（此时新图已经准备好，释放老图不会引起 UI 闪烁空白）
                if (_boundImages.TryGetValue(image, out var oldKey))
                {
                    // 如果新旧图不一样，需要从旧图的激活集合中移除
                    if (oldKey != key)
                    {
                        if (_activeImages.TryGetValue(oldKey, out var oldImages))
                        {
                            oldImages.Remove(image);
                        }
                    }

                    // 无论新老图是否一致，都需要释放一次老图留存的计数
                    // （一致则相当于立刻抵消了刚刚的本次 Retain，避免引用计数泄露）
                    _cache.Release(oldKey.atlasName, oldKey.spriteName);
                }

                // 4. 绑定新图记录
                _boundImages[image] = key;

                if (!_activeImages.ContainsKey(key))
                    _activeImages[key] = new HashSet<Image>();

                _activeImages[key].Add(image);
            }

            // 执行实际的 UI 更换
            if (success)
            {
                var sprite = _cache.GetSprite(atlasName, spriteName);
                if (sprite != null && hasImage)
                {
                    image.sprite = sprite;
                }
            }

            onComplete?.Invoke();
        });
    }

    public void ReleaseSprite(string atlasName, string spriteName, Image image)
    {
        var key = (atlasName, spriteName);
        bool delegateReleaseToCallback = false;

        if (image != null)
        {
            // 如果这张图还没加载完就被外界调用了释放（比如界面被迅速关闭）
            // 此时不应该立刻调用缓存层的 Release（否则未来回调触发时会二次 Release）
            // 我们将 delegateReleaseToCallback 设为 true，让回调里的竞态检查负责收尾
            if (_pendingRequests.TryGetValue(image, out var pendingKey) && pendingKey == key)
            {
                _pendingRequests.Remove(image);
                delegateReleaseToCallback = true;
            }

            // 解除实际绑定状态
            if (_boundImages.TryGetValue(image, out var boundKey) && boundKey == key)
            {
                _boundImages.Remove(image);
            }

            if (_activeImages.TryGetValue(key, out var images))
            {
                images.Remove(image);
            }

            // 清理 Image 上的 Sprite 引用
            var sprite = _cache.GetSprite(atlasName, spriteName);
            if (image.sprite != null && sprite != null && image.sprite == sprite)
            {
                image.sprite = null;
            }
        }

        // 释放缓存层引用
        if (!delegateReleaseToCallback)
        {
            _cache.Release(atlasName, spriteName);
        }
    }

    private void OnCacheSpriteUpdated(string atlasName, string spriteName, Sprite sprite)
    {
        var key = (atlasName, spriteName);

        // 刷新所有激活中的 Image 引用，触发重绘
        if (_activeImages.TryGetValue(key, out var images))
        {
            images.RemoveWhere(img => img == null);
            foreach (var img in images)
            {
                img.sprite = sprite;
                img.SetAllDirty();
            }
        }
    }

    public void FreeAll()
    {
        _cache.FreeAll();
        _activeImages.Clear();
        _pendingRequests.Clear();
        _boundImages.Clear();
    }
}
}
