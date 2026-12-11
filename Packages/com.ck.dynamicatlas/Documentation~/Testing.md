# Testing — CK Dynamic Atlas

本包附带正式 NUnit 测试（W-01 测试基线）。说明如何发现、运行以及外部 Git 消费者的必要配置。

## 测试程序集

| 程序集 | 位置 | 平台 | 内容 |
| --- | --- | --- | --- |
| `CK.DynamicAtlas.Tests.Editor` | `Tests/Editor/` | EditMode（Editor only） | 冒烟、配置/清单、缺陷复现（R-01/R-02/R-04/R-07/R-08） |
| `CK.DynamicAtlas.Tests.Runtime` | `Tests/Runtime/` | EditMode + PlayMode | 装箱器契约（GuillotierePacker / RectPacker）、确定性 fixtures、测试替身 |
| `CK.DynamicAtlas.Tests.PlayMode` | `Tests/PlayMode/` | PlayMode（Runtime） | 生命周期相关回归（R-03/R-05/CO-10） |

三个测试程序集均 `defineConstraints = UNITY_INCLUDE_TESTS`、`autoReferenced = false`。`Tests/PlayMode` 的 `includePlatforms` 为空（全平台），`Tests/Editor` 与 `Tests/Runtime` 为 `["Editor"]`，均不会进入 Player 构建。

## 外部 Git UPM 消费者：必须声明 testables

通过 Git URL 安装本包时，Unity 默认**不会**发现并运行包内测试。需在**宿主工程** `Packages/manifest.json` 中加入 `testables`：

```json
{
  "dependencies": {
    "com.ck.dynamicatlas": "https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0"
  },
  "testables": ["com.ck.dynamicatlas"]
}
```

> 注意：这是宿主工程的设置，不在本包内。embedded / file: 本地安装时无需此项即可发现测试。
> 保留宿主已有的其他 `testables` 条目，不要覆盖。
> 示例地址固定到 `v1.1.0` 标签，便于在不同宿主工程中验证同一版包。

## 运行测试

### 编辑器内

`Window → General → Test Runner` → 选择 `EditMode` 或 `PlayMode` → `Run All`。

### 命令行（CI / 批处理）

```powershell
Unity.exe -batchmode -projectPath <工程路径> `
  -runTests -testPlatform EditMode `
  -testResults Logs\editmode-results.xml `
  -logFile Logs\test-run.log
