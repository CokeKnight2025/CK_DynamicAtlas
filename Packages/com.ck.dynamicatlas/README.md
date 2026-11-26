# CK Dynamic Atlas

在 Unity 游戏里，需要哪个图标，就把它放进一张共享纹理。关闭界面后可以释放空间。包里带一个小示例，也可以换成自己的图片。

## 让 AI 帮你安装

打开要使用图集的 Unity 工程，把下面这段话发给能操作该工程的 AI 助手。安装需要 Unity 2022.3 或更高版本，以及 Unity 能调用的 Git。

> 请在当前 Unity 工程安装 CK Dynamic Atlas。包名是 `com.ck.dynamicatlas`，Git 地址是 `https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#UPM_Test`。如果当前账号用 SSH 访问这个仓库，请改用 `ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#UPM_Test`。先检查是否已安装，保留现有依赖和本地包。用 Unity 包管理器添加；如果只能编辑文件，就把包名和地址加到 `Packages/manifest.json` 的 `dependencies` 里。等 Unity 下载、编译完成后，告诉我实际安装的版本。有报错就给我原文。

仓库设为私有时，运行 Unity 的账号需要有读取权限。能在 Unity 编辑器里执行 C# 的助手也可以直接调用下面这一行。调用返回后，等 Package Manager 的 **In Project** 列表出现 **CK Dynamic Atlas**，再确认 Console 没有编译错误。

```csharp
UnityEditor.PackageManager.Client.Add("ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#UPM_Test");
```

手动安装时，打开 **Window → Package Manager → + → Add package from git URL…**，粘贴上面的 Git 地址即可。安装核心包无需先装 UnitySkills 或 MCP。

### 本地 / Embedded

将 `Packages/com.ck.dynamicatlas` 放入你工程的 `Packages/` 下，或在 `manifest.json` 中加：

```json
"com.ck.dynamicatlas": "file:com.ck.dynamicatlas"
```

## 快速上手

1. 在 Package Manager 选中 CK Dynamic Atlas，打开 **Samples → Quick Start → Import**。
2. 在编辑模式执行 **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**。示例将 30 张自带素材生成到 `StreamingAssets/QuickStartAtlas` 的三个图集。
3. 打开导入的 `QuickStart.unity` 并 Play。默认加载 15 张、创建 15 个视图，释放第一组后保留 10 张。Console 中三项判定和最终 PASS 表示闭环完成。

然后按[用自己的第一张图接入](Documentation~/FirstIntegration.md)加载 `Assets/Atlas/ui/icon_coin.png`，验证共享视图、重排与最后一次释放。此步骤只依赖核心包。运行时接口见 [API](Documentation~/API.md)。

## Full Demo 与 Benchmark

**动态图集和传统图集对比**：导入 Dynamic Atlas Demo，执行 **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**。默认先查找 `Assets/Atlas`，在使用自有源图的宿主中，可通过编辑器配置的 `atlasSourceDirectoryOverride` 指向导入的 Demo/Atlas 目录。随后执行 **Tools → Test → 2. 打包所有测试 AssetBundle 与内存分析**，打开 `SampleScene.unity` 并 Play，在两个模式运行同一用例。传统 Bundle 输出在 `Assets/StreamingAssets/AssetBundles/Test`。建议在独立测试工程运行对比，两条数据生成命令都会刷新对应输出。

**装箱基准**：导入 Packer Benchmark，打开 `Benchmark.unity` 并 Play，点击“开始全套测试”。它独立运行常规插拔、极端插拔与饱和填充。

## 打包（Player 构建）

图集数据需在打包前注入 `StreamingAssets`。核心 Editor 程序集内的 `AtlasBuildPreprocess` 会在构建时自动处理，但**默认关闭**，以免干扰不使用动态图集的工程；不需要导入 Demo Sample：

1. 创建 `DynamicAtlasEditorConfig`，保存为 `Assets/Editor/DynamicAtlasEditorConfig.asset`。
2. 勾选 **`enableBuildPreprocess`**。
3. 正常打包即可——构建时会自动压缩图集并注入。

**源图路径**：默认自动定位（优先 `DynamicAtlasConfig.atlasSourceDirectory`，不存在则回退到已导入 Sample 的 `Atlas` 目录）。也可用 `DynamicAtlasEditorConfig.atlasSourceDirectoryOverride` 显式指定。源目录缺失或压缩失败时构建会停止并报告错误，避免把陈旧数据误打进 Player。Android 构建会把本次生成的 `.sasdata` 转换到 `StreamingAssets/SASManaged/`，使用 `.sasdata.mp4` 后缀避免 APK 压缩。

> 不开启 `enableBuildPreprocess` 时，构建完全不触碰图集数据，等同于本包不存在。

Android 上需要从 APK 里只读一小段数据。两个小型原生库负责打开文件、跳到指定位置和读取字节。用途、接口和重写时的验证步骤见 [Android 怎么读取图集文件](Documentation~/AndroidAssetStream.md)。

## 配置

| 配置 | 类型 | 作用域 | 说明 |
|------|------|--------|------|
| `DynamicAtlasConfig` | ScriptableObject | 运行时 | 图集尺寸、水位、批处理、常驻阈值、IO 缓冲、平台纹理格式等 |
| `DynamicAtlasEditorConfig` | ScriptableObject | 编辑器 | 构建预处理开关、源图路径覆盖、压缩 Padding、总表文件名、Demo 导入/打包参数 |
| `DynamicAtlasDemoConfig` | ScriptableObject | Demo | SampleScene 测试参数（池大小、随机种子、加载数量等） |

所有配置默认值即原始硬编码值，不创建资源时行为与旧版一致。

- 运行时：`Assets/Create/CK/DynamicAtlas/Config`，放到任意 `Resources/` 下命名为 `DynamicAtlasConfig.asset` 即被自动加载；或用 `DynamicAtlasConfig.OverrideDefault(cfg)` 注入。
- 编辑器通过固定路径 `Assets/Editor/DynamicAtlasEditorConfig.asset` 加载配置。在 `Assets/Editor` 目录中通过 **Create → CK → DynamicAtlas → Editor Config** 创建，保留默认文件名。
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
    ├── QuickStart/            # 精简最小示例（30 张随包提供的 Kenney emote）
    ├── DynamicAtlasDemo/      # 动态 vs 传统图集对比 Demo + Kenney 素材
    └── PackerBenchmark/       # 装箱算法性能基准
```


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
