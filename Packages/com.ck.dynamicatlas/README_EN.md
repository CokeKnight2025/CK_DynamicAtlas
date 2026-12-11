# CK Dynamic Atlas

[中文](README.md) · English · [First integration](Documentation~/FirstIntegration_EN.md) · [Harness guide](Documentation~/LLMEntrance_EN.md)

CK Dynamic Atlas loads icons into a shared texture as views request them. It suits inventories, shops and catalogs where the visible set changes frequently. When a fixed group of images always appears together, a conventional SpriteAtlas keeps loading simpler.

## Install

Use Unity 2022.3 or later and an installation of Git that Unity can find. In **Window → Package Manager → + → Add package from git URL…**, enter:

```text
https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0
```

An assistant with access to the Editor can use the same URL with `UnityEditor.PackageManager.Client.Add`. For an account using SSH, supply `ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0`. A private repository requires read access. The package is installed when **CK Dynamic Atlas** appears under **In Project** and compilation finishes successfully.

> Install com.ck.dynamicatlas in the current project using the Git URL above. Check for an existing installation and preserve embedded packages and existing dependencies. Use Package Manager if available, or add the entry under dependencies in Packages/manifest.json. Wait for resolution and compilation. Report the installed version or the original error.

For local development, embed the package folder at `Packages/com.ck.dynamicatlas`. A local manifest dependency for that location uses `"com.ck.dynamicatlas": "file:com.ck.dynamicatlas"`.

## Quick Start

