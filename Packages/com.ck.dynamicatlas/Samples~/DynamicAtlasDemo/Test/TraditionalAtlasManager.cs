using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
public class TraditionalAtlasManager : MonoBehaviour
{
    public const string TestAtlasFileName = "TestAtlas.spriteatlas";

    public static TraditionalAtlasManager Instance { get; private set; }

    // ==========================================
    // 缓存与引用记录
    // ==========================================
    private class SpriteRef
    {
        public string AtlasName;
        public Sprite SpriteInstance;
        public int RefCount;
        public HashSet<Image> ActiveImages = new HashSet<Image>();
        public List<Action<Sprite>> PendingCallbacks = new List<Action<Sprite>>();
        public bool IsLoading;
    }

    private class AtlasRef
    {
        public AssetBundle Bundle;
        public SpriteAtlas Atlas;
        public int SpriteRefCount; // 记录该图集下有多少个 Sprite 正在被使用
        public List<Action<SpriteAtlas>> PendingCallbacks = new List<Action<SpriteAtlas>>();
        public bool IsLoading;
    }

    private Dictionary<string, AtlasRef> _atlasRecords = new Dictionary<string, AtlasRef>();
    private Dictionary<string, SpriteRef> _spriteRecords = new Dictionary<string, SpriteRef>();
    private Dictionary<int, string> _spriteIdToKey = new Dictionary<int, string>();

    private readonly Dictionary<Image, long> _pendingViews = new Dictionary<Image, long>();
    private long _requestId;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    // ==========================================
    // 路径映射规则
    // ==========================================
    private string GetBundlePath(string atlasName)
    {
        // 对应: StreamingAssets\AssetBundles\Test\test_atlas_atlas_blue.bundle
        string bundleName = $"test_atlas_atlas_{atlasName.ToLowerInvariant()}.bundle";
        return Path.Combine(Application.streamingAssetsPath, "AssetBundles", "Test", bundleName);
    }

    private string GetKey(string atlas, string sprite) => $"{atlas}_{sprite}";

    // ==========================================
    // 对外接口：加载与卸载 (API 完全对齐)
    // ==========================================

    public void LoadSprite(string atlasName, string spriteName, Image image, Action callBack = null)
    {
        string key = GetKey(atlasName, spriteName);

        long request = ++_requestId;
        if (image != null) _pendingViews[image] = request;
        LoadSpriteAsync(atlasName, spriteName, (sprite) =>
        {
            if (image == null || !_pendingViews.TryGetValue(image, out long current) || current != request)
            {
                if (sprite != null) ReleaseSprite(sprite);
                callBack?.Invoke();
                return;
            }
            _pendingViews.Remove(image);
            if (sprite != null)
            {
                if (image.sprite != null) ReleaseSprite(image.sprite, image);
                image.sprite = sprite;
                if (_spriteRecords.TryGetValue(key, out var record)) record.ActiveImages.Add(image);
            }
            else
            {
                Debug.LogError($"[TraditionalAtlasManager] Sprite not found or failed: {atlasName}/{spriteName}");
            }

            callBack?.Invoke();
        });
    }

    private void LoadSpriteAsync(string atlasName, string spriteName, Action<Sprite> onComplete)
    {
        string key = GetKey(atlasName, spriteName);

        if (!_spriteRecords.TryGetValue(key, out var spriteRecord))
        {
            spriteRecord = new SpriteRef { AtlasName = atlasName, IsLoading = true };
            _spriteRecords[key] = spriteRecord;
        }

        spriteRecord.RefCount++;

        if (!spriteRecord.IsLoading && spriteRecord.SpriteInstance != null)
        {
            onComplete?.Invoke(spriteRecord.SpriteInstance);
            return;
        }

        spriteRecord.PendingCallbacks.Add(onComplete);

        // 如果该 Sprite 已经在加载流程中，直接等待 callback 即可
        if (spriteRecord.PendingCallbacks.Count > 1) return;

        // 触发底层图集加载
        LoadAtlasAsync(atlasName, (atlas) =>
        {
            if (atlas == null)
            {
                _spriteRecords.Remove(key);
                DispatchSpriteCallbacks(spriteRecord, null);
                return;
            }

            // 【关键】：从 Atlas 中提取 Sprite 并去除 (Clone) 后缀缓存，防止 GC 和重复内存
            Sprite instance = atlas.GetSprite(spriteName);
            if (instance != null)
            {
                instance.name = spriteName;
                spriteRecord.SpriteInstance = instance;
                _spriteIdToKey[instance.GetInstanceID()] = key;

                // 增加图集级别的引用计数
                _atlasRecords[atlasName].SpriteRefCount++;
            }

            spriteRecord.IsLoading = false;
            DispatchSpriteCallbacks(spriteRecord, instance);
        });
    }

    private void LoadAtlasAsync(string atlasName, Action<SpriteAtlas> onComplete)
    {
        if (!_atlasRecords.TryGetValue(atlasName, out var atlasRecord))
        {
            atlasRecord = new AtlasRef { IsLoading = true, SpriteRefCount = 0 };
            _atlasRecords[atlasName] = atlasRecord;
        }

        if (!atlasRecord.IsLoading && atlasRecord.Atlas != null)
        {
            onComplete?.Invoke(atlasRecord.Atlas);
            return;
        }

        atlasRecord.PendingCallbacks.Add(onComplete);

        if (atlasRecord.PendingCallbacks.Count > 1) return;

        StartCoroutine(CoLoadBundleAndAtlas(atlasName, atlasRecord));
    }

