<div align="center">

# CK Dynamic Atlas

中文 · [English](README_EN.md)

**让背包、商店和图鉴按需加载图标。** 游戏把当前要显示的图片放进一张共享纹理，界面关闭后可以把空间还回去。

[![Unity](https://img.shields.io/badge/Unity-2022.3%2B-black?logo=unity)](Packages/com.ck.dynamicatlas/package.json)
[![License](https://img.shields.io/badge/License-MulanPSL--2.0-blue)](LICENSE)
[![UPM](https://img.shields.io/badge/UPM-ready-green)](Packages/com.ck.dynamicatlas)
[![UnitySkills](https://img.shields.io/badge/UnitySkills-REST-orange)](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)

[演示](#动态图集演示) · [适用场景](#适用场景与设计取舍) · [Android 真机结果](#android-真机实践) · [文档导航](#项目文档)

[安装](#让-ai-帮你安装) · [接入第一张图](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration.md) · [LLM / Harness](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)

</div>

---

## 动态图集演示

### HUD 自定义工作台

点击地图，每次会抛出 64 枚图标。连点时可以同时看到左侧图标叠加、底部对象池占用增加，以及右侧图集中的区域被装入和回收。录屏还演示了滚动选准星和五套窗口主题。

![在地图上释放图标、滚动选择准星和切换皮肤时，右侧图集同步更新](Packages/com.ck.dynamicatlas/Documentation~/media/hud-workbench-zh.gif)

[观看中文录屏（MP4，18 秒）](Packages/com.ck.dynamicatlas/Documentation~/media/hud-workbench-zh.mp4)

### 自动测试循环

中间是测试加载的 Sprite，右侧是整张运行时图集。切换用例时会保留当前图集，可以连续观察图片的装入、释放和重排。动图以 2 倍速播放。

![Unity Game 视图自动运行动态图集测试，右侧展示运行时图集在重排前后的变化](.github/assets/dynamic-atlas-demo.webp)

## 让 AI 帮你安装

打开要使用图集的 Unity 工程，把下面这段话发给能操作该工程的 AI 助手。安装需要 Unity 2022.3 或更高版本，以及 Unity 能调用的 Git。

> 请在当前 Unity 工程安装 CK Dynamic Atlas。包名是 `com.ck.dynamicatlas`，Git 地址是 `https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0`。如果当前账号用 SSH 访问这个仓库，请改用 `ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0`。先检查是否已安装，保留现有依赖和本地包。用 Unity 包管理器添加；如果只能编辑文件，就把包名和地址加到 `Packages/manifest.json` 的 `dependencies` 里。等 Unity 下载、编译完成后，告诉我实际安装的版本。有报错就给我原文。

仓库设为私有时，运行 Unity 的账号需要有读取权限。能在 Unity 编辑器里执行 C# 的助手也可以直接调用下面这一行。调用返回后，等 Package Manager 的 **In Project** 列表出现 **CK Dynamic Atlas**，再确认 Console 没有编译错误。

```csharp
UnityEditor.PackageManager.Client.Add("ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0");
```

手动安装时，打开 **Window → Package Manager → + → Add package from git URL…**，粘贴上面的 Git 地址即可。安装核心包无需先装 UnitySkills 或 MCP。

## 适用场景与设计取舍

比如图鉴有几千张图标，玩家筛选后只看到几十张。可以在构建前准备好每张图的数据，运行时再按当前列表把需要的图放进共享纹理。两个视图用到同一图标时可以共享区域，最后一个视图归还引用后，这块空间就能留给下一张图。

| 你的界面有什么特点 | 选型时看什么 |
| --- | --- |
| 图标多，同时可见的少，组合经常变化 | 按需装入可以复用图集空间。来自不同源图集的图标也有机会合批，实际批次取决于画面的材质和绘制顺序。 |
| 素材总是一起出现、一起驻留 | 传统 SpriteAtlas 可以在构建时排好，运行时省去请求、装箱和重排，更简单。 |
| 首开时必须立即显示全部图标，或显存峰值很紧 | 动态加载要等读取和上传，重排时新旧纹理会短暂共存。选型时优先对照目标机的首开耗时和峰值显存。 |

接到已有项目时，可以沿用原来的 UI 图标入口。图集层负责加载和移动区域，UI 层记录哪些视图仍在用它，并在重排后更新这些视图的 Sprite。[用一张图验证这套分工](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration.md)

```mermaid
flowchart LR
    A[业务请求图片] --> B[读取压缩数据与分配区域]
    B --> C[写入共享纹理]
    C --> D[视图显示 Sprite]
    D --> E[释放区域]
    E -->|水位触发重排| F[复制到新图集]
    F -->|通知活跃视图更新| D
```

## Android 真机实践

项目作者已在 macOS 和 iOS 上亲自测试过本包。下文的 Android 结果来自单台设备，无法保证其他机型、系统版本或 GPU 的兼容性。接入前请在目标设备上验证打包、图集读取和显示。

我们在实际游戏项目中用一台 Android 真机，以高画质、目标 30 FPS 遍历了 33 个 UI 页面或页签。整体体验令人满意，测试者在这台设备上没有感到明显卡顿。两次重启后，主界面和侧栏面板的图标均正常显示。五次打开侧栏共请求 Sprite 550 次，全部成功，整窗就绪时间的中位数为 193.4 ms。

同机抓帧时，侧栏面板的 Canvas 绘制批次差距最大，普通图集包为 **72 批**，DynamicAtlas 包三次抓帧均为 **55 批**。另外两个面板分别相差 1 批和 0 批。本轮没有采到动态图集的实际驻留页数，显存收益仍需在相同画面下验证。接入项目还统一了 UI 图标的加载入口，由界面管理所持引用。[查看接入方式与详细数据](Packages/com.ck.dynamicatlas/README.md#android-真机实践)

## 装好后试一试

Quick Start 和 Full Demo 随包提供的测试图片来自 [Kenney Game Assets](https://kenney.nl/assets)，采用 CC0。Quick Start 使用其中的 [Emotes Pack](https://kenney.nl/assets/emotes-pack)。[素材来源与许可](Packages/com.ck.dynamicatlas/THIRD-PARTY-NOTICES.md#3-kenney-game-assets-demo-sample-sprites)

1. 在包的 **Samples** 页导入 **Quick Start**，执行 **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**，打开 `QuickStart.unity` 并 Play。Console 应有加载、显示、释放三项通过。
2. [换成自己的金币图标](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration.md)，让两个视图共享它，关闭一个后触发重排，再关闭最后一个。
3. 要体验上方工作台，使用包含该场景的仓库版本，导入 **Dynamic Atlas Demo**，生成图集数据，再打开 `HudCustomizationDemo.unity`。顶栏可切换中文和英文。[运行步骤](Packages/com.ck.dynamicatlas/README.md#full-demo-与-benchmark)
4. 要比较两种图集的加载表现，再按[包 README](Packages/com.ck.dynamicatlas/README.md)生成 Full Demo 的数据和传统 Bundle。要验证纯装箱算法，打开 Packer Benchmark。

使用 LLM 接入时，从[Harness 操作手册](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)开始。UnitySkills 可启动并查询整套用例；也可以用 Unity 菜单、Play Mode 和日志完成验证。

## 🏗️ 技术栈

> 以下为用到的技术与开源引用。详细架构见 [Architecture.md](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md)。

### 核心技术

- **Unity 2022.3+**（UPM 包，`Runtime`/`Editor`/`Samples~` 标准布局）
- **Unity Collections / Mathematics** — 装箱器使用原生容器存储节点，并用整数向量计算矩形尺寸与坐标
- **C# `unsafe` / 固定指针** — 零 GC 流式读取
- **LZ4 块压缩** — 图集流式数据压缩
- **Android JNI** — 原生 AssetManager 流式读取（`.so`，ARM64/ARMv7）
- **UnitySkills REST** — AI 编辑器自动化（MCP 薄封装未实现，当前仅 REST）

### 开源引用（见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)）

| 组件 | 许可 | 用途 |
|---|---|---|
| [guillotiere](https://github.com/nical/guillotiere)（Nicolas Silva） | MIT | Guillotine 装箱算法 Rust 原作参考 |
| [K4os.Compression.LZ4](https://github.com/MiloszKrajewski/K4os.Compression.LZ4) | MIT | LZ4 压缩 |
| [Kenney Game Assets](https://kenney.nl/assets) | CC0 | Demo 示例图集素材（仅 Sample） |

## 项目文档

### 包内文档

**1.1.0 分帧上传** · [查看首次加载、缓存重载和驻留重开的耗时对比与回归结果](Packages/com.ck.dynamicatlas/Documentation~/Testing.md#分帧上传实测)

- **上手** · [包使用手册](Packages/com.ck.dynamicatlas/README.md) · [Quick Start 示例](Packages/com.ck.dynamicatlas/Samples~/QuickStart/README.md) · [接入第一张图](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration.md)
- **集成与验证** · [LLM / Harness 指南](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md) · [架构](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md) · [API](Packages/com.ck.dynamicatlas/Documentation~/API.md) · [测试](Packages/com.ck.dynamicatlas/Documentation~/Testing.md)
- **平台与版本** · [Android 图集文件读取](Packages/com.ck.dynamicatlas/Documentation~/AndroidAssetStream.md) · [更新日志](Packages/com.ck.dynamicatlas/CHANGELOG.md) · [第三方声明](THIRD-PARTY-NOTICES.md)

### English documentation

- **Overview** · [English README](README_EN.md) · [Package manual](Packages/com.ck.dynamicatlas/README_EN.md) · [Android device results](Packages/com.ck.dynamicatlas/README_EN.md#android-device-results)
- **Integration** · [Quick Start](Packages/com.ck.dynamicatlas/Samples~/QuickStart/README_EN.md) · [Your first icon](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration_EN.md) · [LLM / harness guide](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance_EN.md)
- **Reference** · [Architecture](Packages/com.ck.dynamicatlas/Documentation~/Architecture_EN.md) · [API](Packages/com.ck.dynamicatlas/Documentation~/API_EN.md) · [Testing](Packages/com.ck.dynamicatlas/Documentation~/Testing_EN.md) · [Android asset reader](Packages/com.ck.dynamicatlas/Documentation~/AndroidAssetStream_EN.md)
- **Project** · [Changelog](Packages/com.ck.dynamicatlas/CHANGELOG_EN.md) · [Project history](README_EN.md#project-history) · [License](LICENSE_EN) · [Third-party notices](THIRD-PARTY-NOTICES_EN.md)

<details>
<summary>开发记录（评估、协同与验收）</summary>

最初的 Unity 工程由作者与 AI 逐步讨论、手工实现，保存在[手工原型标签](https://github.com/CokeKnight2025/CK_DynamicAtlas/tree/manual-prototype)。后续包化与验收记录按主题归档在 [MD/](MD/)。

### 01 · 评估与规划 — [`MD/01-评估与规划/`](MD/01-评估与规划/)

| 文档 | 说明 |
|---|---|
| [2026-09-07 工程评估报告](MD/01-评估与规划/2026-09-07-工程评估报告.md) | 完整工程评估（O/U/R/A 问题编号体系） |
| [2026-09-07 修改建议与验收计划](MD/01-评估与规划/2026-09-07-修改建议与验收计划.md) | 基于评估报告的实施方案与验收定义 |

### 02 · 协同流程 — [`MD/02-协同流程/`](MD/02-协同流程/)

| 文档 | 说明 |
|---|---|
| [2026-09-07 主控手册·多 session 协同](MD/02-协同流程/2026-09-07-主控手册-多session协同.md) | 多 session 协同开发主控手册（角色/梯队/验收协议/状态表） |
| [plan.md 进度记录](MD/02-协同流程/plan.md) | 任务包完工进度追加表 |
| [task-packages/](MD/02-协同流程/task-packages/) | 任务包完整实现规格（如 [T2 测试替身边界](MD/02-协同流程/task-packages/T2-测试替身边界.md)） |

### 03 · 验收与修复 — [`MD/03-验收与修复/`](MD/03-验收与修复/)

| 文档 | 说明 |
|---|---|
| [2026-09-09 Contractor Owner 验收报告](MD/03-验收与修复/2026-09-09-ContractorOwner验收报告.md) | 独立验收报告（退回整改决定与缺陷清单） |
| [2026-09-09 验收实测证据](MD/03-验收与修复/2026-09-09-ContractorOwner验收实测证据.md) | 验收阻断项的可复现实测证据 |
| [2026-09-10 修复完成报告](MD/03-验收与修复/2026-09-10-修复完成报告.md) | CO-01~CO-10 缺陷修复闭环报告 |

</details>

## 📂 仓库结构

```
CK_DynamicAtlas/                      ← 完整 Unity 工程（包的开发/测试宿主）
├── Packages/com.ck.dynamicatlas/     ← ★ UPM 包本体（对外发布）
│   ├── Runtime/  Editor/  Samples~/
│   └── Documentation~/             ← LLMEntrance / Architecture / API
├── MD/                               ← 项目过程文档（评估/协同/验收，见上「项目文档」）
└── Assets/                           ← 工程外围（场景/URP 设置/StreamingAssets）
```

## 🗺️ 路线图

- [ ] MCP tool 薄封装（复用现有 static 入口）
- [x] 在空白 Unity 工程安装并运行示例
- [x] Windows Player 构建并运行 Quick Start
- [x] 在接入项目的 Android 开发包中验证主界面与侧栏面板的图集读取和显示
- [ ] RectPacker 路径启用（`packerGridSize`/`packerBuckets` 预留）

## 🤝 贡献

欢迎 Issue / PR。请遵循"核心算法与结构不变"的约束（见 [Architecture.md §7](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md)）。

## 📄 许可证

[木兰宽松许可证 第2版（MulanPSL-2.0）](LICENSE) © CK。第三方组件见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
