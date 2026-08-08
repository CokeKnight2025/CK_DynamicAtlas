# Changelog

All notable changes to this package are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