    private IEnumerator CoLoadBundleAndAtlas(string atlasName, AtlasRef atlasRecord)
    {
        string bundlePath = GetBundlePath(atlasName);

        // 1. 异步加载 Bundle
        AssetBundleCreateRequest bundleReq = AssetBundle.LoadFromFileAsync(bundlePath);
        yield return bundleReq;

        if (bundleReq.assetBundle == null)
        {
            Debug.LogError($"[TraditionalAtlasManager] Failed to load bundle: {bundlePath}");
            _atlasRecords.Remove(atlasName);
            DispatchAtlasCallbacks(atlasRecord, null);
            yield break;
        }

        atlasRecord.Bundle = bundleReq.assetBundle;

        // 每个模块独立打包，按图集文件名加载，兼容 Package Manager 和自定义导入目录。
        string atlasFileName = TestAtlasFileName;
        if (!atlasRecord.Bundle.Contains(atlasFileName))
            atlasFileName = $"{atlasName}_TestAtlas.spriteatlas";
        AssetBundleRequest assetReq = atlasRecord.Bundle.LoadAssetAsync<SpriteAtlas>(atlasFileName);
        yield return assetReq;

        SpriteAtlas atlas = assetReq.asset as SpriteAtlas;
        if (atlas == null)
        {
            Debug.LogError($"[TraditionalAtlasManager] Failed to load {atlasFileName} from {bundlePath}");
            atlasRecord.Bundle.Unload(true);
            atlasRecord.Bundle = null;
        }

        atlasRecord.Atlas = atlas;
        DispatchAtlasCallbacks(atlasRecord, atlas);
        atlasRecord.IsLoading = false;
        CheckAndUnloadAtlas(atlasName, atlasRecord);
    }

    private void DispatchSpriteCallbacks(SpriteRef record, Sprite sprite)
    {
        var callbacks = record.PendingCallbacks.ToArray();
        record.PendingCallbacks.Clear();
        foreach (var cb in callbacks) cb?.Invoke(sprite);
    }

    private void DispatchAtlasCallbacks(AtlasRef record, SpriteAtlas atlas)
    {
        var callbacks = record.PendingCallbacks.ToArray();
        record.PendingCallbacks.Clear();
        foreach (var cb in callbacks) cb?.Invoke(atlas);
    }

    // ==========================================
    // 释放逻辑
    // ==========================================

    public void ReleaseSprite(string atlasName, string spriteName, Image image = null)
    {
        ReleaseSpriteByKey(GetKey(atlasName, spriteName), image);
    }

    public void ReleaseSprite(Sprite sprite, Image image = null)
    {
        if (sprite == null) return;
        if (_spriteIdToKey.TryGetValue(sprite.GetInstanceID(), out string key))
        {
            ReleaseSpriteByKey(key, image);
        }
    }

    private void ReleaseSpriteByKey(string key, Image image = null)
    {
        if (_spriteRecords.TryGetValue(key, out var record))
        {
            if (image != null) record.ActiveImages.Remove(image);

            record.RefCount--;

            if (record.RefCount <= 0)
            {
                if (record.SpriteInstance != null)
                {
                    _spriteIdToKey.Remove(record.SpriteInstance.GetInstanceID());
                    Destroy(record.SpriteInstance); // 释放通过 GetSprite() 克隆出来的实例内存

                    // 扣减图集的 Sprite 引用
                    string atlasName = record.AtlasName;
                    if (_atlasRecords.TryGetValue(atlasName, out var atlasRecord))
                    {
                        atlasRecord.SpriteRefCount--;
                        CheckAndUnloadAtlas(atlasName, atlasRecord);
                    }
                }
                _spriteRecords.Remove(key);
            }
        }
    }

    private void CheckAndUnloadAtlas(string atlasName, AtlasRef atlasRecord)
    {
        // 如果该图集下没有任何被激活的 Sprite，完全卸载 Bundle 释放内存
        if (atlasRecord.SpriteRefCount <= 0 && !atlasRecord.IsLoading)
        {
            if (atlasRecord.Bundle != null)
            {
                atlasRecord.Bundle.Unload(true); // true: 强制清理图集依赖关系
            }
            _atlasRecords.Remove(atlasName);
        }
    }

    public Sprite GetSprite(string atlasName, string spriteName)
    {
        string key = GetKey(atlasName, spriteName);
        if (_spriteRecords.TryGetValue(key, out var record) && !record.IsLoading)
        {
            return record.SpriteInstance;
        }
        return null;
    }

    public void FreeAll()
    {
        foreach (var kvp in _spriteRecords)
        {
            if (kvp.Value.SpriteInstance != null) Destroy(kvp.Value.SpriteInstance);
        }
        _pendingViews.Clear();
        _spriteRecords.Clear();
        _spriteIdToKey.Clear();

        foreach (var kvp in _atlasRecords)
        {
            if (kvp.Value.Bundle != null) kvp.Value.Bundle.Unload(true);
        }
        _atlasRecords.Clear();

        Resources.UnloadUnusedAssets();
    }
}
}
