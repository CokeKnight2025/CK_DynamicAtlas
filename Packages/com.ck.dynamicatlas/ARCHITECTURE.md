# Architecture

[中文文档](ARCHITECTURE_CN.md)

## Overview

CK Dynamic Atlas is a runtime texture atlas system for Unity, designed for zero-GC streaming, pluggable bin-packing, and automatic fragmentation recovery. It consists of an **offline pipeline** (editor-time compression) and a **runtime pipeline** (streaming, packing, repacking).

## Full Pipeline

```mermaid
graph TB
    subgraph Offline["Offline Pipeline (Editor)"]
        A[Source PNGs<br/>Assets/Atlas/] --> B[CustomTextureImporter<br/>Per-platform DXT5/ASTC override]
        B --> C[AtlasDataCompression<br/>Block-pad + LZ4 encode]
        C --> D[.sasdata + .txt manifest<br/>StreamingAssets/Atlas/]
        D --> E{Build Target}
        E -->|Android| F[AtlasBuildPreprocess<br/>Rename to .mp4<br/>Move to SASManaged/]
        E -->|Standalone/iOS| G[Keep .sasdata<br/>in StreamingAssets]
    end

    subgraph Runtime["Runtime Pipeline"]
        H[AtlasManager<br/>Orchestrator] --> I[AtlasDataLoader<br/>Manifest parser + texture pool]
        I --> J{Atlas size < threshold?}
        J -->|Yes| K[ResidentBytesStreamer<br/>Whole-atlas memory cache<br/>Single-flight + LRU]
        J -->|No| L[AsyncPaddedStreamer<br/>IO thread + LZ4 decode<br/>Block padding assembly]
        K --> M[Texture2D container<br/>from pool]
        L --> M
        M --> N[AtlasPacker<br/>IBinPacker backend]
        N --> O[CommandBuffer<br/>Batch GPU copy]
        O --> P[Runtime Atlas<br/>4096×4096 Texture2D]
        P --> Q[IDynamicAtlasHandler<br/>OnDataLoaded rect]
    end

    subgraph Repack["Repack Pipeline (Watermark-driven)"]
        R[High watermark hit] --> S[Low watermark + IO stable]
        S --> T[PrepareRepackPlan<br/>Two-phase commit]
        T --> U[CommandBuffer<br/>Async frame-sliced copy]
        U --> V[CommitRepack<br/>Swap atlas texture]
        V --> W[OnDataRepacked<br/>New rect for all sprites]
    end

    D -.->|Runtime load| I
    P -.->|Usage monitoring| R
```

## Module Responsibilities

### Runtime Assemblies

| Assembly | Namespace | Responsibility |
|----------|-----------|----------------|
| `DynamicAtlas.Runtime` | `CK.DynamicAtlas.Runtime` | Core orchestration (`AtlasManager`), data loading (`AtlasDataLoader`), streaming (`AsyncPaddedStreamer`, `ResidentBytesStreamer`), config (`DynamicAtlasConfig`), public facade (`DynamicAtlas`) |
| `RuntimePacker` | `CK.RuntimePacker` | Bin-packing algorithms (`IBinPacker`, `GuillotierePacker`, `RectPacker`) — Burst-compiled, zero-GC |
| `SAS.Runtime` | `CK.StreamingAssetStream` | Cross-platform StreamingAssets stream abstraction (`StreamingAssetStream`) — FileStream (Standalone/iOS) / native AAssetManager (Android) |
| `Helper.Runtime` | `CK.Helper` | Utility (`StreamingAssetFile` for manifest reading, `Logger` for device logging) |

### Editor Assemblies

| Assembly | Namespace | Responsibility |
|----------|-----------|----------------|
| `DynamicAtlas.Editor` | `CK.DynamicAtlas.Editor` | Offline compression (`AtlasDataCompression`), build preprocessing (`AtlasBuildPreprocess`), config menu (`DynamicAtlasConfigMenu`) |
| `SAS.Editor` | `CK.StreamingAssetStream.Editor` | SAS data builder (`SASDataBuilder`) — Android `.mp4` conversion |

## Pluggable Points

### 1. IBinPacker (Packer Backend)

```csharp
public interface IBinPacker : IDisposable
{
    bool Allocate(int width, int height, out int x, out int y, out uint allocId);
    int AllocateBatch(NativeArray<int2> sizes, NativeArray<int2> outPositions, NativeArray<uint> outAllocIds);
    void Free(uint allocId);
    void FreeAll();
    float GetActualUsagePercentage();
    float GetEstimatedUsage();
}
```

Two built-in backends:

- **GuillotierePacker**: Cache-line aligned (32B nodes), 24-bit generation check (ABA-safe), 3-bucket free-list, branchless SIMD scan, dirty-flag O(1) watermark query. Best for general use.
- **RectPacker**: Bitmap-based (1 bit per 4×4 block), skip table for fast row scan, tiered lowest-Y tracking. Best for small sprites and high churn.

**To add a custom backend**: Implement `IBinPacker`, register in `AtlasPacker.CreateNewPackerInstance()`.

### 2. IDynamicAtlasHandler (Data Callback)

