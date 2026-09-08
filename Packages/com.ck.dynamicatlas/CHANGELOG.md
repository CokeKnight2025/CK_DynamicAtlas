# Changelog

All notable changes to this package are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased] — P1-A

### Fixed
- **R-03** 销毁/异常路径完整回收：`AtlasManager.OnDestroy` 此前只调 `FreeAll()`，未 Init 时
  访问空 `_atlasPacker` 直接 NRE，且后台 IO、结果队列未派发 `NativeArray`、纹理池与运行时
  图集无人收尾。现在 `OnDestroy` 置 `_isDestroyed` 停止新请求、`StopAllCoroutines`、
  `FreeAll`（空安全）、`_dataLoader.DisposeContainers()`（新增，销毁纹理池全部容器）并销毁
  `runtimeAtlas`；`FreeAll` 同步释放纹理池。`AsyncPaddedStreamer.OnDestroy` 丢弃并 Dispose
  结果队列、放行批次回调；`ResidentBytesStreamer.OnDestroy` 清缓存并 drain 结果队列。
  两 Streamer 销毁后 `Update` 兜底回收迟到 `NativeArray`，防 ThreadPool/IO 线程泄漏。
- **R-05** 取消后装箱结果泄漏：`IPackRequest` 新增 `HasAcceptedPackResult(allocId)`；
  `AtlasPacker` 在 `OnPackCompleted` 之后回查——取消/失败任务未接管该分配时当场
  `Free(allocId)`，修复「排队后、装箱前取消 → 装箱仍发生 → allocId 无人释放」的泄漏。
- **R-07** `GuillotierePacker.Free` 边界校验：`Deallocate` 入口补「index 范围 + 世代
  （`GetGeneration`）+ `Kind==Alloc`」三重校验（对照 `RectPacker.Free`），无效/过期句柄
  安全拒绝而非越界解引用或错误释放节点复用后的新分配。
- **R-08** 配置校验：`DynamicAtlasConfig.Validate(cfg, context)` 新增——`atlasSize` 正且
  2 的幂、`padding` 为 4 的倍数、低水位 ≤ 高水位、`maxBatchCount/maxBatchSize/minContainerSize/
  ioReadBufferSize` 为正、`TextureFormat` 受支持（4×4 block / 16 bytes-per-block 契约的
  DXT5/ETC2_RGBA8/BC7/ASTC_4x4）。`AtlasManager.Init` 入口校验，非法配置在进入
  IO/装箱/GPU 拷贝之前抛 `ArgumentException`；`AtlasDataCompression.Execute` 构建前校验
  运行时配置合法且 Editor `compressionPadding` 与运行时 `padding` 一致。`enableDebugCanvas`
  此前声明未判断，现已接通开关。
- **R-04 收尾** 清单元数据与读取校验：压缩写入的每个图集 `.txt` 增加清单头
  `#v2,schemaVersion,textureFormat,padding,useLZ4`；`AtlasDataLoader` 解析头并校验
  纹理格式/padding 与当前配置一致（不一致即 `LogError` 明确失败而非静默错图），
  LZ4 条目缺长度字段按损坏跳过。旧清单无头时按字段数自适应，保持向后兼容。

### Changed（文档/宿主收尾，D1/D2）
- `ProjectSettings/EditorBuildSettings.asset` 清除失效的旧场景引用
  （`Assets/Scenes/SampleScene.unity`、`Assets/RuntimePacker/Test/Benchmark.unity`）。
- `Documentation~/API.md` 更正：Android `StreamingAssetFile.ReadAllBytes` 实为
  `NotSupportedException`（非全平台同步）；构建钩子改为核心 `AtlasBuildPreprocess`；
  REST skill 数与名称更正为实际 7 个；MCP 薄封装标注未实现。
- 根/包 `README.md` 最小示例补全必要 `using`、源图分组子目录/格式约定、名称获取方式，
  并给出 `IDynamicAtlasHandler` 的完整闭环实现（加载 → 可显示 Sprite → 重排响应 →
  释放销毁）。示例代码经编译验证零错。

### 测试
- 摘 T3 的 R-04/R-05/R-07 `[Ignore]` 转正式用例并全部转绿；新增
  `R03_DestroyCleanupTests`（3 用例）与 `R08_ConfigValidationTests`（9 用例）。
  R-05 用例改写为走真实装箱队列路径（RequestPack → 取消 → 协程回查释放）。
  **EditMode 全套 261/261 通过、0 失败、0 跳过。**

## [0.1.0] — P0（详见 tag v0.2.0-p0）

### Added
- Third-party & path audit (E1): `Documentation~/ThirdParty.md` records every shipped binary
  (K4os LZ4 DLL, Android `.so` for armeabi-v7a/arm64-v8a, embedded UnitySkills, Kenney CC0 demo
  assets, guillotiere algorithm) with version/source/SHA-256; root and package `THIRD-PARTY-NOTICES.md`
  now include the UnitySkills entry (MIT, embedded revision `8e367c5ff4`). Missing native `.so` source
  provenance is documented as a known limitation.
