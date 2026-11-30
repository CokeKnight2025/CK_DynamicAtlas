# CK Dynamic Atlas Quick Start

This self-contained sample walks through initialization, loading, display and release. It uses 30 small Kenney CC0 emote PNGs from the included `Emotes/` directory and prints three pass/fail checks in the Console. Use the Full Demo or package tests to exercise repacking.

| Resource | Included |
| --- | --- |
| Images | 30 pixel-art emotes, approximately 5 KB, bundled with the sample |
| Scene | `QuickStart.unity` with preconfigured components, independent of URP or external scene assets |
| Atlas groups | `qs_small`, `qs_medium`, `qs_large` with a 256 × 256 runtime atlas configuration |

## Run the sample

1. In Edit mode choose **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**. The generator groups images using a fixed list, invokes the package compressor, and refreshes `StreamingAssets/QuickStartAtlas/`. Other datasets use separate directories. The generated import settings match the package defaults, DXT5 on Standalone and ASTC 4×4 on Android.
2. Open `QuickStart.unity` and enter Play mode. `QuickStartDemo` has `autoRun` enabled. You can also attach the component in an empty scene and use **Run Demo** from its context menu. A repeat run destroys and rebuilds its dedicated `AtlasRuntime` child, manager and dependent components.
3. Inspect the Console. Check 1 requires every requested image to load and occupancy to exceed zero. Check 2 requires displayable Sprites. Check 3 requires occupancy to fall after releasing the first group.

## Using the checks as a harness

`QuickStartDemo` prints the individual verdicts and the final PASS or FAIL. An automated smoke test can read these results directly. For asynchronous watermark-driven repacking and the rebinding of displayed Sprites on `OnDataRepacked`, use the Dynamic Atlas Demo or package PlayMode tests.

| Sample | Purpose |
| --- | --- |
| Quick Start | Small, deterministic first integration |
| Dynamic Atlas Demo | Multi-atlas workloads, conventional SpriteAtlas comparison and Kenney assets |
| Packer Benchmark | Allocation correctness and performance without external atlas data |

Separate classes, assemblies and data directories let all three samples coexist.
