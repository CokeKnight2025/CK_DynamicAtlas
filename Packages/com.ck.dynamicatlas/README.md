# CK Dynamic Atlas

中文 · [English](README_EN.md)

在 Unity 游戏里，需要哪个图标，就把它放进一张共享纹理。关闭界面后可以释放空间。包里带一个小示例，也可以换成自己的图片。

适合图标很多、同时可见的少、显示组合随时变化的界面。总是整组显示的素材用传统 SpriteAtlas 更简单。要接入现有 UI，可从两个视图共享一张图开始，核对加载、重排和释放。[自有图片接入示例](Documentation~/FirstIntegration.md) · [LLM / Harness 操作手册](Documentation~/LLMEntrance.md)

## 让 AI 帮你安装

打开要使用图集的 Unity 工程，把下面这段话发给能操作该工程的 AI 助手。安装需要 Unity 2022.3 或更高版本，以及 Unity 能调用的 Git。

> 请在当前 Unity 工程安装 CK Dynamic Atlas。包名是 `com.ck.dynamicatlas`，Git 地址是 `https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0`。如果当前账号用 SSH 访问这个仓库，请改用 `ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0`。先检查是否已安装，保留现有依赖和本地包。用 Unity 包管理器添加；如果只能编辑文件，就把包名和地址加到 `Packages/manifest.json` 的 `dependencies` 里。等 Unity 下载、编译完成后，告诉我实际安装的版本。有报错就给我原文。

仓库设为私有时，运行 Unity 的账号需要有读取权限。能在 Unity 编辑器里执行 C# 的助手也可以直接调用下面这一行。调用返回后，等 Package Manager 的 **In Project** 列表出现 **CK Dynamic Atlas**，再确认 Console 没有编译错误。

```csharp
UnityEditor.PackageManager.Client.Add("ssh://git@github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0");
```

手动安装时，打开 **Window → Package Manager → + → Add package from git URL…**，粘贴上面的 Git 地址即可。安装核心包无需先装 UnitySkills 或 MCP。

### 本地 / Embedded

将 `Packages/com.ck.dynamicatlas` 放入你工程的 `Packages/` 下，或在 `manifest.json` 中加：

```json
"com.ck.dynamicatlas": "file:com.ck.dynamicatlas"
```

## 快速上手

