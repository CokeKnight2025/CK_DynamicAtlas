# LLM Entrance — AI 自动化接入指南

> 面向接入本包的 **MCP / UnitySkills 宿主工程** 的 AI Agent（Copilot / Claude / 其他 LLM）。
> 本文是 AI 的"入口说明书"：如何自检、如何触发 Demo/Benchmark、边界在哪、何时交还人工。

本包同时是 **Skill Ready**（UnitySkills REST，端口 8090–8100）与 **MCP Ready**（mcp-for-unity，`http://127.0.0.1:7788/mcp`）。

---

## 1. 定位与原则

| 原则 | 说明 |
|---|---|
| **正确性可自动化，性能数字须人工** | 装箱/图集/IO 的**正确性与冒烟**可全程 AI 驱动；**Benchmark 的耗时/利用率数字**必须在**全速 Game View** 人工跑一次才算数（REST 逐帧步进会扭曲时序）。 |
| **手动入口永远保留** | 所有自动化入口都是对原 UI 按钮的薄封装，人工随时可接管。 |
| **Sample 可选** | Demo/Benchmark 代码在 `Samples~`，未导入时相关入口优雅降级（报错并提示导入），核心库不受影响。 |

---

## 2. 自检（任何操作前先跑）

```
POST /skill/dynamicatlas_verify_install   {}
```

返回字段：
- `assemblies`：7 个程序集是否齐备（Runtime/Editor/Demo/RuntimePacker/Benchmark/Helper/SAS）
- `streamingDataReady` / `sasDataFileCount`：StreamingAssets 图集数据是否就绪
- `samplesImported`：`dynamicAtlasDemo` / `packerBenchmark` 是否已导入
- `ready`：核心可运行的总判定

**决策**：`ready=false` 且缺图集数据 → 先在 Editor 配置开启 `enableBuildPreprocess` 并执行一次压缩（见根 README "打包"）；缺 Sample → 引导用户在 Package Manager 导入。

---

## 3. 触发入口

所有入口都是 **REST skill**（UnitySkills）。调用前默认已在 Play 模式；不在则先 `editor_play`。

**环境搭建（setup，Editor 侧）**

| Skill | 用途 | 关键参数 |
|---|---|---|
| `dynamicatlas_verify_install` | 就绪自检（只读） | 无 |
| `dynamicatlas_sample_import` | 导入 Sample 到 Assets（幂等） | `sample` = `demo`/`benchmark` |
| `dynamicatlas_generate_atlas_data` | 生成图集流式数据到 StreamingAssets | 无 |
| `dynamicatlas_open_sample_scene` | 打开 Sample 场景（带脏场景守卫） | `sample`、`confirm` |

**运行触发（run，需 Play）**

| Skill | 用途 | 关键参数 |
|---|---|---|
| `dynamicatlas_demo_run_test` | 触发单个 Demo 测试 | `testName` |
| `dynamicatlas_demo_run_all` | 冒烟跑全部 Demo 测试 | 无 |
| `dynamicatlas_benchmark_run` | 触发装箱基准三件套 | 无 |

**Demo 测试名**（`testName`，`Test` 前缀可省，大小写不敏感）：
`SpaceLocality`、`LifecycleFragmentation`、`BaselinePrewarm`、`Random80Global`、`Extreme4PerAtlas`、`ScrollMagnified50`、`AsyncRepack`、`AsyncRepackEdgeCase`

### 配套通用 skill（宿主已有）
- 进/出 Play：`editor_play` / `editor_stop`
- 截图：`camera_screenshot` / `scene_screenshot`
- 日志：`console_get_logs`（参数 `type` / `limit` / `filter`）
- 场景：`scene_load`

---

## 3.5 自然语言命令手册（LLM Command Playbook）

玩家用一句话就能让 AI 搭好并运行 Demo/Benchmark。LLM 应按下列映射执行。

### 命令 A：“帮我搭建 CK_DynamicAtlas 的 Demo 测试环境”

