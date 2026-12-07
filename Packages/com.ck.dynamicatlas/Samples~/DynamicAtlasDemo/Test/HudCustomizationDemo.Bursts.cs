using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
    public sealed partial class HudCustomizationDemo
    {
        [Header("Icon bursts")]
        [SerializeField, Range(8, 128)] private int iconsPerClick = 64;
        [SerializeField, Range(128, 1024)] private int poolCapacity = 384;

        private struct FlyingIcon
        {
            public Image Image;
            public RectTransform Rect;
            public string Atlas, Key;
            public Vector2 Position, Velocity;
            public float Age, Lifetime, Rotation, Spin;
        }

        private readonly List<(string atlas, string[] keys)> burstSeries = new List<(string, string[])>();
        private FlyingIcon[] particles;
        private RectTransform burstLayer;
        private Text burstStats;
        private int nextSlot, activeIcons, lastStatsCount = -1, spriteVersion = -1;
        private float nextStatsTime;

        private void BuildBurstPool()
        {
            for (int i = 0; i < Series.Length; i++) burstSeries.Add((Series[i], catalog[i]));
            foreach (string atlas in new[] { "kenney_medals-PNG", "kenney_emotes-pack-PNG-Vector-Style_1" })
                burstSeries.Add((atlas, ReadCatalog(atlas)));

            burstLayer = Box(map, "Icon bursts", 0, 0, 0, 0);
            burstLayer.anchorMin = Vector2.zero;
            burstLayer.anchorMax = Vector2.one;
            burstLayer.pivot = Vector2.one * .5f;
            burstLayer.gameObject.AddComponent<Canvas>();
            equipped[2].transform.SetAsLastSibling();
            particles = new FlyingIcon[Mathf.Clamp(poolCapacity, 128, 1024)];
            for (int i = 0; i < particles.Length; i++)
            {
                var image = Icon(burstLayer, "Burst icon " + i, 0, 0, 32);
                Center(image.rectTransform, 0, 0);
                image.enabled = false;
                particles[i].Image = image;
                particles[i].Rect = image.rectTransform;
            }
        }

        private void BurstAt(Vector2 screenPoint, Camera eventCamera)
        {
            if (particles == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    burstLayer, screenPoint, eventCamera, out Vector2 origin)) return;

            int count = Mathf.Clamp(iconsPerClick, 1, particles.Length);
            for (int i = 0; i < count; i++)
            {
                ref FlyingIcon icon = ref particles[nextSlot];
                nextSlot = (nextSlot + 1) % particles.Length;
                if (icon.Key != null) Recycle(ref icon);
                var series = burstSeries[Random.Range(0, burstSeries.Count)];
                icon.Atlas = series.atlas;
                icon.Key = series.keys[Random.Range(0, series.keys.Length)];
                cache.Retain(icon.Atlas, icon.Key, null);
                icon.Image.sprite = cache.GetSprite(icon.Atlas, icon.Key);
                icon.Image.enabled = icon.Image.sprite != null;
                icon.Position = origin;
                icon.Rect.anchoredPosition = origin;
                float angle = Mathf.Lerp(14, 166, (i + Random.value) / count) * Mathf.Deg2Rad;
                icon.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(210f, 560f);
                icon.Rotation = Random.Range(-30f, 30f);
                icon.Rect.localRotation = Quaternion.Euler(0, 0, icon.Rotation);
                icon.Spin = Random.Range(-220f, 220f);
                icon.Rect.sizeDelta = Vector2.one * Random.Range(23f, 45f);
                icon.Age = 0;
                icon.Lifetime = Random.Range(1.6f, 2.4f);
                activeIcons++;
            }
            nextStatsTime = 0;
        }

        private void Recycle(ref FlyingIcon icon)
        {
            icon.Image.enabled = false;
            icon.Image.sprite = null;
            cache.Release(icon.Atlas, icon.Key);
            icon.Key = null;
            activeIcons--;
        }

        private void LateUpdate()
        {
            if (particles == null) return;
            float dt = Time.unscaledDeltaTime;
            bool spritesChanged = spriteVersion != cache.PreviewVersion;
            spriteVersion = cache.PreviewVersion;
            for (int i = 0; activeIcons > 0 && i < particles.Length; i++)
            {
                ref FlyingIcon icon = ref particles[i];
                if (icon.Key == null) continue;
                if (spritesChanged)
                {
                    var sprite = cache.GetSprite(icon.Atlas, icon.Key);
                    if (icon.Image.sprite != sprite)
                    {
                        icon.Image.sprite = sprite;
                        icon.Image.enabled = sprite != null;
                        if (sprite && icon.Age < 0) icon.Age = 0;
                    }
                }
                // A cold sprite begins its flight at the click, even if streaming takes several frames.
                if (!icon.Image.enabled)
                {
                    icon.Age -= dt;
                    if (icon.Age < -5f) Recycle(ref icon);
                    continue;
                }
                icon.Age += dt;
                icon.Velocity.y -= 670f * dt;
                icon.Position += icon.Velocity * dt;
                icon.Rotation += icon.Spin * dt;
                icon.Rect.anchoredPosition = icon.Position;
                icon.Rect.localRotation = Quaternion.Euler(0, 0, icon.Rotation);
                if (icon.Age >= icon.Lifetime || icon.Position.y < burstLayer.rect.yMin - 32)
                    Recycle(ref icon);
            }

            if (lastStatsCount != activeIcons && Time.unscaledTime >= nextStatsTime)
            {
                RefreshBurstStats();
                nextStatsTime = Time.unscaledTime + .12f;
            }
            RefreshAtlasPreview();
        }

        private void RefreshBurstStats()
        {
            burstStats.text = language == CK.DynamicAtlas.Runtime.Language.Chinese
                ? $"每次 {iconsPerClick} 枚     使用中 {activeIcons} / {particles.Length}"
                : $"{iconsPerClick} per burst     Pool  {activeIcons} / {particles.Length}";
            lastStatsCount = activeIcons;
        }
    }
}
