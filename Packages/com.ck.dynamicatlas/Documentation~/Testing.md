# Testing — CK Dynamic Atlas

本包附带正式 NUnit 测试（W-01 测试基线）。说明如何发现、运行以及外部 Git 消费者的必要配置。

## 测试程序集

| 程序集 | 位置 | 平台 | 内容 |
| --- | --- | --- | --- |
| `CK.DynamicAtlas.Tests.Editor` | `Tests/Editor/` | EditMode（Editor only） | 冒烟、配置/清单、缺陷复现（R-01/R-02/R-04/R-05/R-07） |
| `CK.DynamicAtlas.Tests.Runtime` | `Tests/Runtime/` | EditMode + PlayMode | 装箱器契约（GuillotierePacker / RectPacker）、确定性 fixtures、测试替身 |

两个测试程序集均 `defineConstraints = UNITY_INCLUDE_TESTS`、`autoReferenced = false`，`includePlatforms = ["Editor"]`，不会进入 Player 构建。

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

`Tests/Editor/R0*_*.cs` 中的复现用例标注 `[Ignore("known-issue R-0x")]`，对应评估报告的 R-04/R-05/R-07 尚未修复项；修复落地后摘除对应 `Ignore` 转绿。R-01/R-02 已在 `[Unreleased]` 修复并转绿。

## 确定性 fixtures

`AtlasTestFixtures`（固定种子 `0xC0FFEE`）纯代码生成纹理字节/尺寸/清单，不读取 Samples 或任何外部资源，保证任意机器结果一致。