- Clean-host Build Player acceptance (C2): a minimal clean project (no Sample imported, with
  code-generated BC7 source textures and an empty scene) builds successfully with
  `enableBuildPreprocess=true` for both Windows and Android via batch mode. The Windows player
  contains `StreamingAssets/Atlas/<name>.sasdata` + `AtlasManifest.txt` whose entry offsets sum
  exactly to the `.sasdata` length; the Android APK contains
  `assets/SASManaged/Atlas/<name>.sasdata.mp4` byte-identical to the `.sasdata` (C4 incremental
  conversion). A missing atlas source aborts the build with `BuildFailedException` and produces
  no fake-success package.
- Formal NUnit test baseline (T1, W-01): `CK.DynamicAtlas.Tests.Editor` (EditMode) and
  `CK.DynamicAtlas.Tests.Runtime` (EditMode+PlayMode) assemblies under `Tests/`, with
  deterministic code-generated fixtures (`AtlasTestFixtures`, fixed seed, no external/Sample assets).
  Includes packer contract cases for `RectPacker` and `GuillotierePacker` (allocations do not
  overlap, stay in bounds, used area matches sum, free restores usage, oversized rejected), plus
  EditMode smoke tests. All baseline cases green.
- Test-double seams (T2): new `Runtime/DynamicAtlas/Scripts/Testing/` interfaces
  `IAtlasClock` (+ `SystemAtlasClock`) and `IStreamingSource` (+ `DefaultStreamingSource`).
  `ResidentBytesStreamer` gains optional `Clock`/`Source` injection properties and
  `AsyncPaddedStreamer` gains an optional `Source` property. All defaults delegate to the
  previous implementations (`Stopwatch` / `StreamingAssetStream`), so default-path runtime
  behavior is unchanged. Enables deterministic reproduction of R-01 (cache timeout via fake
  clock) and R-04 (truncated/corrupt/out-of-range streams via fake source). Adds
  `Tests/Editor/InjectionSmokeTests.cs` proving default wiring equals system defaults.
- Defect reproduction test doubles (T3): `FakeAtlasClock` (controllable monotonic clock)
  and `FakeStreamingSource` (controllable byte-stream source with ShortRead / OutOfRange /
  Corrupt modes) under `Tests/Runtime/`.
- Defect reproduction cases (T3, all `[Ignore("known-issue R-0x")]`, must-fail before fix):
  - **R-01**: `R01_CacheTimeoutReproTests` — fake clock + reflection-driven cache eviction
    proves `_releaseTicks` is never assigned (stays 0) so `autoReleaseSeconds=30` is ignored
    and the cache is evicted on the very first Update tick.
  - **R-02**: `R02_NonDefaultConfigReproTests` — injecting a non-default `DynamicAtlasConfig`
    into `AtlasManager.Init` still leaves `AtlasDataLoader` reading `DynamicAtlasConfig.Default`
    (resident threshold / base path / padding / LZ4 mismatch).
  - **R-04**: `R04_CorruptedStreamReproTests` — `FakeStreamingSource` in OutOfRange and
    ShortRead modes proves `AsyncPaddedStreamer` accepts out-of-range and short reads as valid
    pixel data instead of rejecting them.
  - **R-05**: `R05_CancelBeforePackReproTests` — cancelling an `AssemblyTask` after it is
    queued but before pack completion leaks the allocated atlas region (no `Free` on the
    cancelled pack result).
  - **R-07**: `R07_InvalidHandleFreeReproTests` — `GuillotierePacker.Free` accepts stale-generation
    and out-of-range handle indices without rejection (contrast: `RectPacker.Free` validates both).

### Changed
- Moved the production build preprocessor and Android SAS data conversion into the
  core Editor assembly, so atlas data can be generated without importing a Demo sample.
- Decoupled the core Editor assembly from UnitySkills (W-02). The core `CK.DynamicAtlas.Editor`
  no longer references `UnitySkills.Editor`, so the package now compiles standalone when installed
  via Git/local UPM without the UnitySkills host.
- The 7 `dynamicatlas_*` REST skills moved to a new optional assembly
  `CK.DynamicAtlas.Editor.UnitySkillsBridge` (`Editor/UnitySkillsBridge/`), gated by a
  `versionDefines` on package `com.besty.unity-skills` (define `CK_DYNAMICATLAS_UNITYSKILLS`).
  They are thin transport wrappers that only map parameters/results.
- Added host-independent editor service `DynamicAtlasEditorService` (core Editor) holding all
  setup business logic: package/sample discovery via `PackageInfo` (works for embedded, local-disk
  and Git-cache installs), sample import, atlas data generation, scene opening and install verification.