Quick Start 和 Full Demo 随包提供的测试图片来自 [Kenney Game Assets](https://kenney.nl/assets)，采用 CC0。Quick Start 使用其中的 [Emotes Pack](https://kenney.nl/assets/emotes-pack)。[素材来源与许可](THIRD-PARTY-NOTICES.md#3-kenney-game-assets-demo-sample-sprites)

1. 在 Package Manager 选中 CK Dynamic Atlas，打开 **Samples → Quick Start → Import**。
2. 在编辑模式执行 **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**。示例将 30 张自带素材生成到 `StreamingAssets/QuickStartAtlas` 的三个图集。
3. 打开导入的 `QuickStart.unity` 并 Play。默认加载 15 张、创建 15 个视图，释放第一组后保留 10 张。Console 中三项判定和最终 PASS 表示闭环完成。

然后按[用自己的第一张图接入](Documentation~/FirstIntegration.md)加载 `Assets/Atlas/ui/icon_coin.png`，验证共享视图、重排与最后一次释放。此步骤只依赖核心包。运行时接口见 [API](Documentation~/API.md)。

## Full Demo 与 Benchmark

**HUD 自定义工作台**。导入 Dynamic Atlas Demo，执行 **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**，打开 `HudCustomizationDemo.unity` 进入 Play。四个分类可滚动选图，右上角按钮循环切换五套主题。点击地图，每次从鼠标处抛出 64 个随机图标。连续点击可叠加，底部显示池占用。选中 `HudCustomizationDemo` 可在 Inspector 调整单次释放数量和池容量，默认预建 384 个槽位。

Game 视图采用 16:9 双栏布局。左侧地图可释放图标并打开分类列表，右侧实时显示图集的加载、回收和重排。顶栏的 **English / 中文** 按钮可在演示过程中切换语言。

![在地图上释放图标、滚动选择准星和切换皮肤时，右侧图集同步更新](Documentation~/media/hud-workbench-zh.gif)

[观看中文录屏（MP4，18 秒）](Documentation~/media/hud-workbench-zh.mp4)

从旧版本升级时，请在 Package Manager 中重新导入 1.1.0 的示例，避免同一场景或程序集存在两份。

**侧栏采样 A/B**。生成 Demo 图集数据后，在 `SampleScene.unity` 点击 **侧栏采样 A · 110 次请求**（不限量）或 **侧栏采样 B · 分帧上传**（默认每帧 20 张，可在 Inspector 的 Sidebar Uploads Per Frame 调整）。默认用示例素材模拟 110 次请求、40 个不同的图标。要按业务顺序回放，将每行一组 `atlas,sprite`、保留重复项的文本拖到 `AtlasManagerTest → Sidebar Trace`。这组测试使用独立网格，不含业务 Prefab 初始化。测试会清空当前 Demo 的图标。

每轮依次记录初次加载、释放 Region 后重载和保留 Region 再绑定。测进程首开需要重启应用后首先运行此项。查看 Console 中的 `[Sidebar A]` 或 `[Sidebar B]`，三份 JSON 保存在 `Application.persistentDataPath`。详见[指标说明](Documentation~/Testing.md#侧栏采样-a)。

**动态图集和传统图集对比**：导入 Dynamic Atlas Demo，执行 **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**。默认先查找 `Assets/Atlas`，在使用自有源图的宿主中，可通过编辑器配置的 `atlasSourceDirectoryOverride` 指向导入的 Demo/Atlas 目录。随后执行 **Tools → Test → 2. 打包所有测试 AssetBundle 与内存分析**，打开 `SampleScene.unity` 并 Play，在两个模式运行同一用例。传统 Bundle 输出在 `Assets/StreamingAssets/AssetBundles/Test`。建议在独立测试工程运行对比，两条数据生成命令都会刷新对应输出。

**装箱基准**：导入 Packer Benchmark，打开 `Benchmark.unity` 并 Play，点击“开始全套测试”。它独立运行常规插拔、极端插拔与饱和填充。

## Android 真机实践

项目作者已在 macOS 和 iOS 上亲自测试过本包。下文的 Android 结果来自单台设备，无法保证其他机型、系统版本或 GPU 的兼容性。接入前请在目标设备上验证打包、图集读取和显示。

在一个接入本包的游戏项目中，我们用同一台 Android 真机、相同账号进度，以高画质和目标 30 FPS 遍历了 33 个 UI 页面或页签。整体体验令人满意。两次独立重启后，主界面和侧栏面板的图标均正常显示。

**侧栏开窗。** 五次开窗覆盖首次打开、重复打开和重启后首开。每次请求 110 次，涉及相同的 40 张图，合计 550 次请求全部成功。整窗就绪耗时为 161.5–278.0 ms，中位数为 193.4 ms，其中包含 Prefab 加载和界面初始化。图标异步赋值，最后一张图标的上屏时间需要另外测量。测试者没有感到明显卡顿，开窗附近仍采到过 133.0 ms 的单帧。

**绘制批次。** 画面稳定后，用远程 Frame Debugger 统计单帧的 `Canvas.RenderSubBatch` 事件。两包有五个画面可对照。

| 画面 | 普通图集包 | DynamicAtlas 包 |
| --- | ---: | ---: |
| 主界面 | 40 | 35 |
| 侧栏面板 | 72 | 55 |
| 面板 A | 88 | 89 |
| 面板 B | 49 | 49 |
| 返回主界面 | 41 | 35 |

侧栏差距最大，少了 17 批（23.6%），DynamicAtlas 包三次侧栏抓帧均为 55 批。面板 A 相差 1 批，面板 B 持平。两包的构建、场景镜头、部分界面内容和抓帧前的访问路线有差异，无法单独量出动态图集对批次的贡献。

**图集显存。** 普通包的真机快照中，主界面驻留图集纹理为 15.47 MiB，打开侧栏后为 17.91 MiB，实际增加 2.44 MiB。DynamicAtlas 包采用 2048 × 2048 的 ASTC 4×4 标准页，关闭 mipmap 时每页纹理占 4.00 MiB。本轮缺少同画面的动态页驻留数量和尺寸，实际显存差值仍待验证。

单独核算侧栏的 40 张图时，它们分布在 8 张普通图集页上，合计 12.79 MiB。按五次请求记录分别从空页回放，40 张图每次都装进了 1 张动态页。假设设备原生支持 ASTC 4×4，且侧栏独占这些资源，计入默认上传纹理池后，预计 GPU 纹理载荷为 **5.33 MiB**，比 12.79 MiB 少 **7.46 MiB（58.3%）**。实际开窗时，主界面可能已持有部分普通图集，动态页也可能已有空位或碎片。CPU 侧源数据缓存和临时缓冲另计。

### 接入项目如何管理图标引用

本案例还按需创建和回收 2048 × 2048 的图集页。开源包的每个 `AtlasManager` 在初始化时创建一张共享纹理，默认 4096 × 4096，卸载图标时归还其中的区域供后续请求复用。评估包的显存时应按自己的配置尺寸计入整张纹理。

接入项目把 UI 图标的加载收口到同一入口。界面通过这个入口异步请求 Sprite，绑定后持有引用。比如两个面板共用一个图标，关闭其中一个时只归还它持有的引用，另一个仍可继续显示。面板暂时隐藏时保留引用，真正关闭并播完退场动画后才归还。最后一个引用归还后，图标占用的槽位才可释放，整页槽位都释放后才可回收页纹理。

Full Demo 的 `SpriteHandler` 和 `SpriteAssetCache` 已演示视图绑定、共享引用计数和最后一次释放。接入项目进一步把这套约定用于业务 UI 的图标请求，并将释放时机接入窗口生命周期。[查看 Demo 实现](Samples~/DynamicAtlasDemo/Test/SpriteHandler.cs)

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

- 需要 Unity 2022.3 或更高版本。已验证 Windows Player 和一台 Android 真机。项目作者也已在 macOS 和 iOS 上实测。核心包与 URP 无关，依赖 ugui 与标准模块。
- Android 需 `com.unity.modules.androidjni`（已在 `package.json` 声明）。

## 许可证

本包以 **木兰宽松许可证 第2版（MulanPSL-2.0）** 发布，见 [LICENSE.md](LICENSE.md)。
第三方组件声明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) 与 [Documentation~/ThirdParty.md](Documentation~/ThirdParty.md)（含 guillotiere、K4os.Compression.LZ4、UnitySkills、Android 原生 .so 与 Demo 用的 Kenney CC0 素材）。
