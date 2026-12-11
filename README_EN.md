# CK Dynamic Atlas

[中文](README.md) · English

Load icons on demand into a shared texture in Unity. An inventory might have thousands of icons and show only a few dozen at once. Two views can use the same icon, and once the last view releases it, the next icon can reuse its space.

[Demo](#dynamic-atlas-demo) · [When to use it](#when-to-use-it) · [Android device results](#android-device-results) · [Documentation](#repository-and-documentation)

[Install](#installation) · [Integrate your first icon](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration_EN.md) · [LLM / harness guide](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance_EN.md)

## Dynamic Atlas Demo

### HUD workbench

Each map click launches 64 icons. As bursts overlap, watch the pool count rise in the footer and regions fill and clear in the atlas on the right. The recording also shows reticle selection and all five window themes.

![Icons burst from the map as the live atlas updates on the right. The player browses reticles and changes themes.](Packages/com.ck.dynamicatlas/Documentation~/media/hud-workbench-en.gif)

[Watch the English recording (MP4, 18 seconds)](Packages/com.ck.dynamicatlas/Documentation~/media/hud-workbench-en.mp4)

### Automated test loop

Loaded sprites appear in the center, with the full runtime atlas on the right. The same atlas carries over between tests so you can follow sprites as they are loaded, released, and repacked. The preview plays at 2× speed.

![The Unity Game view runs the dynamic atlas tests and shows how sprites move within the runtime atlas during repacking](.github/assets/dynamic-atlas-demo.webp)

## Installation

Use Unity 2022.3 or later with Git available to the Editor. Open **Window → Package Manager → + → Add package from git URL…** and paste:

```text
https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0
```

For SSH access, use the following Editor call or paste its URL in Package Manager. Private repositories require read access for the account running Unity.

```csharp
UnityEditor.PackageManager.Client.Add("ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0");
```

To delegate installation to a coding assistant, open the target Unity project and give it this prompt together with the URL above:

> Install CK Dynamic Atlas (`com.ck.dynamicatlas`) in this Unity project. Check the existing package first and preserve local packages and dependencies. Use Package Manager and the Git URL above, using SSH if this account already uses SSH for the repository. If you can only edit files, add the dependency to the existing dependencies in Packages/manifest.json. Wait for package resolution and compilation. Report the installed version shown under In Project and quote any errors from the Console.

UnitySkills is optional. The Editor menus and sample scenes work with the core package alone.

## When to use it

| UI workload | What to consider |
| --- | --- |
| Many icons, few visible, frequent changes in the visible set | Prepare the pixel data at build time and pack the visible set at runtime. Icons from different source atlases can share a draw batch when materials and draw order permit. |
| A fixed set of images always appears and stays resident together | A conventional SpriteAtlas packs the set at build time and avoids runtime requests, packing and repacking. |
| Every icon must be visible on the first frame, or GPU memory is tight | Reading and uploading take time. Old and new textures coexist during repacking. Compare first-open latency and peak memory on a target device. |

The atlas owns texture regions. The host UI knows which views still use each region and updates their Sprites when the region moves. This division also works with an existing icon loader. [Two views sharing one icon](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration_EN.md)

```mermaid
flowchart LR
    A[Request an icon] --> B[Read its data and allocate a region]
    B --> C[Upload to the shared texture]
    C --> D[Bind a Sprite to the view]
    D --> E[Release the region]
    E -->|Watermark triggers a repack| F[Copy live regions to a new atlas]
    F -->|Update active views| D
```

## Android device results

The project author has personally tested the package on macOS and iOS. The Android results below cover one device. Compatibility across other devices, OS versions and GPUs cannot be guaranteed. Verify packaging, atlas reads and rendering on your target devices before adopting the package.

We visited 33 screens or tabs in an integrated game on one Android device at high quality with a 30 FPS target. We were pleased with the experience. The tester noticed no obvious stutter. After two independent restarts, icons appeared correctly on both the main screen and the side panel. Across five panel openings, all 550 Sprite requests succeeded. Median panel-ready time was 193.4 ms.

The largest difference in Canvas draw batches was on the side panel. The conventional build recorded **72 batches**, and the dynamic build recorded **55 in each of three captures**. Two other panels differed by one batch and zero batches. The builds and capture conditions differed. Resident dynamic page counts were unavailable, so the actual GPU memory saving remains unmeasured. The integrated game also used its own page management and tied icon references to panel lifetimes. [Measurements, memory assumptions and integration details](Packages/com.ck.dynamicatlas/README_EN.md#android-device-results)

## Try it

The test images bundled with Quick Start and Full Demo come from [Kenney Game Assets](https://kenney.nl/assets) under CC0. Quick Start uses the [Emotes Pack](https://kenney.nl/assets/emotes-pack). [Asset credits](Packages/com.ck.dynamicatlas/THIRD-PARTY-NOTICES_EN.md#3-kenney-game-assets-demo-sample-sprites)

1. In Package Manager, import **Samples → Quick Start**. Select **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**, open `QuickStart.unity` and enter Play mode. Look for the load, display and release checks followed by PASS. [Quick Start guide](Packages/com.ck.dynamicatlas/Samples~/QuickStart/README_EN.md)
2. Bind your own coin icon to two views. Close one, repack while the other is visible, then close the last view. [First integration](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration_EN.md)
3. To run the HUD shown above, use a repository revision containing the scene. Import **Dynamic Atlas Demo**, generate atlas data and open `HudCustomizationDemo.unity`. Switch the interface language in the header. [Run the workbench](Packages/com.ck.dynamicatlas/README_EN.md#full-demo-and-benchmark)
4. Use **Dynamic Atlas Demo** to compare the same workload in Dynamic and Traditional modes. Use **Packer Benchmark** for allocation workloads alone. [Package manual](Packages/com.ck.dynamicatlas/README_EN.md)

An LLM harness can drive the same menus and inspect the Play mode logs. UnitySkills adds a REST interface for starting suites and polling their results. [Harness guide](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance_EN.md)

## Implementation and credits

The UPM package uses Unity Collections and Mathematics for node storage and rectangle calculations. Its C# streaming path uses pinned memory and unsafe operations to avoid managed allocations during reads. LZ4 handles block compression. On Android, ARM64 and ARMv7 native libraries read packaged assets through AssetManager. UnitySkills supplies optional Editor automation over REST. [Architecture](Packages/com.ck.dynamicatlas/Documentation~/Architecture_EN.md) · [Public API](Packages/com.ck.dynamicatlas/Documentation~/API_EN.md)

| Component | License | Role |
| --- | --- | --- |
| guillotiere, by Nicolas Silva | MIT | Rust reference for the guillotine allocator. [Upstream](https://github.com/nical/guillotiere) |
| K4os.Compression.LZ4 | MIT | LZ4 compression. [Upstream](https://github.com/MiloszKrajewski/K4os.Compression.LZ4) |
| Kenney Game Assets | CC0 | Sample sprites. [Asset library](https://kenney.nl/assets) |

## Repository and documentation

**1.1.0 upload budget** · [Compare initial loads, cached reloads and retained regions, and review regression coverage](Packages/com.ck.dynamicatlas/Documentation~/Testing_EN.md#upload-budget-results)

The repository is a Unity development and test host. `Packages/com.ck.dynamicatlas/` contains the distributable Runtime, Editor, Samples and documentation. `Assets/` contains the host project's scenes, render settings and StreamingAssets. The author built the original Unity project by hand through a series of conversations with an AI assistant. You can browse it at the [manual prototype tag](https://github.com/CokeKnight2025/CK_DynamicAtlas/tree/manual-prototype). Later engineering records live in `MD/`. Dates and results in those records refer to the revisions under review at the time.

- **Getting started** · [Package manual](Packages/com.ck.dynamicatlas/README_EN.md) · [Quick Start sample](Packages/com.ck.dynamicatlas/Samples~/QuickStart/README_EN.md) · [Your first icon](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration_EN.md)
- **Integration and testing** · [LLM / harness guide](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance_EN.md) · [Architecture](Packages/com.ck.dynamicatlas/Documentation~/Architecture_EN.md) · [API](Packages/com.ck.dynamicatlas/Documentation~/API_EN.md) · [Tests](Packages/com.ck.dynamicatlas/Documentation~/Testing_EN.md)
- **Platform and releases** · [Android asset reader](Packages/com.ck.dynamicatlas/Documentation~/AndroidAssetStream_EN.md) · [Changelog](Packages/com.ck.dynamicatlas/CHANGELOG_EN.md) · [Third-party notices](THIRD-PARTY-NOTICES_EN.md)

### Project history

<details>
<summary>Browse assessments, development notes and acceptance records</summary>

- **Assessment and planning** · [Engineering assessment](MD/01-评估与规划/2026-09-07-工程评估报告_EN.md) · [Proposed changes and acceptance plan](MD/01-评估与规划/2026-09-07-修改建议与验收计划_EN.md)
- **Coordination** · [Multi-session handbook](MD/02-协同流程/2026-09-07-主控手册-多session协同_EN.md) · [Progress log](MD/02-协同流程/plan_EN.md) · [Test doubles and boundaries](MD/02-协同流程/task-packages/T2-测试替身边界_EN.md)
- **Development host tools** · [Copilot setup and conventions](.github/copilot-instructions_EN.md) · [Assistant resources and templates](.claude/README_EN.md)
- **Acceptance and fixes** · [First review](MD/03-验收与修复/2026-09-09-ContractorOwner验收报告_EN.md) · [Evidence](MD/03-验收与修复/2026-09-09-ContractorOwner验收实测证据_EN.md) · [Fix report](MD/03-验收与修复/2026-09-10-修复完成报告_EN.md)
- **Follow-up review** · [Second review](MD/03-验收与修复/2026-09-17-ContractorOwner二次验收报告_EN.md) · [Evidence](MD/03-验收与修复/2026-09-17-ContractorOwner二次验收实测证据_EN.md) · [Design simplifications](MD/03-验收与修复/2026-09-17-过度设计与过拟合候选清单_EN.md) · [Issue tracker](MD/03-验收与修复/2026-09-17-问题收敛跟踪表_EN.md)

</details>

## Roadmap

- [x] Install the package and run the sample in a clean Unity project.
- [x] Build and run Quick Start in a Windows Player.
- [x] Verify atlas reads and icon display on the main screen and side panel of an integrated Android development build.
- [ ] Expose the existing static entry points through an MCP tool adapter.
- [ ] Enable the alternative RectPacker runtime path.

## Contributing and license

Issues and pull requests are welcome. Contributions should preserve the core packing semantics, assembly boundaries and sample isolation described in the [architecture guide](Packages/com.ck.dynamicatlas/Documentation~/Architecture_EN.md).

Copyright CK. Distributed under Mulan PSL v2. [License](LICENSE_EN) · [Third-party notices](THIRD-PARTY-NOTICES_EN.md)
