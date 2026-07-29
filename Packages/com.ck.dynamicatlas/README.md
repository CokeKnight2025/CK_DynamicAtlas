# CK Dynamic Atlas

Runtime dynamic texture atlas for Unity with zero-GC streaming, dual pluggable bin-packer backends, and two-phase repack transactions.

[中文文档](README_CN.md)

## Features

- **Zero-GC Runtime**: Pre-computed hash keys, `IComparable` sorting, closure-free callbacks, no LINQ in hot paths
- **Dual Pluggable Packers**: Guillotiere (cache-line aligned, 24-bit generation check) and RectGrid (bitmap + skip table) — both Burst-compiled with SIMD
- **Two-Phase Repack**: `PrepareRepackPlan → CommitRepack/AbortRepack` with CommandBuffer GPU submission and exception rollback
- **LZ4 Compression**: Block-padded binary format (`.sasdata`) with per-sprite offset manifest
- **Multi-Platform Streaming**: FileStream (Standalone/iOS) and native AAssetManager (Android, `.mp4` anti-compression)
- **Resident Cache**: Small atlases stay in memory with single-flight pattern and LRU eviction
- **Texture Pooling**: Reusable container textures with configurable size buckets
- **Watermark-Driven Repack**: High/low watermark triggers automatic async repack with deferred load queue

## Quick Start

### 1. Install

Via Unity Package Manager → Add package from git URL or local path:

```
https://github.com/your-org/com.ck.dynamicatlas.git
```

### 2. Compress Atlas Data

1. Place source textures (PNG) into `Assets/Atlas/<AtlasName>/`
2. Run **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**
3. This generates `StreamingAssets/Atlas/<AtlasName>.sasdata` + `<AtlasName>.txt`

### 3. Create Config

Run **Tools → CK → DynamicAtlas → Create Default Config** to generate `Assets/Resources/DynamicAtlasConfig.asset`.

### 4. Use in Code

```csharp
using CK.DynamicAtlas.Runtime;

// Option A: Static facade (simplest)
DynamicAtlas.EnsureRegionLoaded("MyAtlas", "icon_sword", success =>
{
    if (success)
    {
        var atlas = DynamicAtlas.GetRuntimeAtlas();
        // Create sprite from atlas + rect (provided via IDynamicAtlasHandler)
    }
});

// Option B: Manual AtlasManager (fine-grained control)
var manager = gameObject.AddComponent<AtlasManager>();
manager.Init(DynamicAtlasConfig.Default);
manager.Handler = new MyHandler(); // implements IDynamicAtlasHandler
manager.EnsureRegionLoaded("MyAtlas", "icon_sword", OnLoaded);
```

### 5. Implement Handler

```csharp
public class MyHandler : IDynamicAtlasHandler
{
    public void OnDataLoaded(string atlasName, string spriteName, Texture2D atlas, Rect pixelRect)
    {
        var sprite = Sprite.Create(atlas, pixelRect, new Vector2(0.5f, 0.5f), 100f);
        // Use sprite...
    }

    public void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlas, Rect newPixelRect)
    {
        // Recreate sprite with new rect after repack
    }

    public void OnDataReleased(string atlasName, string spriteName) { }
}
```

## Configuration

| Section | Key | Default | Description |
|---------|-----|---------|-------------|
| **Core** | `atlasSize` | 4096 | Runtime atlas texture size (square) |
| | `paddingPixels` | 4 | Padding around each sprite (must be multiple of 4) |
| **Packing** | `backend` | Guillotiere | Packer backend (Guillotiere / RectGrid) |
| **Load Queue** | `maxConcurrentLoadTasks` | 50 | Max parallel load tasks |
| **Streaming** | `useLZ4Compression` | true | Enable LZ4 compression |
| | `residentThresholdBytes` | 5MB | Atlases smaller than this stay in memory |
| **Memory** | `texturePoolSizes` | [64,128,256,512] | Container texture pool size buckets |
| **Repack** | `highWatermark` | 0.75 | Trigger repack when usage exceeds this |
| | `lowWatermark` | 0.25 | Trigger async repack when usage drops below this |
| **Platform** | `standaloneTextureFormat` | DXT5 | Texture format for PC |
| | `mobileTextureFormat` | ASTC_4x4 | Texture format for mobile |

## Platform Support

| Platform | Status | Notes |
|----------|--------|-------|
| Windows / macOS / Linux (Standalone) | ✅ Supported | FileStream + DXT5 |
| Android | ✅ Supported | Native AAssetManager + ASTC_4x4, `.mp4` anti-compression |
| iOS | ⚠️ Untested | Should work via FileStream (same as Standalone), but not yet verified on device |
| WebGL | ❌ Not supported | No threading, no native file access |

## Performance

Benchmark results from `Samples~/Benchmark` (4096×4096 atlas, 50000 churn operations):

| Backend | Alloc (μs/op) | Free (μs/op) | Peak Usage |
|---------|---------------|--------------|------------|
| Guillotiere | ~0.8 | ~0.5 | 94.2% |
| RectGrid | ~1.2 | ~0.3 | 91.7% |

*Run `Samples~/Benchmark/Benchmark.unity` in your project to reproduce.*

## Samples

Import via Package Manager → CK Dynamic Atlas → Samples:

- **Benchmark**: Packer backend performance comparison with overlap validation
- **Comparison**: Side-by-side dynamic atlas vs traditional SpriteAtlas
- **TestScenes**: Full test suite (space/time locality, lifecycle, async repack, edge cases)

## License

[Mulan PSL v2](LICENSE) — see [LICENSE](LICENSE) for details.

Third-party assets (Kenney game assets) are CC0 — see [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md).