### Fixed
- **R-01**: `ResidentBytesStreamer.Init` now converts `residentAutoReleaseSeconds` into
  `_releaseTicks` via the injected `Clock`; previously `_releaseTicks` was never assigned
  (stayed 0), so the resident cache was evicted on the very first `Update` regardless of the
  configured auto-release seconds. Also removed the internal `DynamicAtlasConfig.Default`
  reads in `ProcessBatch` / `ProcessSingleRequestAsync` — `useLZ4Compression` and
  `minContainerSize` are now snapshotted at `Init` (main thread) and only read by background
  threads, fixing a config-consistency race.
- **C3 构建原子性**: `AtlasDataCompression.Execute` now writes all output into a
  `Temp/DynamicAtlasBuild_<guid>` staging directory first, validates every staged atlas
  (manifest entries have legal offset/length within the `.sasdata`, lengths sum to the file
  size, files are non-empty), and only then commits to `StreamingAssets` — per-file atomic
  replace (`.tmp` + `File.Replace`) with content-identical files skipped to preserve
  timestamps for incremental tooling. Any failure (missing source, empty output, invalid
  entry, exception) aborts without touching previous outputs and reports a structured
  failure via the new `AtlasDataCompression.LastError`; the staging directory is always
  cleaned up.
- **C4 Android 增量转换**: `AtlasBuildPreprocess.ConvertToAndroidManagedData` no longer
  wipes and recreates `SASManaged`. It now converts only the atlases listed in the manifest
  generated by THIS run (missing/empty manifest or missing `.sasdata` aborts the build),
  skips copies when destination is already up-to-date, and deletes only stale entries inside
  this manifest's scope (`SASManaged/<compressionOutputDirectory>/**`) — files produced by
  other toolchains under `SASManaged` are left untouched.
- **R-02**: `AtlasManager.Init` now clones the injected config into an independent runtime
  snapshot (`Object.Instantiate`) and passes it into `AtlasDataLoader`, `AsyncPaddedStreamer`
  and `ResidentBytesStreamer`. Those classes no longer read `DynamicAtlasConfig.Default` for
  base directory / padding / LZ4 / resident threshold, so injecting a non-default config no
  longer causes path/threshold mismatches, and replacing `Default` after `Init` no longer
  pollutes a running manager. `AtlasDataLoader` keeps a legacy 2-arg constructor that falls
  back to `Default` only when no snapshot is supplied.
- Compression failure is now surfaced to the build and setup services instead of
  being inferred from potentially stale output files.
- Sample import no longer recursively deletes a pre-existing conflicting target directory; it reports
  the conflict instead (was a data-loss risk).
- Atlas data generation now verifies that every entry in the manifest produced by THIS run has a
  readable, non-empty `.sasdata`; stale leftover files alone no longer count as success.
- Imported sample scene lookup now matches the sample directory segment and exact scene file name,
  avoiding misidentification of same-named scenes elsewhere in the project.
- Package path and version are resolved from `PackageInfo` at runtime instead of the hard-coded
  `Packages/com.ck.dynamicatlas` path and a literal `0.1.0` string.

## [0.1.0] - 2026-08-08

Initial open-source UPM release.

### Changed
- Migrated all runtime/editor code from `Assets/` into the `com.ck.dynamicatlas` UPM package (`Runtime/`, `Editor/`, `Samples~/`).
- Renamed assembly definitions to the `CK.*` prefix and added `rootNamespace` for all assemblies.
- Added `CK.*` namespaces to previously global classes (`CK.Helper`, `CK.SAS`, `CK.RuntimePacker`, demo scripts).
- Consolidated hard-coded values into configuration ScriptableObjects; all defaults equal the original constants:
  - `DynamicAtlasConfig` (runtime): load-queue, watermark, resident threshold, IO buffer, min container size, debug canvas position, etc.
  - `DynamicAtlasEditorConfig` (editor): compression padding, manifest file name, demo importer/packing settings.
  - `DynamicAtlasDemoConfig` (sample): SampleScene test parameters.
- Demo/test code moved to `Samples~` and excluded from player builds.

### Fixed
- Removed an unconditional `using UnityEditor;` from the runtime `StreamingAssetStream` assembly that could break player builds.
- Renamed `TriditionalAtlasManager.cs` to `TraditionalAtlasManager.cs` (typo).

### Removed
- Removed the unused `FixedTexturePool` class and its dead config fields `poolSizes` / `poolCounts`
  (and the related `PoolExhausted` / `PoolSizeTooLarge` log keys). The runtime uses the internal
  per-size container pools in `AtlasDataLoader`, so these were never referenced.

### Notes
- Core packing / streaming / repacking algorithms are unchanged.
- The `packerGridSize` / `packerBuckets` config fields are reserved for a future `RectPacker`-based path
  (the runtime currently uses `GuillotierePacker`).
