using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// 动态图集全局配置，提取所有硬编码参数为 ScriptableObject，便于跨平台、跨项目复用。
    /// 默认配置通过 Resources.Load 加载，存放在 Resources/DynamicAtlasConfig.asset。
    /// </summary>
    [CreateAssetMenu(menuName = "CK/DynamicAtlas/Config", fileName = "DynamicAtlasConfig")]
    public class DynamicAtlasConfig : ScriptableObject
    {
        private static DynamicAtlasConfig _default;
        public static DynamicAtlasConfig Default
        {
            get
            {
                if (_default == null)
                    _default = Resources.Load<DynamicAtlasConfig>("DynamicAtlasConfig");
                if (_default == null)
                    _default = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
                return _default;
            }
        }

        // ==========================================
        // Atlas Core
        // ==========================================
        [Header("Atlas Core")]
        [Tooltip("运行时图集总尺寸（正方形）")]
        public int atlasSize = 4096;

        [Tooltip("每个 Sprite 四周的 Padding 像素数（必须为 4 的倍数）")]
        public int padding = 4;

        [Tooltip("Sprite 默认 Pixels Per Unit")]
        public float defaultPixelsPerUnit = 100.0f;

        // ==========================================
        // Batch Loading
        // ==========================================
        [Header("Batch Loading")]
        [Tooltip("单批次最大请求数量")]
        public int maxBatchCount = 50;

        [Tooltip("单批次最大累计字节数")]
        public long maxBatchSize = 1024 * 1024; // 1 MB

        // ==========================================
        // Repack / Watermark
        // ==========================================
        [Header("Repack / Watermark")]
        [Range(0f, 1f)]
        [Tooltip("高水位线：超过此比例后标记已触顶")]
        public float highWatermark = 0.75f;

        [Range(0f, 1f)]
        [Tooltip("低水位线：低于此比例后触发异步重排")]
        public float lowWatermark = 0.25f;

        [Tooltip("异步重排时每帧处理的图片数量")]
        public int asyncRepackPerFrame = 20;

        [Tooltip("水位线检测间隔（秒）")]
        public float watermarkCheckInterval = 1.0f;

        // ==========================================
        // Load Queue
        // ==========================================
        [Header("Load Queue")]
        [Tooltip("加载队列单帧并发任务上限")]
        public int maxConcurrentLoadTasks = 50;

        // ==========================================
        // Streaming / Resident
        // ==========================================
        [Header("Streaming / Resident")]
        [Tooltip("常驻内存阈值（字节）：总大小 ≤ 该值的图集走常驻内存流，否则走异步流式读取")]
        public long residentThresholdBytes = 5 * 1024 * 1024;

        [Tooltip("常驻图集在无访问后自动释放的秒数")]
        public float residentAutoReleaseSeconds = 30f;

        [Tooltip("异步流式读取的 IO 读缓冲区初始大小（字节）")]
        public int ioReadBufferSize = 512 * 512;

        [Tooltip("单个 Sprite 分配的最小容器边长（像素，2 的幂）")]
        public int minContainerSize = 64;

        // ==========================================
        // RectPacker
        // ==========================================
        [Header("RectPacker")]
        [Tooltip("打包器网格尺寸（必须是 64 的倍数）")]
        public int packerGridSize = 1024;

        [Tooltip("分级 Bucket 阈值数组，用于加速分配查找")]
        public int[] packerBuckets = { 8, 16, 24, 32, 48, 64, 96, 128, 256, 512, 1024 };

        // ==========================================
        // Texture Pool
        // ==========================================
        [Header("Texture Pool")]
        [Tooltip("池化容器尺寸数组（必须是 2 的幂次方）")]
        public int[] poolSizes = { 64, 128, 256, 512 };

        [Tooltip("每个尺寸预分配数量，与 poolSizes 一一对应")]
        public int[] poolCounts = { 30, 20, 10, 5 };

        // ==========================================
        // Streaming / Path
        // ==========================================
        [Header("Streaming")]
        [Tooltip("StreamingAssets 下图集资源的相对基路径")]
        public string atlasBaseDirectory = "Atlas";

        // ==========================================
        // Platform Texture Format
        // ==========================================
        [Header("Platform")]
        [Tooltip("PC 平台默认纹理格式")]
        public TextureFormat standaloneTextureFormat = TextureFormat.DXT5;

        [Tooltip("移动平台默认纹理格式")]
        public TextureFormat mobileTextureFormat = TextureFormat.ASTC_4x4;

        // ==========================================
        // Debug
        // ==========================================
        [Header("Debug")]
        [Tooltip("是否在 Editor 中创建调试用 Canvas 可视化 Runtime Atlas")]
        public bool enableDebugCanvas = true;

        [Tooltip("调试 Canvas 的世界坐标位置（远离场景避免干扰）")]
        public Vector3 debugCanvasPosition = new Vector3(5000, 5000, 0);

        // ==========================================
        // Editor / Compression (build-time preprocessing)
        // ==========================================
        [Header("Editor / Compression")]
        [Tooltip("源图片资源根目录（相对于 Assets）")]
        public string atlasSourceDirectory = "Assets/Atlas";

        [Tooltip("压缩后输出目录（相对于 StreamingAssets）")]
        public string compressionOutputDirectory = "Atlas";

        [Tooltip("压缩时单张图片最大允许边长（像素）")]
        public int compressionMaxTextureSize = 512;

        [Tooltip("是否启用 LZ4 压缩（减小 StreamingAssets 体积，运行时自动解压）")]
        public bool useLZ4Compression = true;

        // ==========================================
        // Helper: 根据当前运行时平台返回纹理格式
        // ==========================================
        public TextureFormat GetPlatformTextureFormat()
        {
#if UNITY_ANDROID || UNITY_IOS
            return mobileTextureFormat;
#else
            return standaloneTextureFormat;
#endif
        }

        /// <summary>
        /// 在运行时不依赖 Resources 时手动注入配置（用于测试或自定义流程）
        /// </summary>
        public static void OverrideDefault(DynamicAtlasConfig config)
        {
            _default = config;
        }
    }
}
