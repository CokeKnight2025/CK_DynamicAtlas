using CK.DynamicAtlas.Runtime;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System;

public class SpriteHandler : IDynamicAtlasHandler
{
    private readonly AtlasManager _atlasManager;
    private readonly Dictionary<(string, string), Sprite> _sprites = new Dictionary<(string, string), Sprite>();
    private readonly Dictionary<(string, string), HashSet<Image>> _activeImages = new Dictionary<(string, string), HashSet<Image>>();

    public SpriteHandler(AtlasManager manager)
    {
        _atlasManager = manager;
        _atlasManager.Handler = this; // 注入 Handler
    }

    public void LoadSprite(string atlasName, string spriteName, Image image, Action onComplete)
    {
        var key = (atlasName, spriteName);

        if (image != null)
        {
            if (!_activeImages.ContainsKey(key))
                _activeImages[key] = new HashSet<Image>();
            _activeImages[key].Add(image);
        }

        // 委托底层请求纯净的 Region 数据
        _atlasManager.LoadRegion(atlasName, spriteName, (success) =>
        {
            if (success && _sprites.TryGetValue(key, out var sprite))
            {
                if (image != null) image.sprite = sprite;
            }
            onComplete?.Invoke();
        });
    }

    public void ReleaseSprite(string atlasName, string spriteName, Image image)
    {
        var key = (atlasName, spriteName);
        if (image != null)
        {
            if (_activeImages.TryGetValue(key, out var images))
            {
                images.Remove(image);
            }
            // 清理 Image 上的 Sprite 引用
            if (image.sprite != null && _sprites.TryGetValue(key, out var sprite) && image.sprite == sprite)
            {
                image.sprite = null;
            }
        }
        // 释放底层图集空间
        _atlasManager.ReleaseRegion(atlasName, spriteName);
    }

    public void OnDataLoaded(string atlasName, string spriteName, Texture2D atlasTexture, Rect pixelRect)
    {
        var key = (atlasName, spriteName);
        var sprite = Sprite.Create(atlasTexture, pixelRect, new Vector2(0.5f, 0.5f), 100.0f, 0, SpriteMeshType.FullRect);
        sprite.name = spriteName;
        _sprites[key] = sprite;

        if (_activeImages.TryGetValue(key, out var images))
        {
            images.RemoveWhere(img => img == null);
            foreach (var img in images) img.sprite = sprite;
        }
    }

    public void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlasTexture, Rect newPixelRect)
    {
        var key = (atlasName, spriteName);
        if (_sprites.TryGetValue(key, out var oldSprite))
        {
            Vector2 pivot = new Vector2(0.5f, 0.5f);
            if (oldSprite.rect.width > 0 && oldSprite.rect.height > 0)
            {
                pivot = new Vector2(oldSprite.pivot.x / oldSprite.rect.width, oldSprite.pivot.y / oldSprite.rect.height);
            }
            float ppu = oldSprite.pixelsPerUnit;
            Vector4 border = oldSprite.border;

            var newSprite = Sprite.Create(newAtlasTexture, newPixelRect, pivot, ppu, 0, SpriteMeshType.FullRect, border);
            newSprite.name = spriteName;

            _sprites[key] = newSprite;

            // 刷新所有激活中的Image引用，触发重绘
            if (_activeImages.TryGetValue(key, out var images))
            {
                images.RemoveWhere(img => img == null);
                foreach (var img in images)
                {
                    img.sprite = newSprite;
                    img.SetAllDirty();
                }
            }

            UnityEngine.Object.Destroy(oldSprite);
        }
    }

    public void OnDataReleased(string atlasName, string spriteName)
    {
        var key = (atlasName, spriteName);
        if (_sprites.TryGetValue(key, out var oldSprite))
        {
            UnityEngine.Object.Destroy(oldSprite);
            _sprites.Remove(key);
        }
        _activeImages.Remove(key);
    }

    public void FreeAll()
    {
        foreach (var sprite in _sprites.Values)
        {
            if (sprite != null) UnityEngine.Object.Destroy(sprite);
        }
        _sprites.Clear();
        _activeImages.Clear();
    }
}