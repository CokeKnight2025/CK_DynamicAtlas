<div align="center">

# CK Dynamic Atlas

**让背包、商店和图鉴按需加载图标。** 游戏把当前要显示的图片放进一张共享纹理，界面关闭后可以把空间还回去。

[![Unity](https://img.shields.io/badge/Unity-2022.3%2B-black?logo=unity)](Packages/com.ck.dynamicatlas/package.json)
[![License](https://img.shields.io/badge/License-MulanPSL--2.0-blue)](LICENSE)
[![UPM](https://img.shields.io/badge/UPM-ready-green)](Packages/com.ck.dynamicatlas)
[![UnitySkills](https://img.shields.io/badge/UnitySkills-REST-orange)](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)

[包文档](Packages/com.ck.dynamicatlas/README.md) · [架构](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md) · [API](Packages/com.ck.dynamicatlas/Documentation~/API.md) · [项目文档](#项目文档)

</div>

---

## 让 AI 帮你安装

打开要使用图集的 Unity 工程，把下面这段话发给能操作该工程的 AI 助手。安装需要 Unity 2022.3 或更高版本，以及 Unity 能调用的 Git。

> 请在当前 Unity 工程安装 CK Dynamic Atlas。包名是 `com.ck.dynamicatlas`，Git 地址是 `https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#UPM_Test`。如果当前账号用 SSH 访问这个仓库，请改用 `ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#UPM_Test`。先检查是否已安装，保留现有依赖和本地包。用 Unity 包管理器添加；如果只能编辑文件，就把包名和地址加到 `Packages/manifest.json` 的 `dependencies` 里。等 Unity 下载、编译完成后，告诉我实际安装的版本。有报错就给我原文。

仓库设为私有时，运行 Unity 的账号需要有读取权限。能在 Unity 编辑器里执行 C# 的助手也可以直接调用下面这一行。调用返回后，等 Package Manager 的 **In Project** 列表出现 **CK Dynamic Atlas**，再确认 Console 没有编译错误。

```csharp
UnityEditor.PackageManager.Client.Add("ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#UPM_Test");
```

手动安装时，打开 **Window → Package Manager → + → Add package from git URL…**，粘贴上面的 Git 地址即可。安装核心包无需先装 UnitySkills 或 MCP。

## 适用场景与设计取舍

背包、商店、图鉴各有数千张图标，而一个界面只显示几十张。资源可以预先生成，显示组合则由运行时决定。业务用图集名和图片名请求区域，释放后留下的碎片由水位机制触发重排。重排短时需要第二张图集纹理，显示层也要把仍在使用的 Sprite 切换到新位置。源图固定成组、整组常驻的界面，可直接用 Full Demo 的传统 SpriteAtlas 路径作对照。

```mermaid
flowchart LR
    A[业务请求图片] --> B[读取压缩数据与分配区域]
    B --> C[写入共享纹理]
    C --> D[视图显示 Sprite]
    D --> E[释放区域]
    E -->|水位触发重排| F[复制到新图集]
    F -->|通知活跃视图更新| D
```

## 装好后试一试

1. 在包的 **Samples** 页导入 **Quick Start**，执行 **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**，打开 `QuickStart.unity` 并 Play。Console 应有加载、显示、释放三项通过。
2. [换成自己的金币图标](Packages/com.ck.dynamicatlas/Documentation~/FirstIntegration.md)，让两个视图共享它，关闭一个后触发重排，再关闭最后一个。
3. 要比较两种图集的加载表现，再按[包 README](Packages/com.ck.dynamicatlas/README.md)生成 Full Demo 的数据和传统 Bundle。要验证纯装箱算法，打开 Packer Benchmark。

使用 LLM 接入时，从[Harness 操作手册](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)开始。UnitySkills 可启动并查询整套用例；也可以用 Unity 菜单、Play Mode 和日志完成验证。

## 🏗️ 技术栈

> 以下为用到的技术与开源引用。详细架构见 [Architecture.md](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md)。

### 核心技术
- **Unity 2022.3+**（UPM 包，`Runtime`/`Editor`/`Samples~` 标准布局）
- **Unity Burst / Collections / Mathematics** — 装箱算法原生容器与 SIMD 加速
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

> 本 README 是文档总路由起点。开发过程文档统一归档在 [`MD/`](MD/)，按功能分组：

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

### 包内文档

- 包使用文档：[包 README](Packages/com.ck.dynamicatlas/README.md) · [架构](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md) · [API](Packages/com.ck.dynamicatlas/Documentation~/API.md) · [测试](Packages/com.ck.dynamicatlas/Documentation~/Testing.md) · [LLM 接入](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)
- 第三方声明：[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)
- [Android 怎么读取图集文件](Packages/com.ck.dynamicatlas/Documentation~/AndroidAssetStream.md) 说明了两个自研 Android 库的用途，以及以后怎样补写和验证。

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
- [ ] Android 真机验证读取与显示
- [ ] RectPacker 路径启用（`packerGridSize`/`packerBuckets` 预留）

## 🤝 贡献

欢迎 Issue / PR。请遵循"核心算法与结构不变"的约束（见 [Architecture.md §7](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md)）。

## 📄 许可证

[木兰宽松许可证 第2版（MulanPSL-2.0）](LICENSE) © CK。第三方组件见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
