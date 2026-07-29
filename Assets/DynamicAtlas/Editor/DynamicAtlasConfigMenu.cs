using UnityEditor;
using UnityEngine;
using CK.DynamicAtlas.Runtime;

namespace CK.DynamicAtlas.Editor
{
    /// <summary>
    /// DynamicAtlasConfig 的 Editor 菜单项，提供一键创建默认配置的入口。
    /// </summary>
    public static class DynamicAtlasConfigMenu
    {
        private const string ConfigDir = "Assets/Resources";
        private const string ConfigPath = "Assets/Resources/DynamicAtlasConfig.asset";

        [MenuItem("Tools/CK/DynamicAtlas/Create Default Config", false, 100)]
        public static void CreateDefaultConfig()
        {
            if (!System.IO.Directory.Exists(ConfigDir))
            {
                System.IO.Directory.CreateDirectory(ConfigDir);
            }

            var existing = AssetDatabase.LoadAssetAtPath<DynamicAtlasConfig>(ConfigPath);
            if (existing != null)
            {
                EditorUtility.DisplayDialog("DynamicAtlas", "DynamicAtlasConfig already exists at:\n" + ConfigPath, "OK");
                Selection.activeObject = existing;
                return;
            }

            var config = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = config;
            Debug.Log($"[DynamicAtlas] Created default config at: {ConfigPath}");
        }
    }
}
