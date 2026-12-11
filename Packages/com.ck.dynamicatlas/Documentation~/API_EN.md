# CK Dynamic Atlas API

Public interfaces for runtime integration, configuration and Editor automation. Namespaces include `CK.DynamicAtlas.Runtime`, `CK.RuntimePacker`, `CK.Helper`, `CK.SAS` and `CK.DynamicAtlas.Editor`.

## 1. Runtime

### AtlasManager

`AtlasManager : MonoBehaviour` coordinates atlas operations and requires `AtlasPacker` and `AsyncPaddedStreamer`.

| Member | Contract |
| --- | --- |
| `void Init(DynamicAtlasConfig cfg)` | Initialize the texture, packer and streaming paths, then start the IO, watermark and load coroutines. |
| `void EnsureRegionLoaded(string atlasName, string spriteName, Action<bool> onComplete)` | Ensure the region is loaded. A cache hit may call back synchronously with true. The handler supplies the texture and rectangle. |
| `void UnloadRegion(string atlasName, string spriteName)` | Release a region or cancel its outstanding load. For shared regions, the host calls this on the final release. |
| `int MaxUploadsPerFrame { get; set; }` | Initialized from `DynamicAtlasConfig.maxUploadsPerFrame`. Zero is unlimited. Positive values cap uploads per frame across both readers on this manager. Negative values throw `ArgumentOutOfRangeException`. |
| `int PendingUploadCount { get; }` | Number of decoded images waiting for upload. |
| `bool PrioritizeUpload(string atlasName, string spriteName)` | Call after requesting a region. Returns true only while loading. Promotes decoded results without changing packing or IO order. |
| `AtlasLoadProfile LoadProfile { get; set; }` | Defaults to null. Assign a fresh capture before requests. After all callbacks finish, clear the property and read the saved capture. See [metrics](Testing_EN.md#sidebar-a). |
| `IDynamicAtlasHandler Handler { get; set; }` | Receive load, repack and release notifications. |
| `Texture2D runtimeAtlas` | Shared atlas texture. |
| `HasHitHighWatermark`, `HasHitLowWatermark`, `IsRepacking` | Boolean watermark and repack state. |
| `MaxConcurrentLoadTasks`, `HighWatermark`, `LowWatermark`, `AsyncRepackProcessPerFrame` | Concurrency, occupancy thresholds and per-frame repack budget set from the configuration at initialization. |

### IDynamicAtlasHandler

```csharp
void OnDataLoaded(string atlas, string sprite, Texture2D atlasTexture, Rect pixelRect);
void OnDataRepacked(string atlas, string sprite, Texture2D newAtlasTexture, Rect newPixelRect);
void OnDataReleased(string atlas, string sprite);
```

`IPackRequest` exposes `AtlasName`, `SpriteName`, `AllocW`, `AllocH` and `void OnPackCompleted(bool success, int x, int y, uint id)` for allocation callbacks without closure allocations.

`AtlasDataLoader` parses manifests and pools upload textures. Datasets at or below `ResidentThresholdBytes` use the resident path. The manager initializes `AsyncPaddedStreamer` and `ResidentBytesStreamer` through `Init(DynamicAtlasConfig cfg)`.

## 2. Rectangle packing

| Type in CK.RuntimePacker | Interface |
| --- | --- |
| `IBinPacker : IDisposable` | `AllocateBatch`, `Free`, `FreeAll`, `GetActualUsagePercentage`, `GetEstimatedUsage`, `IsCreated`. |
| `GuillotierePacker` | Default allocator. The defaults for `alignment`, `small_size_threshold` and `large_size_threshold` are (1, 1), 32 and 256. |
| `RectPacker` | Alternative allocator. Constructor arguments are `(int gridSize, Allocator, int[] customBuckets = null)`. Default `FragmentationThreshold` is 32. |

## 3. File access and logging

| Type | Interface |
| --- | --- |
| `CK.Helper.Logger : MonoBehaviour` | Device logging. Fields include `logOutputDirectory`, `logFileNamePrefix`, `logFileExtension`, `writeThreadSleepMs` and `shutdownTimeoutMs`. |
| `CK.Helper.StreamingAssetFile` | `Exists`, `ReadAllText` and `ReadAllLines` are synchronous across platforms. `ReadAllBytes` returns a byte array on Editor and Standalone. Android throws `NotSupportedException` for this call. Use `CK.SAS.StreamingAssetStream` for asynchronous reads on Android. |
| `CK.SAS.StreamingAssetStream : Stream` | Cross-platform read-only stream. `Extension=".sasdata"`, `ManagedDirectoryName="SASManaged"`. Call `InitializeOnMainThread()` once at startup. |

## 4. Configuration assets

| Asset and Create menu | Settings |
| --- | --- |
| `DynamicAtlasConfig` • `CK/DynamicAtlas/Config` | Defaults include `atlasSize=4096`, `padding=4`, `maxConcurrentLoadTasks=50`, `highWatermark=.75`, `lowWatermark=.25`, `asyncRepackPerFrame=20`, `residentThresholdBytes` (5 MB), `residentAutoReleaseSeconds=30`, `minContainerSize=64`, `defaultPixelsPerUnit=100` and `atlasBaseDirectory="Atlas"`. Also exposes `ioReadBufferSize`, `enableDebugCanvas`, `debugCanvasPosition`, `GetPlatformTextureFormat()` and `OverrideDefault(cfg)`. |
| `DynamicAtlasEditorConfig` • `CK/DynamicAtlas/Editor Config` | Defaults include `enableBuildPreprocess=false`, `atlasSourceDirectoryOverride=""`, `compressionPadding=4` and `manifestFileName="AtlasManifest.txt"`. Includes demo import/build options, static `Default` and `Reload()`. |
| `DynamicAtlasDemoConfig` • `CK/DynamicAtlas/Demo Config` | Scene workload configuration including `imagePoolSize=220`, `randomSeed=19921001`, request counts, intervals, watermarks and grid settings. |

## 5. Editor

- `CK.DynamicAtlas.Editor.AtlasDataCompression.Execute()` runs **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)** and resolves the source directory with `ResolveSourceDir()`.
- `CK.SAS.Editor.SASDataBuilder` exposes `CreateSASData`, `CopyToSASData` and `CleanAllManagedData`.
- `CK.DynamicAtlas.Editor.AtlasBuildPreprocess` belongs to the core Editor assembly. Enable `enableBuildPreprocess` to run it during a build. Its default is off.

## 6. REST automation

The optional UnitySkills bridge exposes eight operations: `dynamicatlas_verify_install`, `dynamicatlas_sample_import`, `dynamicatlas_generate_atlas_data`, `dynamicatlas_open_sample_scene`, `dynamicatlas_demo_run_test`, `dynamicatlas_demo_run_all`, `dynamicatlas_demo_get_status` and `dynamicatlas_benchmark_run`. REST is the implemented transport. [Harness guide and request bodies](LLMEntrance_EN.md)

## 7. Demo entry points

| Class | Static members |
| --- | --- |
| `CK.DynamicAtlas.Demo.AtlasManagerTest` | `Instance`, `AvailableTests`, `RunTest(string)`, `StartSuite(mode)`, `GetSuiteStatus(runId)` |
| `CK.RuntimePacker.Benchmark.PackerBenchmark` | `Instance`, `StartAllBenchmarks()` |
