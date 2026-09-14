<div align="center">

# CK Dynamic Atlas

**Unity 运行时动态图集系统** — 加载时把 Sprite 动态打包进共享运行时图集，水位驱动异步重排，双模式流式 IO。

[![Unity](https://img.shields.io/badge/Unity-2022.3%2B-black?logo=unity)](Packages/com.ck.dynamicatlas/package.json)
[![License](https://img.shields.io/badge/License-MulanPSL--2.0-blue)](LICENSE)
[![UPM](https://img.shields.io/badge/UPM-ready-green)](Packages/com.ck.dynamicatlas)
[![UnitySkills](https://img.shields.io/badge/UnitySkills-REST-orange)](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)

[English](README.md) · 中文 · [包文档](Packages/com.ck.dynamicatlas/README.md) · [架构](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md) · [API](Packages/com.ck.dynamicatlas/Documentation~/API.md) · [📚 项目文档](#-项目文档)

</div>

---

## ✨ 特性

- 🗜️ **运行时动态打包** — Sprite 按需装入共享 `Texture2D`，减少 Draw Call 与内存碎片
- 💧 **水位驱动异步重排** — 高/低水位触发双缓冲后台重排，保持图集利用率
- 🚀 **双模式 IO** — 大图集异步流式 + LZ4 解压；小图集常驻内存、空闲自动释放
- ⚡ **高性能装箱** — SIMD 化 Guillotine / 位图 Rect 装箱（Burst + Collections + Mathematics）
- 📱 **跨平台** — Android 走 JNI 原生 AssetManager，其余平台 FileStream
- ⚙️ **全配置化** — 运行时 / 编辑器 / Demo 三层 ScriptableObject，默认值即原行为
- 🤖 **AI 自动化就绪** — 内置 7 个 UnitySkills REST skill，LLM 可接入自检与驱动 Demo/Benchmark（MCP 薄封装未实现，当前仅 REST）

## 📦 安装（UPM）

Package Manager → `+` → **Add package from git URL…**：

```
https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas
```

或本地嵌入式：`Packages/com.ck.dynamicatlas` → 在 `manifest.json` 加 `"com.ck.dynamicatlas": "file:com.ck.dynamicatlas"`。

## 🚀 快速上手

最小可编译示例（加载 → 拿到可显示 Sprite → 重排响应 → 释放销毁的完整闭环）：

```csharp
using UnityEngine;
using CK.DynamicAtlas.Runtime;   // AtlasManager / DynamicAtlasConfig / IDynamicAtlasHandler

public class Demo : MonoBehaviour, IDynamicAtlasHandler
{
    private AtlasManager _manager;
    private SpriteRenderer _renderer;

    void Start()
    {
        _manager = gameObject.AddComponent<AtlasManager>();
        _manager.Init(DynamicAtlasConfig.Default);
        _manager.Handler = this;

        _renderer = new GameObject("SpriteView").AddComponent<SpriteRenderer>();

        // 加载成功回调是 bool；真正的 Sprite 在 OnDataLoaded 里给你
        _manager.EnsureRegionLoaded("ui", "icon_home", ok =>
            Debug.Log($"加载{(ok ? "成功" : "失败")}"));
    }

    // 区域已装入图集：用图集纹理 + 像素矩形创建可显示 Sprite
    public void OnDataLoaded(string atlasName, string spriteName, Texture2D atlasTexture, Rect pixelRect)
    {
        _renderer.sprite = Sprite.Create(atlasTexture, pixelRect,
            new Vector2(0.5f, 0.5f), DynamicAtlasConfig.Default.defaultPixelsPerUnit);
    }

    // 异步重排后图集纹理/位置变了：重建 Sprite 指向新位置
    public void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlasTexture, Rect newPixelRect)
    {
        _renderer.sprite = Sprite.Create(newAtlasTexture, newPixelRect,
            new Vector2(0.5f, 0.5f), DynamicAtlasConfig.Default.defaultPixelsPerUnit);
    }

    public void OnDataReleased(string atlasName, string spriteName) { }

    void OnDestroy()
    {
        if (_renderer != null && _renderer.sprite != null) Destroy(_renderer.sprite);
        _manager?.UnloadRegion("ui", "icon_home");   // 引用计数归零后区域被回收
    }
}
```

**源图约定**：把原始 PNG 放到分组子目录 `Assets/Atlas/<atlasName>/`（本例即 `Assets/Atlas/ui/icon_home.png`），导入格式设为块压缩（Standalone 选 BC7 / 移动选 ASTC_4x4，`isReadable` 可不勾，构建时经 `AtlasBuildPreprocess` 转码）；菜单 `Tools/CK/DynamicAtlas/Compress Atlas Data` 生成 `StreamingAssets` 下的 `.sasdata`+`.txt`。`atlasName` 就是子目录名，`spriteName` 就是 PNG 文件名（不含扩展名）。

导入示例：Package Manager 选中本包 → **Samples** → 导入 `Dynamic Atlas Demo` / `Packer Benchmark`。
完整步骤见 [包 README](Packages/com.ck.dynamicatlas/README.md)。

## 🤖 MCP / 自动化

本包是 **Skill Ready**（UnitySkills REST，7 个 skill；MCP 薄封装未实现，当前仅 REST 形式可用）。接入带 UnitySkills 的工程后，AI 可自检并驱动 Demo/Benchmark：

```text
POST /skill/dynamicatlas_verify_install   {}          # 就绪自检
POST /skill/dynamicatlas_demo_run_test    {testName}  # 触发 Demo 测试
POST /skill/dynamicatlas_benchmark_run    {}          # 触发装箱基准
```

**自然语言命令**（接入后对 AI 直接说）：
- “帮我搭建 CK_DynamicAtlas 的 Demo 测试环境” → 自动导入 Sample、生成图集数据、（经确认后）打开场景并运行
- “帮我跑 CK_DynamicAtlas 的 Benchmark” → 自动打开 Benchmark 场景并触发三件套

> 自动化聚焦**正确性/冒烟**；**性能数字**需人工全速 Game View 运行。
> 完整接入指南：[LLM Entrance](Packages/com.ck.dynamicatlas/Documentation~/LLMEntrance.md)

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

## 🧰 技术细节（待补充）

> 本节由作者撰写。建议大纲：
>
> 1. **问题与动机** — 传统 SpriteAtlas 的痛点（构建期固定、内存碎片、加载卡顿）
> 2. **总体设计** — 协调器 + 装箱 + 双流的职责切分（配 [Architecture.md](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md) 图）
> 3. **装箱算法** — Guillotine 空闲链表分桶 / Rect 位图跳跃表、双缓冲重排
> 4. **IO 与内存** — 块压缩布局、常驻阈值、容器池、零 GC 设计
> 5. **性能数据** — Benchmark 跑分（耗时/利用率）对比表
> 6. **权衡与限制** — 适用场景、已知边界

## � 项目文档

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
- [ ] 干净工程端到端安装验证
- [ ] Standalone / Android Player 构建冒烟
- [ ] RectPacker 路径启用（`packerGridSize`/`packerBuckets` 预留）

## 🤝 贡献

欢迎 Issue / PR。请遵循"核心算法与结构不变"的约束（见 [Architecture.md §7](Packages/com.ck.dynamicatlas/Documentation~/Architecture.md)）。

## 📄 许可证

[木兰宽松许可证 第2版（MulanPSL-2.0）](LICENSE) © CK。第三方组件见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