The test images bundled with Quick Start and Full Demo come from [Kenney Game Assets](https://kenney.nl/assets) under CC0. Quick Start uses the [Emotes Pack](https://kenney.nl/assets/emotes-pack). [Asset credits](THIRD-PARTY-NOTICES_EN.md#3-kenney-game-assets-demo-sample-sprites)

1. In Package Manager select **CK Dynamic Atlas → Samples → Quick Start → Import**.
2. In Edit mode, run **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**. This prepares three groups from 30 included images under `StreamingAssets/QuickStartAtlas`.
3. Open `QuickStart.unity` and enter Play mode. With defaults, the sample loads 15 icons, creates 15 views and releases five icons. The Console reports three checks followed by PASS.

Next, give two views the same icon from your project and check that repacking keeps the remaining view visible. [First integration](Documentation~/FirstIntegration_EN.md) · [Runtime API](Documentation~/API_EN.md)

## Full Demo and benchmark

**HUD workbench.** Import Dynamic Atlas Demo, run **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**, then open `HudCustomizationDemo.unity` in Play mode. Equip icons from four collections and cycle through five window themes. Each map click launches 64 random icons from the pointer. Bursts overlap and the footer shows pool occupancy. Select `HudCustomizationDemo` to adjust the burst size and pool capacity in the Inspector. The default pool contains 384 slots.

The 16:9 Game view shows the map and icon library on the left and the live atlas on the right. Watch regions appear, disappear, and move as icons load, release, and repack. Use **English / 中文** in the header to switch languages during the demo.

![Icons burst from the map as the live atlas updates on the right. The player browses reticles and changes themes.](Documentation~/media/hud-workbench-en.gif)

[Watch the English recording (MP4, 18 seconds)](Documentation~/media/hud-workbench-en.mp4)

When upgrading, reimport the 1.1.0 samples through Package Manager. Keep one copy of each scene and assembly.

**Sidebar A/B**. Generate the Demo atlas data and open `SampleScene.unity`. Choose **Sidebar A · 110 requests** for unlimited uploads or **Sidebar B · Upload budget** for a default limit of 20 per frame. Adjust **Sidebar Uploads Per Frame** in the Inspector. The default workload simulates 110 requests for 40 distinct sprites. To replay your own order, assign a text file to **AtlasManagerTest → Sidebar Trace** with one `atlas,sprite` pair per line, including duplicates. The test clears the current Demo icons and uses a separate grid. It excludes any app-specific prefab setup.

Each run measures the initial load, a reload after releasing regions and a reopen with regions retained. For a cold run, restart the app and run this first. Look for `[Sidebar A]` or `[Sidebar B]` in the Console and three JSON files in `Application.persistentDataPath`. See [metric definitions](Documentation~/Testing_EN.md#sidebar-a).

For a side-by-side comparison, import **Dynamic Atlas Demo** and run **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**. The compressor checks `Assets/Atlas` first. If your host already uses that directory, point `atlasSourceDirectoryOverride` at the imported demo's Atlas directory. Run **Tools → Test → 2. 打包所有测试 AssetBundle 与内存分析** (build the test AssetBundles and analyze memory). Open `SampleScene.unity` and run the same case in both modes. Traditional bundles go to `Assets/StreamingAssets/AssetBundles/Test`. The generators refresh their outputs, so use a dedicated test project for the comparison.

For the allocator alone, import **Packer Benchmark**, open `Benchmark.unity`, enter Play mode and click **开始全套测试** (run the full suite). It exercises normal and extreme allocation/free patterns and saturation.

## Android device results

The project author has personally tested the package on macOS and iOS. The Android results below cover one device. Compatibility across other devices, OS versions and GPUs cannot be guaranteed. Verify packaging, atlas reads and rendering on your target devices before adopting the package.

In an integrated game, we visited 33 screens or tabs on one Android device with the same account progression, high graphics quality and a 30 FPS target. We were pleased with the experience. Icons on the main screen and side panel displayed correctly after two independent restarts.

**Opening the side panel.** Five samples covered first open, repeat opens and first open after restart. Each requested the same 40 distinct images 110 times in total. All **550 requests succeeded**. Panel-ready time ranged from **161.5 to 278.0 ms**, with a median of **193.4 ms**. This includes prefab loading and UI initialization. Icons are assigned asynchronously, so the time until the last icon appears requires a separate measurement. The tester noticed no obvious stutter. The longest individual frame sampled around an opening was 133.0 ms.

**Canvas draw batches.** We counted `Canvas.RenderSubBatch` events in a remote Frame Debugger capture after each screen settled.

| Screen | Conventional build | Dynamic Atlas build |
| --- | ---: | ---: |
| Main screen | 40 | 35 |
| Side panel | 72 | 55 |
| Panel A | 88 | 89 |
| Panel B | 49 | 49 |
| Return to main screen | 41 | 35 |

The side panel showed the largest difference, 17 fewer batches (23.6%). All three side-panel captures from the dynamic build recorded 55. Panel A differed by one batch and Panel B was unchanged. Differences in the builds, camera, visible content and navigation before capture limit how much of the difference can be attributed to the atlas.

**GPU memory.** Device snapshots of the conventional build showed 15.47 MiB of resident atlas textures on the main screen and 17.91 MiB after opening the side panel, an increase of 2.44 MiB. The integrated project's standard 2048 × 2048 ASTC 4×4 page uses 4.00 MiB without mipmaps. We lack matching resident page counts and dimensions for the dynamic build, so actual savings on these screens remain unmeasured.

The panel's 40 icons came from eight conventional atlas pages totaling 12.79 MiB. Replaying each of the five recorded load orders from an empty dynamic page fit all 40 icons on one page. With native ASTC 4×4 support, exclusive use by the panel and the default upload texture pool, the estimated GPU texture payload is **5.33 MiB**, a difference of **7.46 MiB (58.3%)**. In a live UI, conventional pages may already be resident and dynamic pages may contain free space or fragments. CPU source caches and temporary buffers have separate costs.

### How the integrated project managed references

The project routed icon requests through one UI loader. A panel held references to its bound Sprites while visible or temporarily hidden. Once its closing animation finished, it returned those references. Two panels sharing an icon could close independently. The last release freed the slot, and the project's page manager could reclaim the texture once every slot on that page was free.

The Full Demo illustrates binding, shared reference counts and final release in `SpriteHandler` and `SpriteAssetCache`. The integration applied this policy across the window lifecycle and added on-demand 2048 × 2048 pages. In the open-source package, each `AtlasManager` creates one shared texture at initialization, **4096 × 4096 by default**. Releasing a region makes space available within that texture. Budget for the full configured texture size. [Demo implementation](Samples~/DynamicAtlasDemo/Test/SpriteHandler.cs)

## Player builds

To generate data automatically for a Player, create a `DynamicAtlasEditorConfig` asset at `Assets/Editor/DynamicAtlasEditorConfig.asset` and enable `enableBuildPreprocess`. The core Editor assembly then compresses the source images and places the data in StreamingAssets during the build. The hook is disabled by default and works independently of the demo.

The build checks `DynamicAtlasConfig.atlasSourceDirectory` and can fall back to an imported sample's Atlas directory. Set `atlasSourceDirectoryOverride` to select an explicit source. Missing sources or a compression failure stop the build. On Android the hook writes generated data under `StreamingAssets/SASManaged/` with a `.sasdata.mp4` suffix so APK packaging leaves it uncompressed. A native reader seeks to the requested byte range. [Android reader](Documentation~/AndroidAssetStream_EN.md)

## Configuration

| Asset | Settings | How to supply it |
| --- | --- | --- |
| `DynamicAtlasConfig` | Atlas size, watermarks, batches, resident threshold, IO buffers and platform texture formats | **Create → CK → DynamicAtlas → Config**. Name it `DynamicAtlasConfig.asset` under Resources, or call `DynamicAtlasConfig.OverrideDefault(cfg)`. |
| `DynamicAtlasEditorConfig` | Build hook, source override, compression padding, manifest name and demo build settings | **Create → CK → DynamicAtlas → Editor Config** in `Assets/Editor`. Keep the default filename. |
| `DynamicAtlasDemoConfig` | Pool size, random seed, request counts and intervals | **Create → CK → DynamicAtlas → Demo Config**, then assign it to `AtlasManagerTest.demoConfig`. |

The built-in defaults preserve the original settings when you supply no asset.

## Package layout

| Directory | Contents |
| --- | --- |
| `Runtime/DynamicAtlas`, `Runtime/RuntimePacker` | Atlas coordination, loading, repacking and rectangle allocation |
| `Runtime/Helper`, `Runtime/StreamingAssetStream`, `Runtime/Plugins/LZ4` | Logging, StreamingAssets access, Android native readers and compression |
| `Editor/DynamicAtlas`, `Editor/StreamingAssetStream` | Compression, build integration and SAS data preparation |
| `Samples~/QuickStart`, `Samples~/DynamicAtlasDemo`, `Samples~/PackerBenchmark` | Self-contained sample, comparative demo and allocator benchmark |

## Tests and harness

The NUnit tests use runtime interfaces in `CK.DynamicAtlas.Runtime.Testing` and test doubles in `CK.DynamicAtlas.Tests.Runtime`.

| Interface or test double | Use |
| --- | --- |
| `IStreamingSource`, `DefaultStreamingSource` | Substitute a controlled byte stream for StreamingAssets IO. |
| `IAtlasClock`, `SystemAtlasClock`, `FakeAtlasClock` | Supply monotonic time and advance cache timeouts deterministically. |
| `FakeStreamingSource` | Exercise short reads, invalid ranges and corrupt LZ4 data. |
| `DelayedStreamingSource` | Delay IO to test late completion or destruction during reads. |
| `GatedStreamingSource` | Wait until IO is in flight, destroy the consumer, then release the read. |

For example, in a fixture referencing the test assembly:

```csharp
streamer.Source = new DelayedStreamingSource(data, DelayedStreamingSource.DelayMode.PerByte, msPerByte: 50);
streamer.Init(cfg);
streamer.ProcessBatch(requests, onData, onComplete);
// Destroy the consumer during IO and verify that late results release their buffers.
```

[Running the tests](Documentation~/Testing_EN.md) · [Harness guide](Documentation~/LLMEntrance_EN.md)

## Generated data

Each dataset owns a fixed directory containing `AtlasManifest.txt`, `<atlas>.txt` and `<atlas>.sasdata`. The default dataset uses `StreamingAssets/Atlas/`. Quick Start uses `StreamingAssets/QuickStartAtlas/`.

Generation validates inputs and outputs before replacement. A successful run replaces matching files and removes obsolete files listed in the dataset's previous index. If IO fails during replacement, an `.incomplete` marker blocks loading and building until a full generation succeeds. Generate in Edit mode with loaders stopped. To migrate an older layout, stop loading, identify and remove the tool's old `.versions/`, `.current` and root `StreamingAssets/AtlasManifest.txt`, then regenerate.

## Platforms and license

The package requires Unity 2022.3 or later. Windows Player and one Android integration have been verified. The project author has also tested the package on macOS and iOS. The core is independent of URP. The package manifest includes Android JNI support. Distributed under [Mulan PSL v2](LICENSE_EN.md). See the [third-party notices](THIRD-PARTY-NOTICES_EN.md) and [component inventory](Documentation~/ThirdParty_EN.md).
