using System;
using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// 动态图集全局配置,提取所有硬编码参数为 ScriptableObject,便于跨平台、跨项目复用。
    /// 默认配置通过 Resources.Load 加载,存放在 Resources/DynamicAtlasConfig.asset。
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
                {
                    _default = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
                    _default.InitializeDefaults();
                }
                return _default;
            }
        }

        public AtlasCoreConfig core;
        public AtlasPackingConfig packing;
        public AtlasLoadQueueConfig loadQueue;
        public AtlasStreamingConfig streaming;
        public AtlasMemoryConfig memory;
        public AtlasRepackConfig repack;
        public AtlasPlatformConfig platform;
        public AtlasDebugConfig debug;
        public AtlasEditorCompressionConfig editorCompression;

        private void OnEnable()
        {
            if (core.atlasSize == 0) InitializeDefaults();
        }

        private void InitializeDefaults()
        {
            core = new AtlasCoreConfig
            {
                atlasSize = 4096,
                paddingPixels = 4,
                defaultPixelsPerUnit = 100.0f,
                blockSize = 4,
                bytesPerBlock = 16,
                minimumContainerSize = 64
            };

            packing = new AtlasPackingConfig
            {
                backend = PackerBackend.Guillotiere,
                gridSize = 1024,
                bucketThresholds = new int[] { 8, 16, 24, 32, 48, 64, 96, 128, 256, 512, 1024 },
                allocationAlignmentX = 1,
                allocationAlignmentY = 1,
                smallSizeThreshold = 32,
                largeSizeThreshold = 256,
                initialPendingRequestCapacity = 128,
                initialRepackItemCapacity = 512,
                sortRepackByAreaDescending = true
            };

            loadQueue = new AtlasLoadQueueConfig
            {
                maxConcurrentLoadTasks = 50,
                maxIoBatchCount = 50,
                maxIoBatchBytes = 1024 * 1024,
                pendingIoInitialCapacity = 128,
                loadSortInitialCapacity = 64,
                sortIoByAtlasAndSprite = true
            };

            streaming = new AtlasStreamingConfig
            {
                atlasBaseDirectory = "Atlas",
                useLZ4Compression = true,
                initialReadBufferBytes = 512 * 512,
                maxReadBufferBytes = 2048 * 2048,
                asyncResultDrainLimitPerFrame = int.MaxValue,
                enableResidentStreamer = true,
                residentThresholdBytes = 5 * 1024 * 1024,
                residentAutoReleaseSeconds = 30f,
                residentMaxTotalBytes = 100 * 1024 * 1024,
                residentMaxFileCount = 20
            };

            memory = new AtlasMemoryConfig
            {
                texturePoolSizes = new int[] { 64, 128, 256, 512 },
                texturePoolPrewarmCounts = new int[] { 30, 20, 10, 5 },
                texturePoolMaxCounts = new int[] { 100, 80, 40, 20 },
                maxTexturePoolBytes = 50 * 1024 * 1024,
                prewarmTexturePools = false,
                makeRuntimeAtlasNoLongerReadable = true,
                makeContainerNoLongerReadable = false,
                clearNativeMemoryOnAllocate = false
            };

            repack = new AtlasRepackConfig
            {
                highWatermark = 0.75f,
                lowWatermark = 0.25f,
                asyncProcessPerFrame = 20,
                watermarkCheckIntervalSeconds = 1.0f,
                enableAsyncRepack = true,
                enableRescueRepack = true,
                deferredAssemblyInitialCapacity = 64,
                rescueQueueInitialCapacity = 32
            };

            platform = new AtlasPlatformConfig
            {
                standaloneTextureFormat = TextureFormat.DXT5,
                mobileTextureFormat = TextureFormat.ASTC_4x4
            };

            debug = new AtlasDebugConfig
            {
                enableDebugCanvas = true,
                enableBatchLog = false,
                enableRepackLog = true,
                enableMemoryLog = false
            };

            editorCompression = new AtlasEditorCompressionConfig
            {
                // 默认指向已通过 Package Manager 导入的 UPM Samples 图集目录
                atlasSourceDirectory = "Assets/Samples/CK Dynamic Atlas/0.1.0/Test Scenes/Atlas",
                compressionOutputDirectory = "Atlas",
                compressionMaxTextureSize = 512,
                useLZ4Compression = true
            };
        }

        public TextureFormat GetPlatformTextureFormat()
        {
#if UNITY_ANDROID || UNITY_IOS
            return platform.mobileTextureFormat;
#else
            return platform.standaloneTextureFormat;
#endif
        }

        /// <summary>
        /// 校验当前平台纹理格式与块压缩参数（blockSize / bytesPerBlock）是否匹配。
        /// 目前仅支持 4x4 块压缩格式（DXT5 / ETC2_RGBA8 / BC7 / ASTC_4x4），
        /// 如果配置了不兼容的格式（如 ASTC_6x6），整个 padding/偏移数学会静默错算。
        /// 在 AtlasManager.Init 时调用一次，不满足条件会输出明确错误。
        /// </summary>
        public bool ValidateBlockCompressionConfig()
        {
            TextureFormat fmt = GetPlatformTextureFormat();
            bool isSupported4x4 = fmt == TextureFormat.DXT5
                || fmt == TextureFormat.ETC2_RGBA8
                || fmt == TextureFormat.BC7
                || fmt == TextureFormat.ASTC_4x4;

            if (!isSupported4x4)
            {
                Debug.LogError($"[DynamicAtlasConfig] Unsupported texture format '{fmt}' for platform. " +
                    $"Only 4x4 block-compressed formats are supported (DXT5, ETC2_RGBA8, BC7, ASTC_4x4). " +
                    $"ASTC variants with larger blocks (6x6, 8x8, etc.) will silently corrupt padding math.");
                return false;
            }

            if (core.blockSize != 4 || core.bytesPerBlock != 16)
            {
                Debug.LogError($"[DynamicAtlasConfig] blockSize={core.blockSize}, bytesPerBlock={core.bytesPerBlock} " +
                    $"do not match the required 4x4 block compression (blockSize=4, bytesPerBlock=16). " +
                    $"These values must remain at their defaults for the current supported formats.");
                return false;
            }

            if (core.paddingPixels % core.blockSize != 0)
            {
                Debug.LogError($"[DynamicAtlasConfig] paddingPixels={core.paddingPixels} must be a multiple of blockSize={core.blockSize}.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// 在运行时不依赖 Resources 时手动注入配置(用于测试或自定义流程)
        /// </summary>
        public static void OverrideDefault(DynamicAtlasConfig config)
        {
            _default = config;
        }
    }

    [Serializable]
    public struct AtlasCoreConfig
    {
        [Tooltip("运行时图集总尺寸(正方形)")]
        public int atlasSize;

        [Tooltip("每个 Sprite 四周的 Padding 像素数(必须为 4 的倍数)")]
        public int paddingPixels;

        [System.Obsolete("未接线：当前 Sprite 创建逻辑硬编码 PPU=100，此配置未生效。", false)]
        [Tooltip("Sprite 默认 Pixels Per Unit")]
        public float defaultPixelsPerUnit;

        [Tooltip("DXT 压缩块尺寸")]
        public int blockSize;

        [Tooltip("每个压缩块字节数")]
        public int bytesPerBlock;

        [Tooltip("最小容器纹理尺寸")]
        public int minimumContainerSize;
    }

    [Serializable]
    public struct AtlasPackingConfig
    {
        [Tooltip("打包器后端选择")]
        public PackerBackend backend;

        [Tooltip("打包器网格尺寸(必须是 64 的倍数)")]
        public int gridSize;

        [Tooltip("分级 Bucket 阈值数组,用于加速分配查找")]
        public int[] bucketThresholds;

        [Tooltip("分配对齐 X")]
        public int allocationAlignmentX;

        [Tooltip("分配对齐 Y")]
        public int allocationAlignmentY;

        [Tooltip("小尺寸阈值")]
        public int smallSizeThreshold;

        [Tooltip("大尺寸阈值")]
        public int largeSizeThreshold;

        [Tooltip("待处理请求队列初始容量")]
        public int initialPendingRequestCapacity;

        [System.Obsolete("未接线：RepackPlan 容量由 elements.Count 动态决定，此配置未生效。", false)]
        [Tooltip("重排元素列表初始容量")]
        public int initialRepackItemCapacity;

        [System.Obsolete("未接线：PrepareRepackPlan 已硬编码按面积降序排序，此配置未生效。", false)]
        [Tooltip("重排时按面积降序排序")]
        public bool sortRepackByAreaDescending;
    }

    public enum PackerBackend
    {
        Guillotiere,
        RectGrid
    }

    [Serializable]
    public struct AtlasLoadQueueConfig
    {
        [Tooltip("最大并发加载任务数")]
        public int maxConcurrentLoadTasks;

        [Tooltip("单批次最大请求数量")]
        public int maxIoBatchCount;

        [Tooltip("单批次最大累计字节数")]
        public long maxIoBatchBytes;

        [Tooltip("待处理 IO 请求初始容量")]
        public int pendingIoInitialCapacity;

        [System.Obsolete("未接线：Co_ProcessLoadQueue 的 batchToProcess 容量由 maxConcurrentLoadTasks 决定，此配置未生效。", false)]
        [Tooltip("加载排序列表初始容量")]
        public int loadSortInitialCapacity;

        [System.Obsolete("未接线：Co_ProcessIoBatch 已硬编码按图集名+精灵名排序，此配置未生效。", false)]
        [Tooltip("IO 请求按图集名和精灵名排序")]
        public bool sortIoByAtlasAndSprite;
    }

    [Serializable]
    public struct AtlasStreamingConfig
    {
        [Tooltip("StreamingAssets 下图集资源的相对基路径")]
        public string atlasBaseDirectory;

        [Tooltip("是否启用 LZ4 压缩")]
        public bool useLZ4Compression;

        [Tooltip("初始读缓冲区字节数")]
        public int initialReadBufferBytes;

        [Tooltip("最大读缓冲区字节数")]
        public int maxReadBufferBytes;

        [Tooltip("每帧最大结果处理数(int.MaxValue = 无限制)")]
        public int asyncResultDrainLimitPerFrame;

        [Tooltip("启用驻留内存流")]
        public bool enableResidentStreamer;

        [Tooltip("驻留阈值字节数(小于此值的图集整体驻留)")]
        public long residentThresholdBytes;

        [Tooltip("驻留缓存自动释放秒数")]
        public float residentAutoReleaseSeconds;

        [Tooltip("驻留缓存最大总字节数")]
        public long residentMaxTotalBytes;

        [Tooltip("驻留缓存最大文件数")]
        public int residentMaxFileCount;
    }

    [Serializable]
    public struct AtlasMemoryConfig
    {
        [Tooltip("纹理池尺寸数组(必须是 2 的幂次方)")]
        public int[] texturePoolSizes;

        [Tooltip("纹理池预热数量")]
        public int[] texturePoolPrewarmCounts;

        [Tooltip("纹理池最大数量")]
        public int[] texturePoolMaxCounts;

        [Tooltip("纹理池最大总字节数")]
        public long maxTexturePoolBytes;

        [Tooltip("启动时预热纹理池")]
        public bool prewarmTexturePools;

        [Tooltip("运行时图集标记为不可读(节省内存)")]
        public bool makeRuntimeAtlasNoLongerReadable;

        [Tooltip("容器纹理标记为不可读")]
        public bool makeContainerNoLongerReadable;

        [Tooltip("分配 NativeArray 时清零内存")]
        public bool clearNativeMemoryOnAllocate;
    }

    [Serializable]
    public struct AtlasRepackConfig
    {
        [Range(0f, 1f)]
        [Tooltip("高水位线:超过此比例后标记已触顶")]
        public float highWatermark;

        [Range(0f, 1f)]
        [Tooltip("低水位线:低于此比例后触发异步重排")]
        public float lowWatermark;

        [Tooltip("异步重排时每帧处理的图片数量")]
        public int asyncProcessPerFrame;

        [Tooltip("水位线检测间隔(秒)")]
        public float watermarkCheckIntervalSeconds;

        [System.Obsolete("未接线：Co_WatermarkMonitor 已硬编码触发异步重排，此配置未生效。", false)]
        [Tooltip("启用异步重排")]
        public bool enableAsyncRepack;

        [System.Obsolete("未接线：CheckAssemblyPoint 已硬编码触发救援重排，此配置未生效。", false)]
        [Tooltip("启用救援重排")]
        public bool enableRescueRepack;

        [System.Obsolete("未接线：_deferredAssembliesDuringRepack 使用默认 Queue 容量，此配置未生效。", false)]
        [Tooltip("延迟装配队列初始容量")]
        public int deferredAssemblyInitialCapacity;

        [System.Obsolete("未接线：_rescueQueue 使用默认 Queue 容量，此配置未生效。", false)]
        [Tooltip("救援队列初始容量")]
        public int rescueQueueInitialCapacity;
    }

    [Serializable]
    public struct AtlasPlatformConfig
    {
        [Tooltip("PC 平台默认纹理格式")]
        public TextureFormat standaloneTextureFormat;

        [Tooltip("移动平台默认纹理格式")]
        public TextureFormat mobileTextureFormat;
    }

    [Serializable]
    public struct AtlasDebugConfig
    {
        [Tooltip("是否在 Editor 中创建调试用 Canvas 可视化 Runtime Atlas")]
        public bool enableDebugCanvas;

        [Tooltip("启用批处理日志")]
        public bool enableBatchLog;

        [System.Obsolete("未接线：Repack 日志已硬编码输出，此配置未生效。", false)]
        [Tooltip("启用重排日志")]
        public bool enableRepackLog;

        [System.Obsolete("未接线：内存日志未实现，此配置未生效。", false)]
        [Tooltip("启用内存日志")]
        public bool enableMemoryLog;
    }

    [Serializable]
    public struct AtlasEditorCompressionConfig
    {
        [Tooltip("源图片资源根目录(相对于Assets)")]
        public string atlasSourceDirectory;

        [Tooltip("压缩后输出目录(相对于StreamingAssets)")]
        public string compressionOutputDirectory;

        [Tooltip("压缩时单张图片最大允许边长(像素)")]
        public int compressionMaxTextureSize;

        [Tooltip("是否启用 LZ4 压缩")]
        public bool useLZ4Compression;
    }
}
