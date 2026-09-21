# CK Dynamic Atlas

运行时动态图集系统（Unity 2022.3+）。在加载时将 Sprite 动态打包进共享的运行时图集纹理，支持水位驱动的异步重排、LZ4 压缩流式数据、常驻内存小图集，以及与传统 `SpriteAtlas` 流程的对比演示。

## 功能

- **动态运行时图集**：按需把 Sprite 打包进共享 `Texture2D`，减少 Draw Call 与内存碎片。
- **双模式 IO**：
  - 大图集走 `AsyncPaddedStreamer`（异步流式读取 + LZ4 解压）；
  - 小图集（≤ `residentThresholdBytes`）走 `ResidentBytesStreamer`（常驻内存，空闲自动释放）。
- **水位驱动异步重排**：高/低水位触发后台重排，保持图集利用率。
- **高性能装箱算法**：`GuillotierePacker`（SIMD 化、缓存行对齐）与 `RectPacker`，基于 Burst/Collections/Mathematics。
- **跨平台流式读取**：`StreamingAssetStream` 在 Android 走 JNI 原生 `AssetManager`，其他平台回退 `FileStream`。
- **可配置**：运行时参数集中在 `DynamicAtlasConfig`，Editor 构建参数集中在 `DynamicAtlasEditorConfig`，Demo 参数集中在 `DynamicAtlasDemoConfig`。

## 安装

### 通过 Git URL（推荐）

Unity Package Manager → `+` → `Add package from git URL…`，填入：

```
https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas
```

### 本地 / Embedded

将 `Packages/com.ck.dynamicatlas` 放入你工程的 `Packages/` 下，或在 `manifest.json` 中加：

```json
"com.ck.dynamicatlas": "file:com.ck.dynamicatlas"
```

## 快速上手

1. **导入 Demo**：Package Manager 选中本包 → `Samples` → 导入 `Dynamic Atlas Demo`。
2. **生成图集数据**：菜单 `Tools/CK/DynamicAtlas/Compress Atlas Data (Fast GPU)`，将源图（默认 `Assets/Atlas`）压缩为 `StreamingAssets` 下的 `.sasdata` + `.txt` 与总表。
3. **运行**：打开 Demo 场景，进入 Play，对比动态图集与传统图集表现。

> **清单头说明**：每个数据集的索引 `<数据集>/AtlasManifest.txt`（如 `StreamingAssets/Atlas/AtlasManifest.txt`）首行为清单头 `#v2,schemaVersion,textureFormat,padding,useLZ4`，用于运行时校验清单与配置一致性；读取端应跳过 `#` 开头的行。
>
> **平台相关**：图集数据是**按目标平台生成的**。切换 Build Target 后必须重新执行压缩管线，使数据的纹理格式与目标平台匹配（Standalone 用 DXT5/BC7、移动端用 ASTC_4x4），否则运行时 `Graphics.CopyTexture` 会报"compressed format not supported"。

最小代码（完整闭环：加载 → 拿到可显示 Sprite → 重排响应 → 释放销毁）：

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

**源图约定**：原始 PNG 放分组子目录 `Assets/Atlas/<atlasName>/`（本例 `Assets/Atlas/ui/icon_home.png`），导入格式选块压缩（Standalone BC7 / 移动 ASTC_4x4）；菜单压缩生成 `StreamingAssets` 下的 `.sasdata`+`.txt`。`atlasName`=子目录名，`spriteName`=PNG 文件名（不含扩展名）。加载成功回调是 `bool`，可显示 Sprite 在 `OnDataLoaded` 的图集纹理+像素矩形中创建。

## 打包（Player 构建）

图集数据需在打包前注入 `StreamingAssets`。核心 Editor 程序集内的 `AtlasBuildPreprocess` 会在构建时自动处理，但**默认关闭**，以免干扰不使用动态图集的工程；不需要导入 Demo Sample：

1. 创建 `DynamicAtlasEditorConfig`（`Assets/Create/CK/DynamicAtlas/Editor Config`，建议放 `Assets/Editor/`）。
2. 勾选 **`enableBuildPreprocess`**。
3. 正常打包即可——构建时会自动压缩图集并注入。

**源图路径**：默认自动定位（优先 `DynamicAtlasConfig.atlasSourceDirectory`，不存在则回退到已导入 Sample 的 `Atlas` 目录）。也可用 `DynamicAtlasEditorConfig.atlasSourceDirectoryOverride` 显式指定。源目录缺失或压缩失败时构建会停止并报告错误，避免把陈旧数据误打进 Player。Android 构建会把本次生成的 `.sasdata` 转换到 `StreamingAssets/SASManaged/`，使用 `.sasdata.mp4` 后缀避免 APK 压缩。

> 不开启 `enableBuildPreprocess` 时，构建完全不触碰图集数据，等同于本包不存在。

## 配置

| 配置 | 类型 | 作用域 | 说明 |
|------|------|--------|------|
| `DynamicAtlasConfig` | ScriptableObject | 运行时 | 图集尺寸、水位、批处理、常驻阈值、IO 缓冲、平台纹理格式等 |
| `DynamicAtlasEditorConfig` | ScriptableObject | 编辑器 | 构建预处理开关、源图路径覆盖、压缩 Padding、总表文件名、Demo 导入/打包参数 |
| `DynamicAtlasDemoConfig` | ScriptableObject | Demo | SampleScene 测试参数（池大小、随机种子、加载数量等） |

所有配置默认值即原始硬编码值，不创建资源时行为与旧版一致。

