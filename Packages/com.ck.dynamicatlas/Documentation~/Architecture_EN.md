# CK Dynamic Atlas architecture

This guide covers modules, assembly boundaries and the path from source images to runtime Sprites. It is intended for maintainers and integrators working on the package internals.

## 1. Overview

CK Dynamic Atlas packs requested images into a shared runtime `Texture2D`. Two IO paths handle small and large datasets. Watermark-driven asynchronous repacking reclaims fragmented space. Sharing a texture can reduce texture changes and draw batches. The package targets Unity 2022.3+ and works independently of URP.

```mermaid
graph TD
    UI[Host UI] --> AM[AtlasManager]
    AM --> AP[AtlasPacker]
    AM --> ADL[AtlasDataLoader]
    ADL --> APS[AsyncPaddedStreamer]
    ADL --> RBS[ResidentBytesStreamer]
    AP --> RP[RuntimePacker]
    APS --> SAS[StreamingAssetStream]
    RBS --> SAS
    ADC[AtlasDataCompression] --> SAS
    DDS[Editor REST bridge] -. reflection .-> DEMO[DynamicAtlasDemo]
    DDS -. reflection .-> BENCH[PackerBenchmark]
    QS[Quick Start] --> AM
    DEMO --> AM
    BENCH --> RP
```

## 2. Assembly boundaries

| Assembly | Namespace | Role |
| --- | --- | --- |
| `CK.DynamicAtlas.Runtime` | `CK.DynamicAtlas.Runtime` | Cross-platform coordinator, packing bridge, loaders and streamers |
| `CK.RuntimePacker` | `CK.RuntimePacker` | Cross-platform packing algorithms using Burst, Collections and Mathematics |
| `CK.Helper.Runtime` | `CK.Helper` | Logging and StreamingAssets helpers |
| `CK.SAS.Runtime` | `CK.SAS` | Cross-platform Stream implementation with Android JNI |
| `CK.DynamicAtlas.Editor` | `CK.DynamicAtlas.Editor` | Compression, configuration and data checks in the Editor |
| `CK.SAS.Editor` | `CK.SAS.Editor` | Build .sasdata payloads in the Editor |
| `CK.DynamicAtlas.Demo` and its Editor assembly | `CK.DynamicAtlas.Demo` | Comparative demo and its Editor tools |
| `CK.RuntimePacker.Benchmark` | `CK.RuntimePacker.Benchmark` | Allocator benchmark sample |

Dependencies point from samples to runtime components and from Editor assemblies to their corresponding runtime assemblies. Runtime depends on the packer, SAS and helpers. Sample assemblies have their own platform and build settings.

## 3. Runtime pipeline

**Load and assemble.** The host calls `EnsureRegionLoaded(atlas, sprite, onComplete)`. The manager asks `AtlasDataLoader` to read the offset table. Datasets at or below `residentThresholdBytes` use the resident byte stream with idle release. Larger datasets use asynchronous streaming with LZ4 decoding. `AtlasPacker` allocates the region and reports its coordinates through `IPackRequest.OnPackCompleted`. The data is copied into `runtimeAtlas`. The handler receives `OnDataLoaded` and can create a Sprite.

**Watermarks and repacking.** The manager checks occupancy at `watermarkCheckInterval`. After occupancy has crossed the high watermark and falls below the low watermark, the manager can start double-buffered repacking. It processes up to `asyncRepackPerFrame` items per frame. New requests queue during the move. `OnDataRepacked` supplies updated regions so the host can rebind active views.

**Data structures.** `AtlasKey` caches its hash for allocation-free dictionary lookup. `IPackRequest` avoids allocating lambda closures for packing callbacks. The loader pools upload textures in power-of-two sizes.

## 4. Data flow and file formats

```text
Source images in the Editor
  → AtlasDataCompression (block compression, padding, optional LZ4)
  → StreamingAssets/Atlas/<name>.sasdata, <name>.txt, AtlasManifest.txt
  → StreamingAssetStream (Android JNI or FileStream)
  → AtlasDataLoader parses offsets and selects resident or asynchronous IO
  → Decode blocks and copy them into runtimeAtlas
  → Create a Sprite with centered pivot and defaultPixelsPerUnit
```

The format uses fixed constants `BLOCK_SIZE=4` and `BYTES_PER_BLOCK=16`. The optional core build hook generates .sasdata before packaging. Android converts this build's data to .sasdata.mp4 under SASManaged.

## 5. Configuration

| ScriptableObject | Scope and lookup |
| --- | --- |
| `DynamicAtlasConfig` | Runtime. Load from Resources or call `OverrideDefault`. |
| `DynamicAtlasEditorConfig` | Editor. Use the asset in `Assets/Editor/` or the default instance. |
| `DynamicAtlasDemoConfig` | Demo. Assign to `AtlasManagerTest.demoConfig` in the Inspector. |

Defaults reproduce the original hard-coded configuration.

## 6. Automation

The optional `CK.DynamicAtlas.Editor.UnitySkillsBridge` provides setup operations and uses reflection to start samples or query results. [Harness guide](LLMEntrance_EN.md) · [API reference](API_EN.md)

## 7. Design constraints

Preserve the packing and repacking semantics of `GuillotierePacker`, `RectPacker` and `AtlasPacker` and the behavior of both streaming paths. Keep Runtime and Editor separate, dependencies one-way, and samples isolated. Guard Editor-specific SAS code with compilation directives so Player runtime code remains independent of UnityEditor.
