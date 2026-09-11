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
    "com.ck.dynamicatlas": "https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas"
  },
  "testables": ["com.ck.dynamicatlas"]
}
```

> 注意：这是宿主工程的设置，不在本包内。embedded / file: 本地安装时无需此项即可发现测试。
> 保留宿主已有的其他 `testables` 条目，不要覆盖。

## 运行测试

### 编辑器内

`Window → General → Test Runner` → 选择 `EditMode` 或 `PlayMode` → `Run All`。

### 命令行（CI / 批处理）

```powershell
Unity.exe -batchmode -quit -projectPath <工程路径> `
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

## 已知缺陷复现用例（known-issue）

`Tests/Editor/R0*_*.cs` 中的复现用例标注 `[Ignore("known-issue R-0x")]`，对应评估报告的 R-04/R-07 尚未修复项；修复落地后摘除对应 `Ignore` 转绿。R-01/R-02/R-05 已在 `[Unreleased]` 修复并转绿。

> **R-03 / R-05 / CO-10 已迁移至 PlayMode**：`Tests/PlayMode/` 下的用例依赖真实 Unity 生命周期（`StartCoroutine` / `OnDestroy`），EditMode 中无法真实执行。PlayMode 测试通过 Test Runner 的 PlayMode 标签运行。

## 人工验证节点（CO-01~CO-10 修复后）

以下场景涉及多线程竞态与文件系统状态，自动化测试难以稳定复现。本仓库已构造 5 个 Unity 测试场景（`Assets/Scenes/COValidation/`）并在编辑器内实测，**2026-09-10 全部 PASS**。

| 场景 | 验证目标 | 操作要点 | 结果（2026-09-10） |
|------|---------|---------|------|
| **R-03 迟到结果泄漏** | CO-01 修复生效 | 场景 `CO01_R03_LateIoResult` → Play：注入阻塞 `IStreamingSource`，IO 中销毁组件，确认无 NativeArray 泄漏 | ✅ PASS（OnDestroy 停线程→等退出→回收迟到结果） |
| **R-04 清单不匹配** | CO-04 修复生效 | 场景 `CO02_R04_ManifestMismatch` → Play：构造 format/padding 不匹配清单，确认 `GetSpriteInfo` 返回 `false` 且不缓存 | ✅ PASS（两次 false、半份 manifest 不缓存） |
| **R-05 取消装箱泄漏** | CO-07 修复生效 | 场景 `CO03_R05_CancelPack` → Play：`AtlasPacker.RequestPack` 后立即取消，确认 `GetActualUsagePercentage()` 归零 | ✅ PASS（取消任务占用=0；阳性对照 Free 后=0） |
| **LZ4 垃圾数据** | CO-05 修复生效 | 场景 `CO04_LZ4_GarbageData` → Play：注入 16 字节 `0xAB` 作为 LZ4 输入，确认解码失败不产出有效纹理 | ✅ PASS（decode 失败 InvalidDataException，containerSize=0） |
| **构建提交锁冲突** | CO-02/CO-03 修复生效 | 菜单 `Tools/CO/4-5 BuildLock/Step 1→Step 2`：提交阶段锁住 `.current`，确认失败时旧产物完整、用户文件保留 | ✅ PASS（失败不伪成功、旧目录完整、user-notes.txt 保留） |

> 验证场景与脚本：运行时 MonoBehaviour 在 `Assets/COValidation/`，菜单工具在 `Assets/Editor/`（`COValidationSceneBuilder.cs` / `CO05_BuildLockConflict.cs`）。场景一键生成：`Tools/CO/Build Validation Scenes`。
> 注意：验证 MonoBehaviour **必须放运行时程序集**（`Assets/COValidation/`），不能放 `Assets/Editor/`——Editor 程序集组件无法序列化进场景。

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

> `DelayedStreamingSource` 由 CO 验证脚本的 `BlockingStreamingSource` common 化而来（2026-09-11）。宿主 CO 验证脚本（`Assets/COValidation/CO01`/`CO04`）现直接调用其工厂方法 `DelayedStreamingSource.Blocking(...)` / `.Immediate(...)`，行为不变。
