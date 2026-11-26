# Harness 操作手册

要在新工程安装，先用[包 README 的安装口令](../README.md#让-ai-帮你安装)。核心包可直接在 Unity Editor 或 batchmode 中使用。宿主安装并启动 UnitySkills 后，还可通过本机 REST 控制导入、生成和验收。通过宿主登记的端口访问 `/health`，确认工程名与版本，再用 `GET /skills?brief=1` 核对接口。以下请求体均为 JSON。

## 第一条成功路径

| 阶段 | 有 UnitySkills | 通用 Unity 操作与判定 |
|---|---|---|
| 导入 | `dynamicatlas_sample_import {"sample":"quickstart"}` | Package Manager → Samples → Import Quick Start。等待编译完成。 |
| 准备 | `dynamicatlas_generate_atlas_data {"sample":"quickstart"}` | 编辑模式执行 QuickStart/Generate Data 菜单，核对生成的三个图集。单独生成数据可保持构建预处理关闭。 |
| 自检 | `dynamicatlas_verify_install {"dataset":"quickstart"}` | 检查 `StreamingAssets/QuickStartAtlas/AtlasManifest.txt` 及索引列出的数据；使用该数据集的 `ready`。 |
| 运行 | `dynamicatlas_open_sample_scene {"sample":"quickstart"}`，然后 `editor_play` | 打开 QuickStart.unity 并 Play。若当前场景含未保存修改，先让用户决定如何处理。 |
| 验收 | 读取本轮 `console_get_logs` | 等本轮 Quick Start 结束，确认加载 15/15、创建 15 个视图、释放后占用回落及最终 PASS。 |

接入宿主业务时，继续按[自有 PNG 与两个视图](FirstIntegration.md)验证文件名映射、共享区域所有权、重排与释放。将纹理导入格式设为与运行时配置一致，默认桌面 DXT5、移动 ASTC 4×4。

## Full Demo 整套验收

1. 在编辑模式导入 Dynamic Atlas Demo，生成 Demo 的 Atlas 数据。需要 Traditional 模式时，另执行 **Tools → Test → 2. 打包所有测试 AssetBundle 与内存分析**。确认源目录、输出目录属于待测数据集。
2. 打开 SampleScene.unity，进入 Play，等待索引就绪。REST 的单项入口 `dynamicatlas_demo_run_test {"testName":"Random80Global"}` 返回 `triggered`，表示已发起。完整验收按模式分别运行以下调用。
3. `POST /skill/dynamicatlas_demo_run_all {"mode":"Dynamic"}`。模式可用 `Dynamic`、`Traditional` 或 `current`（默认）。保存返回的 `runId`。运行中再次启动会被拒绝。
4. `POST /skill/dynamicatlas_demo_get_status {"runId":"上一步返回的 ID"}`。每隔约一秒查询一次，直到 `state` 进入终态，然后对 Traditional 重复。每个用例都会清理上轮视图，等待业务协程和加载回调结束，再按该槽位最后请求的图集键核对实际绑定的 Sprite。

| state | 调用方处理 |
|---|---|
| `running` | 保持 Play，继续查同一 runId。 |
| `passed` | 本模式全部用例完成。读取 results 中每项的 testName、expectedBindings 和 actualBindings。计数单位是显示槽位，超过池容量的请求会复用槽位。 |
| `failed` / `timedOut` | 套件停在第一项失败处。报告 mode、testName、两项绑定数、reason 和本次 Console 错误。修复后可重新发起。 |

例如，`{"testName":"SpaceLocality","state":"failed","expectedBindings":80,"actualBindings":0,"reason":"Image_0 missing ..."}` 表示请求结束后目标图标没有显示。单项超时为 45 秒，滚动用例为 120 秒。最近一次运行的结果在当前 Demo 实例中保留到新一轮开始；退出 Play 或切换场景后要重新运行。

具备 C# 调用能力的通用 Harness 可在 Play 中调用 `AtlasManagerTest.StartSuite("Dynamic")` 和 `AtlasManagerTest.GetSuiteStatus(runId)`，得到相同结果。仅能操作界面的宿主可在 Play 中通过 AtlasManagerTest 组件菜单执行 **Run Dynamic Suite** 或 **Run Traditional Suite**，读取本轮以 `[AtlasSuite]` 开头的终态 JSON。

## 其余入口

- `dynamicatlas_verify_install` 返回包与所选数据集的就绪状态。查包版本、数据缺失或未完成标记时使用。
- `dynamicatlas_sample_import` 和 `dynamicatlas_open_sample_scene` 接受 `quickstart`、`demo`、`benchmark`。只有用户同意放弃未保存场景时，才传 `confirm:true`。
- Benchmark 场景 Play 后执行 `dynamicatlas_benchmark_run {}` 或点击“开始全套测试”。等常规、极端和饱和三项终检与结束日志。性能对比应固定机器、构建目标与运行条件。
- 本包提供 UnitySkills REST 桥接；通用 MCP 宿主可使用自己的场景、菜单、Play 和日志接口。包内 NUnit 回归及 XML 判定见[测试说明](Testing.md)。
