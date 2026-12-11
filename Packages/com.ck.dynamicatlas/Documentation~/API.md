# API — CK Dynamic Atlas

> 公开 API 参考。仅列**对外稳定**接口；内部实现（`internal`、装箱算法细节）不在此列。
> 命名空间：`CK.DynamicAtlas.Runtime` / `CK.RuntimePacker` / `CK.Helper` / `CK.SAS` / `CK.DynamicAtlas.Editor`。

## 1. 运行时核心

### `AtlasManager : MonoBehaviour`
动态图集协调器（`RequireComponent: AtlasPacker, AsyncPaddedStreamer`）。

| 成员 | 说明 |
|---|---|
| `void Init(DynamicAtlasConfig cfg)` | 初始化。读配置建图集、装箱器、双流，启动 IO/水位/加载协程 |
| `void EnsureRegionLoaded(string atlasName, string spriteName, Action<bool> onComplete)` | 确保区域已加载；已加载时可同步回调 true，区域纹理与位置由 Handler 提供 |
| `void UnloadRegion(string atlasName, string spriteName)` | 释放指定区域或取消在途加载；多个视图共享时由宿主在最后一次释放时调用 |
| `int MaxUploadsPerFrame { get; set; }` | 初值来自 `DynamicAtlasConfig.maxUploadsPerFrame`。0 不限量，正数限制同一管理器两个读源每帧合计上传的张数，负值抛出 `ArgumentOutOfRangeException` |
| `int PendingUploadCount { get; }` | 已解码、尚未上传的图片数 |
| `bool PrioritizeUpload(string atlasName, string spriteName)` | 请求后调用。仅加载中的区域返回 true，在已解码队列中优先上传。装箱和 IO 顺序不变 |
| `AtlasLoadProfile LoadProfile { get; set; }` | 默认 null。请求前赋予新采样对象，全部回调结束后清空并读取保存的对象。详见[采样指标](Testing.md#侧栏采样-a) |
| `IDynamicAtlasHandler Handler { get; set; }` | 数据/重排/释放回调 |
| `Texture2D runtimeAtlas` | 共享运行时图集纹理 |
| `bool HasHitHighWatermark / HasHitLowWatermark / IsRepacking` | 水位与重排状态 |
| `int MaxConcurrentLoadTasks`、`float HighWatermark / LowWatermark`、`int AsyncRepackProcessPerFrame` | 由 `Init` 从配置写入 |

### `IDynamicAtlasHandler`（接口）
```csharp
void OnDataLoaded(string atlas, string sprite, Texture2D atlasTexture, Rect pixelRect);
void OnDataRepacked(string atlas, string sprite, Texture2D newAtlasTexture, Rect newPixelRect);
void OnDataReleased(string atlas, string sprite);
```

### `IPackRequest`（接口，零 GC）
`AtlasName` / `SpriteName` / `AllocW` / `AllocH` / `void OnPackCompleted(bool success, int x, int y, uint id)`

### `AtlasDataLoader`
清单解析与容器池。关键静态：`ResidentThresholdBytes`（≤ 该值走常驻）。

### 双流（`AsyncPaddedStreamer` / `ResidentBytesStreamer`）
`void Init(DynamicAtlasConfig cfg)`；由 `AtlasManager` 装配，一般不直接调用。

## 2. 装箱（CK.RuntimePacker）

| 类型 | 说明 |
|---|---|
| `IBinPacker : IDisposable` | 装箱接口：`AllocateBatch` / `Free` / `FreeAll` / `GetActualUsagePercentage` / `GetEstimatedUsage` / `IsCreated` |
| `GuillotierePacker` | 主用算法。`AllocatorOptions{ alignment, small_size_threshold, large_size_threshold }`（默认 1,1 / 32 / 256） |
| `RectPacker` | 备选算法。构造 `(int gridSize, Allocator, int[] customBuckets = null)`，`FragmentationThreshold` 默认 32 |

## 3. Helper / SAS

| 类型 | 说明 |
|---|---|
| `CK.Helper.Logger : MonoBehaviour` | 设备日志。公共字段：`logOutputDirectory` / `logFileNamePrefix` / `logFileExtension` / `writeThreadSleepMs` / `shutdownTimeoutMs` |
| `CK.Helper.StreamingAssetFile`（static） | `Exists` / `ReadAllText` / `ReadAllLines`（全平台同步）；`ReadAllBytes` **非全平台**——Editor 与 Standalone 同步返回 `byte[]`，**Android 上抛 `NotSupportedException`**（JNI 同步读字节数组性能原因，须改用 `CK.SAS.StreamingAssetStream` 异步读） |
| `CK.SAS.StreamingAssetStream : Stream` | 跨平台只读流。常量：`Extension=".sasdata"`、`ManagedDirectoryName="SASManaged"`；`InitializeOnMainThread()`（启动时调一次） |

## 4. 配置（ScriptableObject）

| 类 | Create 菜单 | 关键字段（默认） |
|---|---|---|
| `DynamicAtlasConfig` | `CK/DynamicAtlas/Config` | `atlasSize 4096`、`padding 4`、`maxConcurrentLoadTasks 50`、`highWatermark .75` / `lowWatermark .25`、`asyncRepackPerFrame 20`、`residentThresholdBytes 5MB`、`residentAutoReleaseSeconds 30`、`ioReadBufferSize`、`minContainerSize 64`、`defaultPixelsPerUnit 100`、`atlasBaseDirectory "Atlas"`、`enableDebugCanvas`、`debugCanvasPosition`；方法 `GetPlatformTextureFormat()`、`static OverrideDefault(cfg)` |
| `DynamicAtlasEditorConfig` | `CK/DynamicAtlas/Editor Config` | `enableBuildPreprocess false`、`atlasSourceDirectoryOverride ""`、`compressionPadding 4`、`manifestFileName "AtlasManifest.txt"`、Demo 导入/打包参数；`static Default` / `Reload()` |
| `DynamicAtlasDemoConfig` | `CK/DynamicAtlas/Demo Config` | Demo 测试参数（`imagePoolSize 220`、`randomSeed 19921001`、各 `*Count` / `*Interval` / 水位 / 网格） |

## 5. Editor

- `CK.DynamicAtlas.Editor.AtlasDataCompression.Execute()` — 菜单 `Tools/CK/DynamicAtlas/Compress Atlas Data (Fast GPU)`；源目录经 `ResolveSourceDir()` 自动定位。
- `CK.SAS.Editor.SASDataBuilder` — `CreateSASData` / `CopyToSASData` / `CleanAllManagedData`。
- 构建钩子：`CK.DynamicAtlas.Editor.AtlasBuildPreprocess`（核心 Editor 程序集，受 `enableBuildPreprocess` 控制，默认关；Phase C 已从 Demo 迁入核心，不再依赖导入 Sample）。

## 6. REST Skills（自动化）

见 [LLMEntrance.md](LLMEntrance.md)。本包提供 **8 个** REST skill（经 UnitySkills/MCP 宿主暴露，可选集成，核心不依赖 AI 插件）：`dynamicatlas_verify_install` / `dynamicatlas_sample_import` / `dynamicatlas_generate_atlas_data` / `dynamicatlas_open_sample_scene` / `dynamicatlas_demo_run_test` / `dynamicatlas_demo_run_all` / `dynamicatlas_demo_get_status` / `dynamicatlas_benchmark_run`。
> 注：MCP 薄封装尚未实现，当前仅 REST 形式可用。

## 7. Demo 程序化入口

| 类 | 静态成员 |
|---|---|
| `CK.DynamicAtlas.Demo.AtlasManagerTest` | `Instance`、`AvailableTests`、`RunTest(string)`、`StartSuite(mode)`、`GetSuiteStatus(runId)` |
| `CK.RuntimePacker.Benchmark.PackerBenchmark` | `Instance`、`StartAllBenchmarks()` |
