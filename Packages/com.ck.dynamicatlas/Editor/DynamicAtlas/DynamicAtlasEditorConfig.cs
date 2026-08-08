using UnityEditor;
using UnityEngine;

namespace CK.DynamicAtlas.Editor
{
    /// <summary>
    /// Editor-side configuration for the DynamicAtlas build pipeline and demo tooling.
    /// All values default to the previously hard-coded constants so behaviour is
    /// unchanged unless a config asset is created and edited.
    ///
    /// Loading order:
    ///   1. An asset at "Assets/Editor/DynamicAtlasEditorConfig.asset" (create via the
    ///      "Assets/Create/CK/DynamicAtlas/Editor Config" menu) if present.
    ///   2. Otherwise an in-memory instance with default values.
    /// </summary>
    [CreateAssetMenu(menuName = "CK/DynamicAtlas/Editor Config", fileName = "DynamicAtlasEditorConfig")]
    public class DynamicAtlasEditorConfig : ScriptableObject
    {
        private const string DefaultAssetPath = "Assets/Editor/DynamicAtlasEditorConfig.asset";

        private static DynamicAtlasEditorConfig _default;

        /// <summary>Active editor config (asset if present, else defaults).</summary>
        public static DynamicAtlasEditorConfig Default
        {
            get
            {
                if (_default == null)
                    _default = AssetDatabase.LoadAssetAtPath<DynamicAtlasEditorConfig>(DefaultAssetPath);
                if (_default == null)
                    _default = CreateInstance<DynamicAtlasEditorConfig>();
                return _default;
            }
        }

        /// <summary>Re-load the config asset (call after creating/editing the asset).</summary>
        public static void Reload() => _default = null;

        // ==========================================
        // Compression
        // ==========================================
        [Header("Compression")]
        [Tooltip("编辑器压缩用 Padding（必须为 4 的倍数），与运行时 cfg.padding 对应")]
        public int compressionPadding = 4;

        [Tooltip("压缩输出总表文件名（位于 StreamingAssets 根）")]
        public string manifestFileName = "AtlasManifest.txt";

        // ==========================================
        // Demo / Test Tooling
        // ==========================================
        [Header("Demo / Test Tooling")]
        [Tooltip("CustomTextureImporter 自动设置导入格式的目标文件夹（须以 Assets/ 开头）")]
        public string textureImporterTargetFolder = "Assets/Atlas";

        [Tooltip("测试 AssetBundle 输出路径")]
        public string testAssetBundleOutputPath = "Assets/StreamingAssets/AssetBundles/Test";

        [Tooltip("测试图集导入最大尺寸")]
        public int testAtlasMaxTextureSize = 4096;

        [Header("Demo SpriteAtlas Packing")]
        public int testAtlasBlockOffset = 1;
        public bool testAtlasEnableRotation = false;
        public bool testAtlasEnableTightPacking = false;
        public int testAtlasPadding = 4;

        [Header("Demo SpriteAtlas Texture")]
        public bool testAtlasReadable = false;
        public bool testAtlasGenerateMipMaps = false;
        public bool testAtlasSRGB = true;
        public FilterMode testAtlasFilterMode = FilterMode.Bilinear;
    }
}
