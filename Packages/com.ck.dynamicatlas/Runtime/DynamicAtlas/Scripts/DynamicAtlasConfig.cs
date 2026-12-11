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

        [Min(0), Tooltip("单个 AtlasManager 每帧最多上传的图片数，0 表示不限制。Resident 与 Stream 共用额度。")]
        public int maxUploadsPerFrame = 0;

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

        // D01：packerGridSize / packerBuckets 已移除——运行时装箱固定使用 GuillotierePacker，
        // 这两个参数无任何消费者，对外暴露无效复杂度。旧配置资产中的同名序列化字段会被 Unity 自动忽略。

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

        [Tooltip("压缩时单张图片最大允许边长（像素，含两侧 Padding；默认 520 可容纳 512 像素源图及默认 Padding）")]
        public int compressionMaxTextureSize = 520;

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

        /// <summary>
        /// R-08 配置校验：非法配置在进入底层（IO / 装箱 / GPU 拷贝）之前明确失败。
        /// 校验规则（全部为 4×4 block / 16 bytes-per-block 实现契约的前置条件）：
        ///   atlasSize 为正且为 2 的幂；padding 为 4 的倍数；低水位 ≤ 高水位；
        ///   maxBatchCount/maxBatchSize/minContainerSize/ioReadBufferSize 为正；
        ///   TextureFormat 属于受支持集合（block 压缩格式）。
        /// 任一非法即抛 <see cref="System.ArgumentException"/>。
        /// </summary>
        /// <param name="cfg">待校验配置（null 时由调用方先回退 Default）。</param>
        /// <param name="context">错误前缀（如 "AtlasManager.Init"），便于定位来源。</param>
        public static void Validate(DynamicAtlasConfig cfg, string context)
        {
            if (cfg == null) throw new System.ArgumentNullException(nameof(cfg), $"{context}: config 为 null");

            string prefix = string.IsNullOrEmpty(context) ? "DynamicAtlasConfig" : context;

            if (!AtlasDataLayout.IsSupportedAtlasSize(cfg.atlasSize))
                throw new System.ArgumentException($"{prefix}: atlasSize 必须为可分配的 2 的幂且至少为 4，当前={cfg.atlasSize}");

            if (cfg.padding < 0 || (cfg.padding % 4) != 0 || 2L * cfg.padding >= cfg.atlasSize)
                throw new System.ArgumentException($"{prefix}: padding 必须为 4 的非负倍数，且两侧填充总量必须小于 atlasSize，当前={cfg.padding}");

            if (cfg.lowWatermark > cfg.highWatermark)
                throw new System.ArgumentException($"{prefix}: lowWatermark({cfg.lowWatermark}) 不得大于 highWatermark({cfg.highWatermark})");

            if (cfg.maxUploadsPerFrame < 0)
                throw new System.ArgumentException($"{prefix}: maxUploadsPerFrame 不能为负，当前={cfg.maxUploadsPerFrame}");
            if (cfg.maxBatchCount <= 0)
                throw new System.ArgumentException($"{prefix}: maxBatchCount 必须为正，当前={cfg.maxBatchCount}");
            if (cfg.maxBatchSize <= 0)
                throw new System.ArgumentException($"{prefix}: maxBatchSize 必须为正，当前={cfg.maxBatchSize}");
            if (cfg.minContainerSize <= 0)
                throw new System.ArgumentException($"{prefix}: minContainerSize 必须为正，当前={cfg.minContainerSize}");
            if (cfg.ioReadBufferSize <= 0)
                throw new System.ArgumentException($"{prefix}: ioReadBufferSize 必须为正，当前={cfg.ioReadBufferSize}");

            // CO-09：atlasSize 最小可用尺寸——必须能容纳至少一个 minContainerSize 的容器
            if (cfg.atlasSize < cfg.minContainerSize)
                throw new System.ArgumentException($"{prefix}: atlasSize({cfg.atlasSize}) 必须 ≥ minContainerSize({cfg.minContainerSize})");

            // CO-09：minContainerSize 必须是 2 的幂且 ≥ 4（4×4 block 契约）
            if (cfg.minContainerSize < 4 || (cfg.minContainerSize & (cfg.minContainerSize - 1)) != 0)
                throw new System.ArgumentException($"{prefix}: minContainerSize 必须为 2 的幂且 ≥ 4，当前={cfg.minContainerSize}");

            // CO-09：maxConcurrentLoadTasks 必须 ≥ 1（为零时调度循环永不取请求）
            if (cfg.maxConcurrentLoadTasks < 1)
                throw new System.ArgumentException($"{prefix}: maxConcurrentLoadTasks 必须 ≥ 1，当前={cfg.maxConcurrentLoadTasks}");

            // CO-09：水位线必须为有限数且在 [0,1] 范围内
            if (float.IsNaN(cfg.highWatermark) || float.IsInfinity(cfg.highWatermark))
                throw new System.ArgumentException($"{prefix}: highWatermark 必须为有限数，当前={cfg.highWatermark}");
            if (float.IsNaN(cfg.lowWatermark) || float.IsInfinity(cfg.lowWatermark))
                throw new System.ArgumentException($"{prefix}: lowWatermark 必须为有限数，当前={cfg.lowWatermark}");
            if (cfg.lowWatermark < 0f || cfg.highWatermark > 1f)
                throw new System.ArgumentException($"{prefix}: 水位线必须在 [0,1] 范围内，当前 low={cfg.lowWatermark} high={cfg.highWatermark}");

            // CO-09：asyncRepackPerFrame 与 watermarkCheckInterval 必须为正
            if (cfg.asyncRepackPerFrame <= 0)
                throw new System.ArgumentException($"{prefix}: asyncRepackPerFrame 必须为正，当前={cfg.asyncRepackPerFrame}");
            if (cfg.watermarkCheckInterval <= 0f)
                throw new System.ArgumentException($"{prefix}: watermarkCheckInterval 必须为正，当前={cfg.watermarkCheckInterval}");

            // CO-09：resident 相关参数非负
            if (cfg.residentThresholdBytes < 0)
                throw new System.ArgumentException($"{prefix}: residentThresholdBytes 不得为负，当前={cfg.residentThresholdBytes}");
            if (cfg.residentAutoReleaseSeconds < 0f)
                throw new System.ArgumentException($"{prefix}: residentAutoReleaseSeconds 不得为负，当前={cfg.residentAutoReleaseSeconds}");

            ValidateTextureFormat(cfg.GetPlatformTextureFormat(), prefix);
        }

        /// <summary>校验目标纹理格式是否满足 4×4 block / 16 bytes-per-block 的实现契约。</summary>
        public static void ValidateTextureFormat(TextureFormat format, string context)
        {
            switch (format)
            {
                case TextureFormat.DXT5:
                case TextureFormat.ETC2_RGBA8:
                case TextureFormat.BC7:
                case TextureFormat.ASTC_4x4:
                    return;
                default:
                    throw new System.ArgumentException(
                        $"{(string.IsNullOrEmpty(context) ? "DynamicAtlasConfig" : context)}: " +
                        $"TextureFormat {format} 不受支持——本实现要求 4×4 block、16 bytes/block 的块压缩格式" +
                        "（DXT5 / ETC2_RGBA8 / BC7 / ASTC_4x4）");
            }
        }
    }
}
