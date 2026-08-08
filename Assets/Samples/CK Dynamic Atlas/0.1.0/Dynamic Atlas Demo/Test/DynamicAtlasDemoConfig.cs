using UnityEngine;

namespace CK.DynamicAtlas.Demo
{
    /// <summary>
    /// Demo / test parameters for the SampleScene comparison (dynamic vs traditional atlas).
    /// All values default to the previously hard-coded test constants, so behaviour is
    /// unchanged unless a config asset is created and assigned.
    ///
    /// Usage: create an asset via "Assets/Create/CK/DynamicAtlas/Demo Config" and assign
    /// it to <see cref="AtlasManagerTest.demoConfig"/> in the Inspector. When left empty,
    /// an in-memory instance with default values is used.
    /// </summary>
    [CreateAssetMenu(menuName = "CK/DynamicAtlas/Demo Config", fileName = "DynamicAtlasDemoConfig")]
    public class DynamicAtlasDemoConfig : ScriptableObject
    {
        [Header("Pool / UI")]
        [Tooltip("UI 图片池大小")]
        public int imagePoolSize = 220;
        [Tooltip("内置字体资源名")]
        public string defaultFontName = "LegacyRuntime.ttf";
        [Tooltip("测试 Canvas 参考分辨率")]
        public Vector2 canvasReferenceResolution = new Vector2(1080, 1920);
        [Tooltip("测试网格单元尺寸")]
        public Vector2 gridCellSize = new Vector2(80, 80);
        [Tooltip("测试网格间距")]
        public Vector2 gridSpacing = new Vector2(10, 10);
        [Tooltip("测试面板垂直间距")]
        public float panelSpacing = 8f;

        [Header("Random")]
        [Tooltip("固定随机种子，保证测试可复现")]
        public int randomSeed = 19921001;

        [Header("Loading / Locality")]
        [Tooltip("空间局部性测试加载数量")]
        public int spaceLocalityCount = 80;
        [Tooltip("生命周期测试数量")]
        public int lifecycleCount = 50;
        [Tooltip("生命周期测试间隔（秒）")]
        public float lifecycleInterval = 2.0f;
        [Tooltip("滚动测试帧间隔（秒）")]
        public float scrollInterval = 0.2f;
        [Tooltip("极限工况每图集取图数")]
        public int extremePerAtlasCount = 4;
        [Tooltip("滚动放大版取图数")]
        public int scrollMagnifiedCount = 50;

        [Header("Repack / Boundary Test")]
        [Tooltip("异步重排测试临时高水位")]
        public float repackHighWatermark = 0.02f;
        [Tooltip("异步重排测试临时低水位")]
        public float repackLowWatermark = 0.005f;
        [Tooltip("重排测试保留数量")]
        public int repackKeepCount = 30;
        [Tooltip("边界测试干扰加载跳过数量")]
        public int edgeCaseSkipCount = 150;
        [Tooltip("边界测试干扰加载取图数量")]
        public int edgeCaseTakeCount = 50;
        [Tooltip("边界测试观察时间（秒）")]
        public float edgeCaseObserveSeconds = 2.0f;

        [Header("Timeouts")]
        public float timeoutShort = 0.5f;
        public float timeoutMedium = 1.0f;
        public float timeoutLong = 3f;
        public float timeoutMax = 5f;
    }
}