```
1. dynamicatlas_verify_install                    # 看缺什么
2. dynamicatlas_sample_import {sample:"demo"}     # 未导入则导入（幂等）
3. dynamicatlas_generate_atlas_data {}            # 生成/刷新图集数据（幂等）
4. dynamicatlas_open_sample_scene {sample:"demo"} # 打开 SampleScene
5. editor_play                                    # 运行
6. console_get_logs {type:"Log"}                  # 应见 “运行时索引构建完成，共载入 N 个 Sprite”
7. camera_screenshot                              # 视觉确认 UI/图片渲染
```

### 命令 B：“帮我跑 CK_DynamicAtlas 的 Benchmark”

```
1. dynamicatlas_sample_import {sample:"benchmark"}
2. dynamicatlas_open_sample_scene {sample:"benchmark"}   # 打开 Benchmark.unity
3. editor_play
4. dynamicatlas_benchmark_run {}                           # 触发三件套
5. console_get_logs {type:"Log"}                           # 读 利用率/重叠校验 日志
```
> Benchmark 正确性可自动读；**性能数字**须人工全速跑（见 §6）。

### 场景切换守卫（重要）
`dynamicatlas_open_sample_scene` 的行为：
- **当前场景有未保存修改** 且 `confirm=false` → **停止**，返回 `needsConfirmation=true` 与 `currentScene`/`targetScene`。此时 LLM **必须**先问用户：“当前场景 X 有未保存修改，是否放弃并前往 Sample 场景？” 用户同意后用 `confirm=true` 重调。
- 当前场景**干净**（或 `confirm=true`）→ 直接打开目标场景。

> 不要在用户未确认时强行带 `confirm=true`。

## 4. 标准调用序列

### 4.1 Demo 冒烟（正确性）
```
1. dynamicatlas_verify_install            # 确认 ready
2. editor_play                            # 进入 Play（SampleScene 已含 AtlasManager）
3. dynamicatlas_demo_run_test {testName:"Random80Global"}
4. console_get_logs {type:"Log"}          # 应见 “全局随机获取80张图片 | Mode: Dynamic”
5. camera_screenshot                      # 视觉确认 80 张图渲染
6. editor_stop
```

### 4.2 Benchmark 冒烟（正确性，非性能）
```
1. editor_play                            # Benchmark 场景
2. dynamicatlas_benchmark_run             # 启动 常规/极端插拔 + 饱和灌注
3. console_get_logs {type:"Log"}          # 观察 “Done / Utilization / 重叠校验” 日志
4. editor_stop
```
> 得到的是**功能正确性**结论。要**性能数字**请走 §6 人工审核入口。

---

## 5. 边界与注意事项

- **不要**用 `editor_playmode_step` 逐帧跑 Benchmark 来读耗时——结果无意义。
- Demo/Benchmark 结果区是 `OnGUI`（IMGUI），截图需 **Game View**，不是 Scene View。
- `demo_run_test` 需在含 `AtlasManagerTest` 的 Demo 场景；`benchmark_run` 需在 Benchmark 场景。
- 重复触发保护：测试中再次触发会返回 `triggered=false`（不报错）。

---

## 6. 人工审核入口（性能与最终验收）

| 项 | 人工操作 | 看什么 |
|---|---|---|
| Benchmark 性能 | 全速 Play → Game View 点 **Start All Benchmarks** | 分配/释放耗时、峰值/平均利用率 |
| Demo 体验 | 全速 Play → Demo UI 各测试按钮 | 水位 UI、重排动效、滚动流畅度 |
| 视觉回归 | 截图对比 | Debug Canvas 图集排布、UI 对齐 |

> AI 负责"功能对不对、装没装好、跑没跑起来"；人负责"快不快、好不好看、能不能上线"。

---

## 7. MCP（mcp-for-unity）现状

- 服务器：`http://127.0.0.1:7788/mcp`（本工程已接）。
- 当前 4 个动作以 **REST skill** 提供。MCP 侧的 `[McpForUnityTool]` 薄封装为**后续增量**——同一套 static 入口（`AtlasManagerTest.RunTest` / `PackerBenchmark.StartAllBenchmarks`）已就位，MCP tool 只需反射调用即可，无需改运行时。