```

- `-testPlatform EditMode` / `PlayMode`。
- 结果输出为 NUnit XML；检查退出码与 `<test-run>` 的 `total`/`failed` 计数——`total=0` 或关键套件全 `skipped` 不得视为通过。

### UnitySkills REST（本仓库）

本仓库嵌入了 UnitySkills，可用 `test_run`（异步 jobId）+ `test_get_result` 运行并按命名空间过滤：

```
POST /skill/test_run          {"testMode":"EditMode","filter":"CK.DynamicAtlas.Tests"}
POST /skill/test_get_result   {"jobId":"<返回的 jobId>"}
```

## HUD 工作台的 PlayMode 测试

在包含 `HudCustomizationDemo.unity` 的版本导入 Dynamic Atlas Demo，按[工作台运行步骤](../README.md#full-demo-与-benchmark)生成图集数据。在 Test Runner 的 PlayMode 页运行 `CK.DynamicAtlas.Demo.Tests.HudWorkbenchTests`。四个用例覆盖四类图标的点击与滚动、五主题切换与选中状态、超出池容量后的复用和回收，以及散射期间切换语言。用例同时检查右栏图集的布局与重排后的纹理绑定。

## 流式读取与分配器回归

R-04 在 EditMode 检查越界与短读，R-07 检查无效释放句柄。分配器契约用例 `Free_FullPageCanBeReusedAcrossGenerationWraps` 检查连续 512 次分配和释放。R-03、R-05、CO-10 依赖协程和销毁生命周期，在 PlayMode 运行。

## 人工验证节点（CO-01~CO-10 修复后，2026-09-10 一次性实测）

以下 5 项涉及多线程竞态与文件系统状态，2026-09-10 在开发宿主内通过临时验证场景逐一实测，**全部 PASS**（详见仓库 `MD/03-验收与修复/2026-09-10-修复完成报告.md`）。这些场景是**一次性验收探针**，验收完成后已于 2026-09-11 移除——对应回归已由 `Tests/PlayMode/`（R-03/R-05/CO-10）与本节下方的可复用 harness 长期覆盖。

| 节点 | 验证目标 | 结果（2026-09-10） |
|------|---------|------|
| R-03 迟到结果泄漏 | CO-01：IO 中销毁组件，无 NativeArray 泄漏 | ✅ PASS（停线程→等退出→回收迟到结果） |
| R-04 清单不匹配 | CO-04：`GetSpriteInfo` 返回 `false` 且不缓存 | ✅ PASS（两次 false、半份 manifest 不缓存） |
| R-05 取消装箱泄漏 | CO-07：取消后 `GetActualUsagePercentage()` 归零 | ✅ PASS（取消=0；阳性对照 Free 后=0） |
| LZ4 垃圾数据 | CO-05：解码失败不产出有效纹理 | ✅ PASS（InvalidDataException，containerSize=0） |
| 构建提交锁冲突 | R17-01：覆盖阶段 IO 失败明确报错并保留 `.incomplete` 标记，构建中止，用户文件保留 | ✅ 机制已改为固定覆盖（锁文件人工复验） |

> 复现这些竞态/故障注入，请使用「测试替身」中的 `GatedStreamingSource`（门闩，确定性控制 IO 在飞窗口）、`DelayedStreamingSource`（时序）与 `FakeStreamingSource`（内容），无需依赖任何已删除的临时场景。

## 确定性 fixtures

`AtlasTestFixtures`（固定种子 `0xC0FFEE`）纯代码生成纹理字节/尺寸/清单，不读取 Samples 或任何外部资源，保证任意机器结果一致。

## 可复用 Test Harness（对外）

`Runtime/DynamicAtlas/Scripts/Testing/`（命名空间 `CK.DynamicAtlas.Runtime.Testing`，属 `CK.DynamicAtlas.Runtime` 程序集，运行时可注入）提供通用测试接缝：

| 组件 | 注入维度 | 用途 |
|------|---------|------|
| `IStreamingSource` / `DefaultStreamingSource` | 字节流源 | 替换真实 StreamingAssets IO |
| `IAtlasClock` / `SystemAtlasClock` | 单调时钟 | 复现缓存超时（R-01） |
| `DelayedStreamingSource` | **时序异常**（`DelayMode.None/PerByte/FixedPerRead`） | 复现「IO 进行中销毁」「异步结果迟到」竞态（R-03/R-05） |

数据内容异常（短读/越界/损坏 LZ4）由 `Tests/Runtime/FakeStreamingSource`（`CorruptionMode.ShortRead/OutOfRange/Corrupt`）覆盖，受控时钟由 `Tests/Runtime/FakeAtlasClock` 覆盖——二者与 `DelayedStreamingSource` 互补，构成完整 streaming 测试 harness。

> `DelayedStreamingSource` 由一次性 CO 验收探针的阻塞流 common 化而来（2026-09-11），探针场景验收完成后已移除。

## 分帧上传实测

**1.1.0 · 2026-12-11**　如果界面经常释放图集区域、重开时仍可复用源数据，可以从每帧 20 张开始验证。缓存重载时，最慢帧的中位数降低 27%，全部图标晚一帧显示。首次加载的最慢帧只缩短 0.06 ms，驻留重开无需上传。因此运行时默认不限量，Demo 的 B 组默认每帧 20 张。

下表对比同一版本的三种设置。时间单位为 ms。每次开窗取一个最慢帧，P95 表示这些最慢帧的第 95 百分位，其余列为中位数。

| 状态 | 每帧上限 | 首张显示 | 全部显示 | 最慢帧 | 最慢帧 P95 | 全部显示所在帧 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 首次加载 | 不限 | 11.941 | 11.941 | 4.814 | 6.19 | 4 |
| 首次加载 | 20 | 10.411 | 13.394 | 4.755 | 5.75 | 5 |
| 首次加载 | 10 | 9.700 | 15.988 | 4.741 | 5.89 | 7 |
| 缓存重载 | 不限 | 7.185 | 7.185 | 3.589 | 4.15 | 4 |
| 缓存重载 | 20 | 6.221 | 8.808 | 2.620 | 3.24 | 5 |
| 缓存重载 | 10 | 5.523 | 11.261 | 2.083 | 2.71 | 7 |
| 驻留重开 | 不限 | 2.532 | 2.532 | 3.052 | 3.70 | 1 |
| 驻留重开 | 20 | 2.537 | 2.537 | 3.025 | 3.60 | 1 |
| 驻留重开 | 10 | 2.540 | 2.540 | 3.004 | 3.53 | 1 |

缓存重载时，每帧 20 张让首张提前 0.96 ms，末张推迟 1.62 ms。改为 10 张，最慢帧降低 42%，末张推迟 4.08 ms（三帧）。首次加载和缓存重载每次都提交 5,324,800 字节。分帧只改变提交时机。

### 测试条件与复测

- Windows Unity 2022.3.62f3 Editor 开启渲染，2388 × 1137，RTX 5090，VSync 1。使用 Demo 素材，从各图集依次取前 5 个条目，去重后取前 40 张，循环填满 110 个槽位。三组都开启采样，未单独调整优先级。
- 使用[侧栏 A/B](../README.md#full-demo-与-benchmark)复测时，保持请求顺序一致。每组新建管理器，初始化后开始计时。依次进行首次加载、释放区域后从 `ResidentCache` 重载、保留区域绑定新视图。首次加载可能命中系统文件缓存。帧末绑定判定见下文。
- 正式对照轮换三种设置的全部六种顺序。每次预热 3 轮，再测 120 轮。上表来自独立编辑器进程。另一轮在功能测试后执行，两次共 2,160 个开窗样本。每帧 20 张的重载最慢帧降幅为 23%–27%，两次都多等一帧显示完毕。
- 本次使用模拟请求，未计入业务 Prefab 初始化，也未连接 Android 真机。调整项目默认值或引入额外上传缓冲前，先在目标设备回放业务请求，检查最慢帧 P95、末张显示时间和临时内存峰值。

### 本次回归范围

去重后 71 项全部通过，包括 48 项 EditMode、22 项 PlayMode 功能测试和 1 项性能对照。计数包含本次验证专用的 4 项集成测试和性能对照，直接运行包内 Test Runner 时数量会有差异。

- 每帧 10 张时，动态图集通过 9 个场景，验证 1,020 个绑定，包括重排期间继续加载。传统图集通过 7 个场景，验证 920 个绑定。
- 覆盖双读源共享额度、优先级、积压恢复、取消后复用、回调中清空队列、HUD 和 Quick Start 重复运行。装箱器使用缩短的功能回归参数，常规 1,000 轮、极端 100 轮、饱和填充 50 轮。
- 从 UPM 重新导入三个 Samples，逐字节对比 28,656 个文件，未发现差异。

## 侧栏采样 A

按[示例步骤](../README.md#full-demo-与-benchmark)运行。首次测量前固定设备、目标帧率和构建配置，分别重复记录三种状态。按实际读源判断是否命中缓存。

- `initial` 是本轮第一次请求，`reload` 释放并重建 Region，`resident` 用新的 Image 绑定仍驻留的 Sprite。上层会合并重复请求。只有新入队的 Region 才出现在 `profile.loads` 中。
- 每个 Load 的 `queuedMs`、`dispatchMs`、`readMs`、`decodedMs`、`uploadMs` 和 `assembledMs` 都从本轮请求开始计时。读源区分 Resident、ResidentCache 和 Stream。读完时间包括调度和等待共享读取的时间。解码就绪和主线程消费之间的差值包括队列等待。
- 按 `uploadFrame` 对照 `frames` 和 Unity Profiler。每帧汇总上传数、含 padding 的有效压缩块字节、提交的容器字节和主线程 `Apply` 耗时。提交字节是传给纹理的载荷，GPU 总线流量需另测。`canvasBuildMs` 取自全局 `Canvas.BuildBatch`，不可用时为 -1。结合 Profiler 的 UI 和主线程时间线检查其他开销。
- `firstMs` 和 `lastMs` 分别在首个和全部 110 个槽位绑定且未被剔除的渲染帧末尾记录。它们是渲染提交的近似值，无法测量屏幕物理显示时间。Editor 批处理只检查绑定，渲染指标为 -1。`slowestMs` 使用下一帧读到的 `unscaledDeltaTime`。
- 接入业务时，在请求前把 `new AtlasLoadProfile()` 赋给 `manager.LoadProfile`，请求全部结束后设回 `null`，再用 `JsonUtility.ToJson` 导出保留的采样对象。采样期间不要跨线程读取进行中的记录。业务脚本需自行记录可见控件、开窗起点和 Prefab 耗时。

## 侧栏采样 B

在同一设备和构建中轮换测试 A 和 B，使用相同的请求顺序。A 关闭限额，B 使用 Inspector 中的 `Sidebar Uploads Per Frame`。两组都显示全部 110 个槽位，保持相同优先级。每份报告包含 `group` 和 `maxUploadsPerFrame`。对照首张和末张绘制帧、开窗最慢帧及每帧上传数。分帧可能让末张图标多等几帧，上传总字节数通常不变。

- 在 `Init` 前配置 `DynamicAtlasConfig.maxUploadsPerFrame`，也可以在运行中设置 `manager.MaxUploadsPerFrame`。0 表示不限量，正数按每个管理器每帧上传的独立图片张数计，不承诺固定毫秒数。开启后两个读源共用队列，在 LateUpdate 处理。回调仍在装配好后触发。
- 在提交请求后调用 `manager.PrioritizeUpload(atlasName, spriteName)` 可以优先消费已解码的可见图。这个调用不会改变装箱或 IO 顺序。未请求或已完成时返回 false。
- `manager.PendingUploadCount` 是等待上传的已解码结果数。下一批 IO 可以在前一批上传完之前派发。积压达到 `maxBatchCount` 时暂停派发，当前在途批次仍可完成。该限制按张数计，较大的容器可能占用较多临时内存。