- 运行时：`Assets/Create/CK/DynamicAtlas/Config`，放到任意 `Resources/` 下命名为 `DynamicAtlasConfig.asset` 即被自动加载；或用 `DynamicAtlasConfig.OverrideDefault(cfg)` 注入。
- 编辑器：`Assets/Create/CK/DynamicAtlas/Editor Config`，建议放在 `Assets/Editor/DynamicAtlasEditorConfig.asset`。
- Demo：`Assets/Create/CK/DynamicAtlas/Demo Config`，拖到 `AtlasManagerTest.demoConfig`。

## 目录结构

```
Packages/com.ck.dynamicatlas/
├── Runtime/
│   ├── DynamicAtlas/          # 核心运行时（CK.DynamicAtlas.Runtime）
│   ├── RuntimePacker/         # 装箱算法（CK.RuntimePacker）
│   ├── Helper/                # 日志 / StreamingAssets 工具（CK.Helper）
│   ├── StreamingAssetStream/  # 跨平台流（CK.SAS）+ Android 原生插件
│   └── Plugins/LZ4/           # K4os.Compression.LZ4.dll
├── Editor/
│   ├── DynamicAtlas/          # 压缩管线（CK.DynamicAtlas.Editor）
│   └── StreamingAssetStream/  # SAS 数据构建（CK.SAS.Editor）
└── Samples~/
    ├── QuickStart/            # 精简最小示例（程序化确定性小图，无外部素材）
    ├── DynamicAtlasDemo/      # 动态 vs 传统图集对比 Demo + Kenney 素材
    └── PackerBenchmark/       # 装箱算法性能基准
```

> **首次接入推荐 `Quick Start`**：菜单 `Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data` 生成确定性数据 → 场景挂 `QuickStartDemo` → Play，Console 输出 4 项 ✔/✘ 判定（加载→检查→释放→重排→检查）。详见 [Samples~/QuickStart/README.md](Samples~/QuickStart/README.md)。

### 测试与 Test Harness（可复用）

本包附带正式 NUnit 测试与一套**测试接缝**（`Runtime/DynamicAtlas/Scripts/Testing/`，命名空间 `CK.DynamicAtlas.Runtime.Testing`）及**测试替身**（`Tests/Runtime/`，命名空间 `CK.DynamicAtlas.Tests.Runtime`）：

| 组件 | 位置 | 作用 | 典型用途 |
|------|------|------|---------|
| `IStreamingSource` / `DefaultStreamingSource` | Runtime 接缝 | 字节流源接缝 | 注入受控流替代真实 StreamingAssets IO |
| `IAtlasClock` / `SystemAtlasClock` | Runtime 接缝 | 单调时钟接缝 | 注入受控时钟复现缓存超时（R-01） |
| `FakeStreamingSource` | Tests | 数据内容异常（短读/越界/损坏 LZ4） | 复现 R-04 损坏流 |
| `DelayedStreamingSource` | Tests | 时序异常注入（阻塞/按字节延迟/固定延迟） | 复现「IO 进行中销毁」「异步结果迟到」竞态 |
| `GatedStreamingSource` | Tests | 门闩流（确认读取已开始→销毁→放行） | 确定性复现销毁竞态（R-03/R17-05） |
| `FakeAtlasClock` | Tests | 受控时钟 | 缓存超时测试 |

用法示例（异步流销毁竞态，需引用 Tests 程序集）：

```csharp
streamer.Source = new DelayedStreamingSource(data, DelayedStreamingSource.DelayMode.PerByte, msPerByte: 50);
streamer.Init(cfg);
streamer.ProcessBatch(requests, onData, onComplete);
// IO 阻塞中销毁 streamer → 断言迟到结果被回收、无 NativeArray 泄漏
```

测试运行方式见 [Documentation~/Testing.md](Documentation~/Testing.md)。

### 构建产物固定目录（每次生成覆盖）

`AtlasDataCompression` 生成的图集数据采用**固定目录、每次覆盖**布局；本项目不提供图集多版本管理（无 `.versions`/`.current`/历史保留/热切换）：

```
StreamingAssets/Atlas/
├── AtlasManifest.txt    # 本数据集索引（含清单头）
├── atlas1.sasdata
└── atlas1.txt
```

- **固定覆盖**：每个数据集目录持有自己的索引与产物；不同数据集（如 `Atlas/` 与 `QuickStartAtlas/`）互不覆写。成功生成覆盖同名产物，并按旧索引清理本工具上一轮生成但本轮不再需要的条目——只删索引列出的自有文件，不按扩展名扫描用户文件。
- **失败边界**：覆盖前先完成全部输入与产物校验，校验失败不动正式产物；覆盖阶段 IO 失败明确报错并保留 `.incomplete` 未完成标记——加载入口与构建入口检测到该标记即拒绝使用数据，要求重新完整生成。不做跨文件事务回滚，允许覆盖未完成、重新生成即可恢复。
- **离线操作**：生成是离线/构建前操作，Play 或进入 Play 期间拒绝生成；自定义调用方须先停止并释放 Loader/Manager，再生成并重新初始化。不支持活跃加载期间覆盖图集。
- **旧版本布局迁移**：停止运行 → 删除已确认属于本工具的旧 `.versions/`、`.current` 与根 `StreamingAssets/AtlasManifest.txt` → 重新执行压缩管线生成固定布局。旧版本目录不再被读取。

## 平台支持

- Standalone / Android / iOS（Unity 2022.3+，URP 无关，核心仅依赖 ugui 与标准模块）。
- Android 需 `com.unity.modules.androidjni`（已在 `package.json` 声明）。

## 许可证

本包以 **木兰宽松许可证 第2版（MulanPSL-2.0）** 发布，见 [LICENSE.md](LICENSE.md)。
第三方组件声明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) 与 [Documentation~/ThirdParty.md](Documentation~/ThirdParty.md)（含 guillotiere、K4os.Compression.LZ4、UnitySkills、Android 原生 .so 与 Demo 用的 Kenney CC0 素材）。
