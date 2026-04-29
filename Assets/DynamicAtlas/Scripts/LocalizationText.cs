using System.Collections.Generic;
using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// Dynamic Atlas multilingual text configuration.
    /// Stores key-value pairs for all log/error messages, supporting Chinese/English switching.
    /// </summary>
    public enum Language
    {
        English,
        Chinese
    }

    [CreateAssetMenu(menuName = "CK/DynamicAtlas/Localization", fileName = "LocalizationText")]
    public class LocalizationText : ScriptableObject
    {
        private static LocalizationText _instance;
        public static LocalizationText Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = Resources.Load<LocalizationText>("LocalizationText");
                    if (_instance == null)
                        _instance = CreateDefault();
                }
                return _instance;
            }
        }

        [Header("Language")]
        public Language currentLanguage = Language.English;

        // Serialized as two parallel arrays in inspector (same length as Keys)
        [Header("Keys")]
        public string[] keys;

        [Header("English")]
        [TextArea(1, 3)]
        public string[] englishTexts;

        [Header("Chinese")]
        [TextArea(1, 3)]
        public string[] chineseTexts;

        private Dictionary<string, string[]> _cache;

        private void BuildCache()
        {
            if (_cache != null) return;
            _cache = new Dictionary<string, string[]>();
            if (keys == null) return;
            for (int i = 0; i < keys.Length; i++)
            {
                string en = (englishTexts != null && i < englishTexts.Length) ? englishTexts[i] : keys[i];
                string zh = (chineseTexts != null && i < chineseTexts.Length) ? chineseTexts[i] : keys[i];
                _cache[keys[i]] = new[] { en, zh };
            }
        }

        /// <summary>
        /// Get text for the current language by key. Returns the key itself if not found.
        /// </summary>
        public string Get(string key)
        {
            BuildCache();
            if (_cache.TryGetValue(key, out var texts))
            {
                return texts[(int)currentLanguage];
            }
            return key;
        }

        /// <summary>
        /// Get formatted text with params (caller is responsible for argument count matching template).
        /// </summary>
        public string GetFormat(string key, params object[] args)
        {
            string template = Get(key);
            return string.Format(template, args);
        }

        public static void OverrideInstance(LocalizationText instance)
        {
            _instance = instance;
        }

        // ==========================================
        // Default built-in table (fallback when no Resources asset is present)
        // ==========================================
        public static LocalizationText CreateDefault()
        {
            var asset = CreateInstance<LocalizationText>();
            asset.currentLanguage = Language.English;

            // Build key / en / zh arrays
            var list = new List<(string key, string en, string zh)>();

            // AtlasManager
            list.Add((LogKeys.SpriteNotFound, "Sprite not found: {0}", "找不到精灵: {0}"));
            list.Add((LogKeys.AllocFailed, "[AtlasManager] Allocation failed for {0}. Triggering Immediate Repack!", "[AtlasManager] 分配失败: {0}。触发即时重排！"));
            list.Add((LogKeys.AtlasFullAfterRepack, "[AtlasManager] Global Atlas Full! Cannot pack {0} even after repack.", "[AtlasManager] 全局图集已满！重排后仍无法打包 {0}。"));
            list.Add((LogKeys.HitLowWatermark, "[AtlasManager] Hit Low Watermark ({0:P0}).", "[AtlasManager] 触及低水位线 ({0:P0})。"));
            list.Add((LogKeys.TriggerAsyncRepack, "Triggering Async Repack.", "触发异步重排。"));
            list.Add((LogKeys.ImmediateRepackFailed, "[AtlasManager] Immediate Repack Failed to fit {0}! Storage is absolutely full.", "[AtlasManager] 即时重排无法容纳 {0}！存储已满。"));
            list.Add((LogKeys.ImmediateRepackComplete, "[AtlasManager] Immediate Repack Complete in {0}ms.", "[AtlasManager] 即时重排完成，耗时 {0}ms。"));
            list.Add((LogKeys.AsyncRepackComplete, "[AtlasManager] Async Repack Complete.", "[AtlasManager] 异步重排完成。"));
            list.Add((LogKeys.BatchFailed, "Failed to load sprite (batch check): {0}", "加载精灵失败（批次检查）: {0}"));

            // AtlasDataLoader
            list.Add((LogKeys.ManifestNotFound, "Manifest not found: {0}", "找不到清单文件: {0}"));
            list.Add((LogKeys.SpriteNotInAtlas, "Sprite {0} not found in atlas {1}", "图集 {1} 中找不到精灵 {0}"));
            list.Add((LogKeys.LoaderCallbackError, "Error in AtlasDataLoader callback: {0}", "AtlasDataLoader 回调出错: {0}"));
            list.Add((LogKeys.AtlasFilesNotFound, "Atlas files not found: {0}", "找不到图集文件: {0}"));
            list.Add((LogKeys.PoolExhausted, "[FixedTexturePool] Pool exhausted for size {0}, creating temp texture.", "[FixedTexturePool] 尺寸 {0} 的池子已耗尽，创建临时纹理。"));
            list.Add((LogKeys.PoolSizeTooLarge, "[FixedTexturePool] Requested size {0} is too large for the pool!", "[FixedTexturePool] 请求的尺寸 {0} 超出池子上限！"));
            list.Add((LogKeys.IOError, "IO Error: {0}", "IO 错误: {0}"));

            // AtlasDataCompression (Editor)
            list.Add((LogKeys.TargetFolderNotFound, "Target folder not found: {0}", "目标文件夹未找到: {0}"));
            list.Add((LogKeys.AtlasManifestGenerated, "[Atlas] Manifest generated: {0}", "[Atlas] 总表已生成: {0}"));
            list.Add((LogKeys.CompressionCompleted, "Atlas Data Compression Completed.", "图集数据压缩完成。"));
            list.Add((LogKeys.UnsupportedFormat, "Texture {0} format is {1}, only DXT5/ASTC_4x4/ETC2_RGBA8/BC7 are supported. Skipped.", "图片 {0} 格式为 {1}，仅支持 DXT5, ASTC_4x4, ETC2_RGBA8 或 BC7，跳过。"));
            list.Add((LogKeys.SizeTooLarge, "Texture {0} is too large ({1}x{2}). Skipped.", "图片 {0} 尺寸过大 ({1}x{2})，跳过。"));
            list.Add((LogKeys.DataSizeMismatch, "Texture {0} raw data length ({1}) mismatch expected ({2}), possibly contains mipmaps!", "图片 {0} 的底层数据长度({1})与预期({2})不符，可能包含 Mipmap 或其他异常！"));
            list.Add((LogKeys.FormatNotSupported, "Texture {0} format is not supported ({1})!", "图片 {0} 格式不支持 ({1})！"));

            asset.keys = new string[list.Count];
            asset.englishTexts = new string[list.Count];
            asset.chineseTexts = new string[list.Count];

            for (int i = 0; i < list.Count; i++)
            {
                asset.keys[i] = list[i].key;
                asset.englishTexts[i] = list[i].en;
                asset.chineseTexts[i] = list[i].zh;
            }

            return asset;
        }
    }

    // ==========================================
    // Log Key Constants — all Debug calls reference these
    // ==========================================
    public static class LogKeys
    {
        // AtlasManager
        public const string SpriteNotFound = "Log_SpriteNotFound";
        public const string AllocFailed = "Log_AllocFailed";
        public const string AtlasFullAfterRepack = "Log_AtlasFullAfterRepack";
        public const string HitLowWatermark = "Log_HitLowWatermark";
        public const string TriggerAsyncRepack = "Log_TriggerAsyncRepack";
        public const string ImmediateRepackFailed = "Log_ImmediateRepackFailed";
        public const string ImmediateRepackComplete = "Log_ImmediateRepackComplete";
        public const string AsyncRepackComplete = "Log_AsyncRepackComplete";
        public const string BatchFailed = "Log_BatchFailed";

        // AtlasDataLoader
        public const string ManifestNotFound = "Log_ManifestNotFound";
        public const string SpriteNotInAtlas = "Log_SpriteNotInAtlas";
        public const string LoaderCallbackError = "Log_LoaderCallbackError";
        public const string AtlasFilesNotFound = "Log_AtlasFilesNotFound";
        public const string PoolExhausted = "Log_PoolExhausted";
        public const string PoolSizeTooLarge = "Log_PoolSizeTooLarge";
        public const string IOError = "Log_IOError";

        // AtlasDataCompression (Editor)
        public const string TargetFolderNotFound = "Log_TargetFolderNotFound";
        public const string AtlasManifestGenerated = "Log_AtlasManifestGenerated";
        public const string CompressionCompleted = "Log_CompressionCompleted";
        public const string UnsupportedFormat = "Log_UnsupportedFormat";
        public const string SizeTooLarge = "Log_SizeTooLarge";
        public const string DataSizeMismatch = "Log_DataSizeMismatch";
        public const string FormatNotSupported = "Log_FormatNotSupported";
    }
}
