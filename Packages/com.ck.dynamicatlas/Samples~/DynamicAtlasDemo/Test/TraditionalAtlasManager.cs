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
    public static TraditionalAtlasManager Instance { get; private set; }

    // ==========================================
    // ���������ü�¼
    // ==========================================
    private class SpriteRef
    {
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
        public int SpriteRefCount; // ��¼��ͼ�����ж��ٸ� Sprite ���ڱ�ʹ��
        public List<Action<SpriteAtlas>> PendingCallbacks = new List<Action<SpriteAtlas>>();
        public bool IsLoading;
    }

    private Dictionary<string, AtlasRef> _atlasRecords = new Dictionary<string, AtlasRef>();
    private Dictionary<string, SpriteRef> _spriteRecords = new Dictionary<string, SpriteRef>();
    private Dictionary<int, string> _spriteIdToKey = new Dictionary<int, string>();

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
    // ·��ӳ�����
    // ==========================================
    private string GetBundlePath(string atlasName)
    {
        // ��Ӧ: StreamingAssets\AssetBundles\Test\test_atlas_atlas_blue.bundle
        string bundleName = $"test_atlas_atlas_{atlasName.ToLower()}.bundle";
        return Path.Combine(Application.streamingAssetsPath, "AssetBundles", "Test", bundleName);
    }

    private string GetAtlasAssetPath(string atlasName)
    {
        // ��Ӧ: Assets/Atlas/Blue/Blue_TestAtlas.spriteatlas
        return $"Assets/Atlas/{atlasName}/{atlasName}_TestAtlas.spriteatlas";
    }

    private string GetKey(string atlas, string sprite) => $"{atlas}_{sprite}";

    // ==========================================
    // ����ӿڣ�������ж�� (API ��ȫ����)
    // ==========================================

    public void LoadSprite(string atlasName, string spriteName, Image image, Action callBack = null)
    {
        string key = GetKey(atlasName, spriteName);

        LoadSpriteAsync(atlasName, spriteName, (sprite) =>
        {
            if (image == null)
            {
                if (sprite != null) ReleaseSprite(sprite);
                return;
            }

            if (sprite != null)
            {
                if (image.sprite != null && image.sprite != sprite)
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
            spriteRecord = new SpriteRef { RefCount = 0, IsLoading = true };
            _spriteRecords[key] = spriteRecord;
        }

        spriteRecord.RefCount++;

        if (!spriteRecord.IsLoading && spriteRecord.SpriteInstance != null)
        {
            onComplete?.Invoke(spriteRecord.SpriteInstance);
            return;
        }

        spriteRecord.PendingCallbacks.Add(onComplete);

        // ����� Sprite �Ѿ��ڼ��������У�ֱ�ӵȴ� callback ����
        if (spriteRecord.PendingCallbacks.Count > 1) return;

        // �����ײ�ͼ������
        LoadAtlasAsync(atlasName, (atlas) =>
        {
            if (atlas == null)
            {
                DispatchSpriteCallbacks(spriteRecord, null);
                return;
            }

            // ���ؼ������� Atlas ����ȡ Sprite ��ȥ�� (Clone) ��׺���棬��ֹ GC ���ظ��ڴ�
            Sprite instance = atlas.GetSprite(spriteName);
            if (instance != null)
            {
                instance.name = spriteName;
                spriteRecord.SpriteInstance = instance;
                _spriteIdToKey[instance.GetInstanceID()] = key;

                // ����ͼ����������ü���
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
        string assetPath = GetAtlasAssetPath(atlasName);

        // 1. �첽���� Bundle
        AssetBundleCreateRequest bundleReq = AssetBundle.LoadFromFileAsync(bundlePath);
        yield return bundleReq;

        if (bundleReq.assetBundle == null)
        {
            Debug.LogError($"[TraditionalAtlasManager] Failed to load bundle: {bundlePath}");
            DispatchAtlasCallbacks(atlasRecord, null);
            yield break;
        }

        atlasRecord.Bundle = bundleReq.assetBundle;

        // 2. �첽���� SpriteAtlas
        AssetBundleRequest assetReq = bundleReq.assetBundle.LoadAssetAsync<SpriteAtlas>(assetPath);
        yield return assetReq;

        SpriteAtlas atlas = assetReq.asset as SpriteAtlas;
        if (atlas == null)
        {
            Debug.LogError($"[TraditionalAtlasManager] Failed to load atlas asset: {assetPath}");
        }

        atlasRecord.Atlas = atlas;
        atlasRecord.IsLoading = false;

        DispatchAtlasCallbacks(atlasRecord, atlas);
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
    // �ͷ��߼�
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
                    Destroy(record.SpriteInstance); // �ͷ�ͨ�� GetSprite() ��¡������ʵ���ڴ�

                    // �ۼ�ͼ���� Sprite ����
                    string atlasName = key.Split('_')[0];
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
        // �����ͼ����û���κα������ Sprite����ȫж�� Bundle �ͷ��ڴ�
        if (atlasRecord.SpriteRefCount <= 0 && !atlasRecord.IsLoading)
        {
            if (atlasRecord.Bundle != null)
            {
                atlasRecord.Bundle.Unload(true); // true: ǿ������ͼ��������ϵ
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