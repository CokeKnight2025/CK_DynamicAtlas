using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// DynamicAtlas 静态门面，提供最简化的全局访问入口。
    /// 适合快速集成；需要多实例或精细控制时，请直接使用 AtlasManager 组件。
    /// </summary>
    public static class DynamicAtlas
    {
        private static AtlasManager _instance;
        private static readonly object _lock = new object();

        /// <summary>
        /// 全局单例 AtlasManager。首次访问时自动创建 GameObject 并初始化。
        /// </summary>
        public static AtlasManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        if (_instance == null)
                        {
                            var go = new GameObject("[DynamicAtlas]");
                            _instance = go.AddComponent<AtlasManager>();
                            _instance.Init(DynamicAtlasConfig.Default);
                            Object.DontDestroyOnLoad(go);
                        }
                    }
                }
                return _instance;
            }
        }

        /// <summary>
        /// 是否已初始化（不触发自动创建）。
        /// </summary>
        public static bool IsInitialized => _instance != null;

        /// <summary>
        /// 请求加载指定图集中的 Sprite 区域。
        /// </summary>
        /// <param name="atlasName">图集名（对应 StreamingAssets 下的 .sasdata 文件名）</param>
        /// <param name="spriteName">Sprite 名</param>
        /// <param name="onComplete">加载完成回调，true=成功</param>
        public static void EnsureRegionLoaded(string atlasName, string spriteName, System.Action<bool> onComplete)
        {
            Instance.EnsureRegionLoaded(atlasName, spriteName, onComplete);
        }

        /// <summary>
        /// 卸载指定图集中的 Sprite 区域。
        /// </summary>
        public static void UnloadRegion(string atlasName, string spriteName)
        {
            if (IsInitialized) Instance.UnloadRegion(atlasName, spriteName);
        }

        /// <summary>
        /// 设置数据加载/重排/释放的回调处理器。
        /// </summary>
        public static void SetHandler(IDynamicAtlasHandler handler)
        {
            Instance.Handler = handler;
        }

        /// <summary>
        /// 获取当前全局运行时图集纹理（只读）。
        /// </summary>
        public static Texture2D GetRuntimeAtlas() => IsInitialized ? Instance.RuntimeAtlas : null;

        /// <summary>
        /// 释放所有已加载区域并重置状态。
        /// </summary>
        public static void FreeAll()
        {
            if (IsInitialized) Instance.FreeAll();
        }

        /// <summary>
        /// 销毁单例（场景切换或退出时调用）。
        /// </summary>
        public static void DestroyInstance()
        {
            if (_instance != null)
            {
                Object.Destroy(_instance.gameObject);
                _instance = null;
            }
        }
    }
}
