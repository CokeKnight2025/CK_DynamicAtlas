# Architecture — CK Dynamic Atlas

> 包级架构文档。描述模块划分、程序集边界、核心运行时管线与数据流。
> 读者：维护者、二次开发者、需要理解内部机制的接入方。

## 1. 概览

运行时动态图集系统：把分散的 Sprite 在**加载时**动态打包进共享的运行时 `Texture2D` 图集，配合**水位驱动的异步重排**与**双模式 IO**，降低 Draw Call 与内存碎片。面向 Unity 2022.3+，URP 无关。

```mermaid
graph TD
    subgraph Host[宿主工程]
        UI[UI / 业务代码]
    end

    subgraph PKG[com.ck.dynamicatlas]
        subgraph RT[Runtime]
            AM[AtlasManager<br/>协调器/状态机]
            AP[AtlasPacker<br/>区域分配/重排]
            ADL[AtlasDataLoader<br/>清单解析/容器池]
            APS[AsyncPaddedStreamer<br/>大图集: 异步流式+LZ4]
            RBS[ResidentBytesStreamer<br/>小图集: 常驻内存]
            RP[RuntimePacker<br/>Guillotiere/Rect 装箱]
            SAS[StreamingAssetStream<br/>跨平台流]
            HLP[Helper<br/>Logger/SAFile]
        end
        subgraph ED[Editor]
            ADC[AtlasDataCompression<br/>源图→sasdata]
            EDC[DynamicAtlasEditorConfig]
            DDS[DynamicAtlasDemoSkills<br/>REST 自动化]
        end
        subgraph SMP[Samples~]
            QS[Quick Start]
            DEMO[DynamicAtlasDemo]
            BENCH[PackerBenchmark]
        end
    end

    UI --> AM
    AM --> AP
    AM --> ADL
    ADL --> APS
    ADL --> RBS
    AP --> RP
    APS --> SAS
    RBS --> SAS
    ADC --> SAS
    DDS -.反射.-> DEMO
    DDS -.反射.-> BENCH
    QS --> AM
    DEMO --> AM
    BENCH --> RP
```

## 2. 程序集边界

| 程序集 | 命名空间 | 平台 | 职责 |
|---|---|---|---|
| `CK.DynamicAtlas.Runtime` | `CK.DynamicAtlas.Runtime` | 全平台 | 核心：协调器/装箱桥接/双流/加载器 |
| `CK.RuntimePacker` | `CK.RuntimePacker` | 全平台 | C# 矩形装箱算法（Unity Collections / Mathematics） |
| `CK.Helper.Runtime` | `CK.Helper` | 全平台 | Logger、StreamingAssets 读取 |
| `CK.SAS.Runtime` | `CK.SAS` | 全平台 | `Stream` 抽象；Android 走 JNI 原生 |
| `CK.DynamicAtlas.Editor` | `CK.DynamicAtlas.Editor` | Editor | 压缩管线、Editor 配置与数据检查 |
| `CK.SAS.Editor` | `CK.SAS.Editor` | Editor | `.sasdata` 数据构建 |
| `CK.DynamicAtlas.Demo`(.Editor) | `CK.DynamicAtlas.Demo` | 全平台/Editor | Demo 对比与工具（Sample） |
| `CK.RuntimePacker.Benchmark` | `CK.RuntimePacker.Benchmark` | 全平台 | 装箱基准（Sample） |

**依赖方向**（自上而下单向）：Demo/Benchmark → DynamicAtlas.Runtime → {RuntimePacker, SAS.Runtime, Helper.Runtime}；Editor → 对应 Runtime。Sample 程序集 `excludePlatforms` 排除 Player 构建。

## 3. 核心运行时管线

### 3.1 加载装配（Load & Assemble）
1. 业务请求 `EnsureRegionLoaded(atlas, sprite)`。
2. `AtlasManager` 经 `AtlasDataLoader` 解析清单（`.txt` 偏移表），按图集总大小路由：
   - `≤ residentThresholdBytes` → **Resident**（常驻字节流，空闲自动释放）
   - 否则 → **Async**（异步流式 + LZ4 解压）
3. `AtlasPacker` 用装箱算法分配区域，`IPackRequest.OnPackCompleted` 回调坐标。
4. 像素块写入共享 `runtimeAtlas`，经 `IDynamicAtlasHandler.OnDataLoaded` 通知上层建 Sprite。

### 3.2 水位与异步重排（Watermark & Repack）
- 周期性水位监测（`watermarkCheckInterval`）：占用超 `highWatermark` 标记触顶，低于 `lowWatermark` 触发**双缓冲异步重排**（每帧处理 `asyncRepackPerFrame` 张）。
- 重排期间新请求入队挂起，重排完成后恢复；`OnDataRepacked` 通知上层更新 UV。

### 3.3 关键数据结构
- `AtlasKey`：预计算 HashCode 的零 GC 字典键。
- `IPackRequest`：消除 Lambda 闭包 GC 的回调接口。
- 容器池：`AtlasDataLoader` 内部按 2 的幂尺寸池化 `Texture2D`。

## 4. 数据流 / 格式

```
源图 (Editor)
   │  AtlasDataCompression（块压缩 + padding + 可选 LZ4）
   ▼
StreamingAssets/Atlas/<name>.sasdata  +  <name>.txt（偏移清单）+ AtlasManifest.txt（本数据集索引）
   │  运行时：StreamingAssetStream（Android JNI / 其他 FileStream）
   ▼
AtlasDataLoader 解析清单 → 路由 Resident/Async → 解块 → 写入 runtimeAtlas
   ▼
Sprite（pivot=0.5，PPU=defaultPixelsPerUnit）
```
- 块压缩常量（`BLOCK_SIZE=4`、`BYTES_PER_BLOCK=16`）为算法固定值，**不开放配置**。
- Editor 核心构建钩子在打包前生成 `.sasdata`；Android 再将本次生成的数据转为 `.sasdata.mp4` 存入 `SASManaged/`，不依赖导入任何 Sample。

## 5. 配置驱动

| 配置 SO | 作用域 | 加载 |
|---|---|---|
| `DynamicAtlasConfig` | 运行时 | `Resources` / `OverrideDefault` |
| `DynamicAtlasEditorConfig` | 编辑器 | `Assets/Editor/` 资产 / 默认实例 |
| `DynamicAtlasDemoConfig` | Demo | Inspector 注入 `AtlasManagerTest.demoConfig` |

所有配置默认值 = 原始硬编码值；缺省时行为与旧版一致。

## 6. 自动化（REST / MCP）

- 可选的 `CK.DynamicAtlas.Editor.UnitySkillsBridge` 提供安装与生成操作，并通过反射启动 Sample 或查询用例结果。详见 [LLMEntrance.md](LLMEntrance.md)。
- 公开 API 详见 [API.md](API.md)。

## 7. 设计约束（不可破坏）

- **核心算法不动**：`GuillotierePacker` / `RectPacker` / `AtlasPacker` 装箱与重排、双流 IO 核心路径禁止语义变更。
- **结构不动**：Runtime/Editor 分离、单向依赖、Sample 隔离保持不变。
- 运行时代码**不引用** `UnityEditor`（SAS 的 `using UnityEditor` 已修复并 `#if` 隔离）。