```csharp
public interface IDynamicAtlasHandler
{
    void OnDataLoaded(string atlasName, string spriteName, Texture2D atlas, Rect pixelRect);
    void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlas, Rect newPixelRect);
    void OnDataReleased(string atlasName, string spriteName);
}
```

Receives pixel rect after load/repack. Typically creates `Sprite` instances and manages reference counting (see `Samples~/TestScenes/SpriteAssetCache`).

### 3. DynamicAtlasConfig (Configuration Injection)

All hardcoded parameters are externalized to a ScriptableObject. Inject via `AtlasManager.Init(config)` or `DynamicAtlasConfig.OverrideDefault(config)` for tests.

## Key Design Decisions

### Zero-GC Discipline

- `AtlasKey`: Pre-computed hash code, `IEquatable<AtlasKey>`, no string comparison in hot path
- `LoadSortItem`: `IComparable<LoadSortItem>` for zero-allocation sorting (no delegate closure)
- `AssemblyTask`: Implements `IPackRequest` directly, eliminating lambda closures
- `AtlasStateDatabase.FillRepackElements`: Hand-written loops, no LINQ
- `ResidentBytesStreamer`: `ArrayPool<byte>` for decompression buffers

### 4×4 Block Compression Assumption

All padding/offset math assumes `blockSize=4, bytesPerBlock=16` (DXT5/ASTC_4x4/BC7/ETC2). `DynamicAtlasConfig.ValidateBlockCompressionConfig()` enforces this at `AtlasManager.Init`. ASTC 6×6/8×8 will fail validation with a clear error.

### Two-Phase Repack Transaction

1. **Prepare**: `PrepareRepackPlan(elements)` — Allocate all elements in a *new* packer instance, sort by area descending, return `RepackPlan` with allocations
2. **Commit**: `CommitRepack()` — Dispose old packer, swap in new packer, swap atlas texture
3. **Abort**: `AbortRepack()` — Dispose pending packer, keep old state

**Invariant**: If a record is deleted during repack (e.g., `UnloadRegion` called), `SwapAndNotify` detects missing record and calls `Free(NewAllocId)` to prevent leak. **Do not break this invariant when refactoring.**

### Android `.mp4` Anti-Compression

Unity's APK packer compresses unknown binary files. `.mp4` extension bypasses compression, allowing direct `AAssetManager` access without decompression overhead. `AtlasBuildPreprocess` (Editor) converts `.sasdata` → `.sasdata.mp4` and moves to `SASManaged/` during Android builds.

### Resident Threshold Strategy

Atlases smaller than `residentThresholdBytes` (default 5MB) are loaded entirely into memory (`ResidentBytesStreamer`), eliminating per-sprite IO. Larger atlases use `AsyncPaddedStreamer` with per-sprite offset reads.

**Single-flight pattern**: Concurrent requests for the same atlas share one `Task<byte[]>` via `ConcurrentDictionary<string, Task<byte[]>>`, preventing cache stampede.

### Watermark Semantics (Backend-Dependent)

- **Guillotiere**: `GetEstimatedUsage = 1 - maxFreeBlock / totalArea` (pessimistic, single largest block)
- **RectPacker**: `GetEstimatedUsage = (actualUsed + deadSpace) / totalArea` (dead space = rows with max continuous free < threshold)

**Implication**: Switching backends requires re-tuning `highWatermark`/`lowWatermark`. Documented in README config table.

## Extension Guide

### Custom Packer Backend

1. Implement `IBinPacker` in a struct (for Burst compatibility)
2. Add enum value to `PackerBackend`
3. Register in `AtlasPacker.CreateNewPackerInstance()`
4. Add parameterized tests in `Tests/Editor/PackerTests.cs` (`[TestFixture(YourBackend)]`)

### Custom Handler

Implement `IDynamicAtlasHandler` and assign to `AtlasManager.Handler` (single assignment enforced). See `Samples~/TestScenes/SpriteAssetCache` for a reference-counted cache implementation.

### Custom Streamer

`AsyncPaddedStreamer` and `ResidentBytesStreamer` are not currently interface-based. To add a custom streamer:

1. Create a new `MonoBehaviour` implementing `ProcessBatch(List<IORequest>, Action<int,int,NativeArray<byte>>, Action)`
2. Inject into `AtlasDataLoader` constructor (requires minor refactoring — open an issue if you need this)

## Roadmap

- [ ] Interface-based streamer injection (`IAtlasStreamer`)
- [ ] iOS device verification
- [ ] Incremental build preprocessing (skip unchanged atlases)
- [ ] PlayMode tests with fixture data (load/unload/repack lifecycle)
- [ ] CI pipeline (Unity Test Framework + GitHub Actions)
- [ ] WebGL support investigation (single-threaded, IndexedDB-backed storage)

## References

- [Guillotiere packing algorithm](https://github.com/TeamHypersomnia/rectpack2D) (inspiration for GuillotierePacker)
- [K4os.Compression.LZ4](https://github.com/MiloszKrajewski/K4os.Compression.LZ4) (LZ4 codec)
- [Unity Burst Compiler](https://docs.unity3d.com/Packages/com.unity.burst@1.8/manual/index.html)
