# Changelog

All notable changes to this package are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed (Unreleased)
- **Manifest header (`#v2,...`) filtering**: `AtlasManagerTest.LoadAllAtlasData` and the
  editor verification in `DynamicAtlasEditorService.GenerateAtlasData` treated the manifest
  header line `#v2,schemaVersion,format,padding,lz4` as an atlas name, causing a spurious
  `文件不存在: Atlas/#v2,...txt` error and a false "missing .sasdata" verification failure.
  Both now skip `#`-prefixed lines (matching `AtlasBuildPreprocess.ReadCurrentAtlasManifest`).
- **Mojibake (乱码) repair**: `Runtime/Helper/StreamingAssetFile.cs` and
  `Samples~/DynamicAtlasDemo/Test/TraditionalAtlasManager.cs` had UTF-8 Chinese text corrupted
  by a GBK double-decode; both were restored to proper UTF-8 (no BOM).
- **Docs**: clarified that atlas streaming data is platform-specific — after switching the
  active Build Target the compression pipeline must be re-run so data matches the target's
  texture format (Standalone DXT5/BC7 vs mobile ASTC), otherwise `Graphics.CopyTexture` fails
  with an unsupported-format error.

## [0.2.0] - 2026-09-11

Consolidates the P0/P1 fix line (CO-01 ~ CO-10) verified against the 2026-09-09
Contractor Owner acceptance report. Adds a reusable test harness, a formal PlayMode
regression assembly, atomic versioned build output, and strict manifest/format/LZ4
validation. EditMode 41/41 + PlayMode 4/4 green; manual acceptance nodes 4-1~4-5 PASS.

### Added (0.2.0)
- Reusable test harness `DelayedStreamingSource` (`Runtime/DynamicAtlas/Scripts/Testing/`,
  namespace `CK.DynamicAtlas.Runtime.Testing`): injects *timing* faults (blocking /
  per-byte delay / fixed-per-read delay) into the `IStreamingSource` seam to reproduce
  async producer-consumer races such as "destroyed during IO" and "late result arrives
  after destroy" (R-03/R-05). Complements `Tests/Runtime/FakeStreamingSource`, which
  injects *content* faults (short-read / out-of-range / corrupt). Includes convenience
  factories `DelayedStreamingSource.Blocking(...)` / `.Immediate(...)`.
- **Quick Start sample** (`Samples~/QuickStart`, registered in `package.json`): a minimal
  runnable close-loop for first-time integration. Bundles a self-contained Kenney CC0
  emotes subset (`Emotes/`, 30 pixel-art PNGs ≈5 KB — hard edges survive BC7/ASTC block
  compression). Menu `Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data` copies them
  into 3 grouped atlases (`qs_small`/`qs_medium`/`qs_large`, content-hash idempotent) and
  compresses to StreamingAssets; `QuickStartDemo` then runs load → check → release →
  repack → check and prints structured ✔/✘ verdicts in the Console. No URP / no external
  assets, isolated asmdefs (`CK.DynamicAtlas.QuickStart` + `.Editor`), coexists with the
  full Demo and Benchmark.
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
- **CO-02 follow-up (2026-09-11)**: `AtlasDataLoader.Load` built the data-file path from
  the raw `atlasBaseDirectory` while `GetOrLoadManifest` resolved the versioned
  `.versions/<id>/` directory — manifests were found but `.sasdata` lookups hit the stale
  root and threw `FileNotFoundException`. `Load` now routes through the same
  `ResolveVersionedAtlasDirectory` so manifest and data paths stay consistent.
- **CO-01 ~ CO-10 (2026-09-10, P1+P2 acceptance rework)**: closed every blocking defect
  from the 2026-09-09 Contractor Owner report — late-IO NativeArray ownership/disposal on
  destroy (CO-01), atomic versioned build commit with `.versions/`+`.current` pointer
  (CO-02), ownership-driven cleanup that no longer deletes non-pipeline files (CO-03),
  strict manifest header validation rejecting incompatible format/padding without caching
  (CO-04), LZ4 decode-result validation that fails instead of producing garbage textures
  (CO-05), build-time `sourceTex.format == GetPlatformTextureFormat()` consistency check
  (CO-06), a real PlayMode regression assembly replacing EditMode fake-pass cases (CO-07),
  official `Assets/Samples/<DisplayName>/<version>/` import-path recognition (CO-08),
  config `Validate()` boundary/alignment/finite checks (CO-09), and `AtlasManager`-owned
  config-snapshot disposal in `OnDestroy` (CO-10). Manual acceptance nodes 4-1~4-5 PASS.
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
