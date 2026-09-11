using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CK.DynamicAtlas.COValidation.EditorTools
{
    /// <summary>
    /// 构建 CO-01~CO-10 人工验证节点（4-1~4-5）的 5 个测试场景。
    /// 菜单：Tools/CO/Build Validation Scenes（可重复执行，幂等覆盖）。
    /// 每个场景 = Camera + Directional Light + 对应验证组件（组件在 Assets/COValidation/，运行时程序集）。
    /// </summary>
    public static class COValidationSceneBuilder
    {
        private const string SceneDir = "Assets/Scenes/COValidation";

        private struct SceneSpec
        {
            public string FileName;
            public string NodeName;
            public System.Type ComponentType;
        }

        private static readonly SceneSpec[] Specs =
        {
            new SceneSpec { FileName = "CO01_R03_LateIoResult",     NodeName = "CO01_R03_LateIoResult",     ComponentType = typeof(CO01_R03_LateIoResult) },
            new SceneSpec { FileName = "CO02_R04_ManifestMismatch", NodeName = "CO02_R04_ManifestMismatch", ComponentType = typeof(CO02_R04_ManifestMismatch) },
            new SceneSpec { FileName = "CO03_R05_CancelPack",       NodeName = "CO03_R05_CancelPack",       ComponentType = typeof(CO03_R05_CancelPack) },
            new SceneSpec { FileName = "CO04_LZ4_GarbageData",      NodeName = "CO04_LZ4_GarbageData",      ComponentType = typeof(CO04_LZ4_GarbageData) },
            new SceneSpec { FileName = "CO05_BuildLockConflict",    NodeName = "CO05_BuildLockGuidance",    ComponentType = typeof(CO05_BuildLockGuidance) },
        };

        [MenuItem("Tools/CO/Build Validation Scenes", priority = 0)]
        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder(SceneDir))
                AssetDatabase.CreateFolder("Assets/Scenes", "COValidation");

            var prevSetup = EditorSceneManager.GetSceneManagerSetup();

            foreach (var spec in Specs)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.12f, 0.14f);
                camGo.transform.position = new Vector3(0, 1, -10);

                var lightGo = new GameObject("Directional Light");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1f;
                lightGo.transform.rotation = Quaternion.Euler(50, -30, 0);

                var nodeGo = new GameObject(spec.NodeName);
                nodeGo.AddComponent(spec.ComponentType); // 现在组件在运行时程序集，可正常序列化

                string path = $"{SceneDir}/{spec.FileName}.unity";
                EditorSceneManager.SaveScene(scene, path);
                Debug.Log($"[CO-Scene] 已构建场景: {path}（组件 {spec.ComponentType.Name} 已挂载）");
            }

            if (prevSetup != null && prevSetup.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(prevSetup);
            else
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            AssetDatabase.Refresh();
            Debug.Log($"[CO-Scene] 完成：{Specs.Length} 个验证场景已生成到 {SceneDir}/。请逐个打开 Play 验证 4-1~4-4；4-5 走 Tools/CO/4-5 BuildLock 菜单。");
        }
    }
}
