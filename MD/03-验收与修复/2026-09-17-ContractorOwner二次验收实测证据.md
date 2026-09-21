# Contractor Owner 二次验收实测证据

日期：2026-09-17。目标 HEAD：`bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55`，包版本 0.2.0；Unity 2022.3.62f3。

主工程 Windows Editor / Android Active Build Target；另建独立临时 Windows 宿主，使用本地 file: 包路径，未安装 UnitySkills、URP 或 Full Demo。只复制当前 QuickStart Sample，额外验收驱动仅在临时宿主内。不是公网 Git 安装测试。

## 测试原始结果

### EditMode：只选本包 Editor + Runtime 程序集

```json
{
  "result": {
    "success": true,
    "message": "Test job status retrieved.",
    "error": null,
    "data": {
      "job_id": "359a650ea15b4a7fb3bcb9793516be6e",
      "status": "succeeded",
      "mode": "EditMode",
      "started_unix_ms": 1789611041649,
      "finished_unix_ms": 1789611048736,
      "last_update_unix_ms": 1789611048736,
      "progress": {
        "completed": 40,
        "total": 40,
        "current_test_full_name": null,
        "current_test_started_unix_ms": 1789611048493,
        "last_finished_test_full_name": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Free_RestoresUsageToZero",
        "last_finished_unix_ms": 1789611048494,
        "stuck_suspected": false,
        "editor_is_focused": false,
        "blocked_reason": null,
        "failures_so_far": [],
        "failures_capped": false
      },
      "error": null,
      "result": {
        "mode": "EditMode",
        "summary": {
          "total": 39,
          "passed": 39,
          "failed": 0,
          "skipped": 0,
          "durationSeconds": 2.058454,
          "resultState": "Passed"
        },
        "results": [
          {
            "name": "Fixtures_GenerateManifest_CorrectCountAndUnique",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.Fixtures_GenerateManifest_CorrectCountAndUnique",
            "state": "Passed",
            "durationSeconds": 0.0090713,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Fixtures_GenerateSizes_IsDeterministic",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.Fixtures_GenerateSizes_IsDeterministic",
            "state": "Passed",
            "durationSeconds": 0.0018186,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Fixtures_GenerateTextureBytes_CorrectLength",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.Fixtures_GenerateTextureBytes_CorrectLength",
            "state": "Passed",
            "durationSeconds": 0.0002723,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "RectPacker_AllocateBatch_CountsAndPositionsValid",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.RectPacker_AllocateBatch_CountsAndPositionsValid",
            "state": "Passed",
            "durationSeconds": 0.0423718,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "AsyncPaddedStreamer_DefaultSource_IsDefaultStreamingSource",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.AsyncPaddedStreamer_DefaultSource_IsDefaultStreamingSource",
            "state": "Passed",
            "durationSeconds": 0.0013452,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "ResidentBytesStreamer_DefaultClock_IsSystemAtlasClock",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.ResidentBytesStreamer_DefaultClock_IsSystemAtlasClock",
            "state": "Passed",
            "durationSeconds": 0.0010088,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "ResidentBytesStreamer_DefaultSource_IsDefaultStreamingSource",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.ResidentBytesStreamer_DefaultSource_IsDefaultStreamingSource",
            "state": "Passed",
            "durationSeconds": 0.0002848,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "SystemAtlasClock_GetTimestamp_IsMonotonic",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.SystemAtlasClock_GetTimestamp_IsMonotonic",
            "state": "Passed",
            "durationSeconds": 0.0002984,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "SystemAtlasClock_TicksFromSeconds_MatchesStopwatchFrequency",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.SystemAtlasClock_TicksFromSeconds_MatchesStopwatchFrequency",
            "state": "Passed",
            "durationSeconds": 0.0002655,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R01_Cache_NotEvicted_BeforeAutoReleaseSeconds",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R01_CacheTimeoutReproTests.R01_Cache_NotEvicted_BeforeAutoReleaseSeconds",
            "state": "Passed",
            "durationSeconds": 0.0034942,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R01_ReleaseTicks_IsInitialized_AfterInit",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R01_CacheTimeoutReproTests.R01_ReleaseTicks_IsInitialized_AfterInit",
            "state": "Passed",
            "durationSeconds": 0.0003456,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R02_AtlasBaseDirectory_UsesInjectedConfig_NotDefault",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R02_NonDefaultConfigReproTests.R02_AtlasBaseDirectory_UsesInjectedConfig_NotDefault",
            "state": "Passed",
            "durationSeconds": 0.0341664,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R02_ResidentThreshold_UsesInjectedConfig_NotDefault",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R02_NonDefaultConfigReproTests.R02_ResidentThreshold_UsesInjectedConfig_NotDefault",
            "state": "Passed",
            "durationSeconds": 0.0078392,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R03_Destroy_WithoutInit_DoesNotThrow",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R03_DestroyCleanupTests.R03_Destroy_WithoutInit_DoesNotThrow",
            "state": "Passed",
            "durationSeconds": 0.0012026,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R03_FreeAll_AfterInit_ReleasesPooledContainers",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R03_DestroyCleanupTests.R03_FreeAll_AfterInit_ReleasesPooledContainers",
            "state": "Passed",
            "durationSeconds": 0.0082497,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R04_OutOfRangeRead_IsRejected_NotTreatedAsValidPixels",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R04_CorruptedStreamReproTests.R04_OutOfRangeRead_IsRejected_NotTreatedAsValidPixels",
            "state": "Passed",
            "durationSeconds": 0.0382506,
            "message": null,
            "stackTrace": null,
            "output": "Batch Complete! Total Time: 23.48 ms, Main Thread Time: 0.48 ms\r\n"
          },
          {
            "name": "R04_ShortRead_IsRejected_NotPaddedWithGarbage",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R04_CorruptedStreamReproTests.R04_ShortRead_IsRejected_NotPaddedWithGarbage",
            "state": "Passed",
            "durationSeconds": 0.0234913,
            "message": null,
            "stackTrace": null,
            "output": "Batch Complete! Total Time: 10.91 ms, Main Thread Time: 0.16 ms\r\n"
          },
          {
            "name": "R05_CancelBeforePackReproTests",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R05_CancelBeforePackReproTests",
            "state": "Passed",
            "durationSeconds": 0.0000732,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R07_Free_ContrastWith_RectPacker_WhichRejectsStaleHandle",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R07_InvalidHandleFreeReproTests.R07_Free_ContrastWith_RectPacker_WhichRejectsStaleHandle",
            "state": "Passed",
            "durationSeconds": 0.0021897,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R07_Free_OutOfRangeIndex_DoesNotCorruptState",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R07_InvalidHandleFreeReproTests.R07_Free_OutOfRangeIndex_DoesNotCorruptState",
            "state": "Passed",
            "durationSeconds": 0.0046615,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R07_Free_StaleGenerationHandle_IsRejected",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R07_InvalidHandleFreeReproTests.R07_Free_StaleGenerationHandle_IsRejected",
            "state": "Passed",
            "durationSeconds": 0.0010433,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_AtlasManager_Init_RejectsInvalidConfig",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_AtlasManager_Init_RejectsInvalidConfig",
            "state": "Passed",
            "durationSeconds": 0.0019019,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_AtlasSize_NotPowerOfTwo_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_AtlasSize_NotPowerOfTwo_Fails",
            "state": "Passed",
            "durationSeconds": 0.0005242,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_AtlasSize_ZeroOrNegative_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_AtlasSize_ZeroOrNegative_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002997,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_MaxBatchCount_NonPositive_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_MaxBatchCount_NonPositive_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002428,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_Padding_NotMultipleOfFour_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_Padding_NotMultipleOfFour_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002406,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_SupportedTextureFormats_Pass",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_SupportedTextureFormats_Pass",
            "state": "Passed",
            "durationSeconds": 0.0003833,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_UnsupportedTextureFormat_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_UnsupportedTextureFormat_Fails",
            "state": "Passed",
            "durationSeconds": 0.0003309,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_ValidConfig_Passes",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_ValidConfig_Passes",
            "state": "Passed",
            "durationSeconds": 0.0002084,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_Watermark_Inverted_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_Watermark_Inverted_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002573,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsDoNotOverlap",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_AllocationsDoNotOverlap",
            "state": "Passed",
            "durationSeconds": 0.0078156,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsStayInBounds",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_AllocationsStayInBounds",
            "state": "Passed",
            "durationSeconds": 0.0011034,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_OversizedRequestIsRejected",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_OversizedRequestIsRejected",
            "state": "Passed",
            "durationSeconds": 0.0002686,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_UsedAreaMatchesSumOfAllocated",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_UsedAreaMatchesSumOfAllocated",
            "state": "Passed",
            "durationSeconds": 0.0003356,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Free_RestoresUsageToZero",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Free_RestoresUsageToZero",
            "state": "Passed",
            "durationSeconds": 0.0006698,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsDoNotOverlap",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_AllocationsDoNotOverlap",
            "state": "Passed",
            "durationSeconds": 0.0096343,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsStayInBounds",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_AllocationsStayInBounds",
            "state": "Passed",
            "durationSeconds": 0.0025736,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_OversizedRequestIsRejected",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_OversizedRequestIsRejected",
            "state": "Passed",
            "durationSeconds": 0.0003453,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_UsedAreaMatchesSumOfAllocated",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_UsedAreaMatchesSumOfAllocated",
            "state": "Passed",
            "durationSeconds": 0.0007705,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Free_RestoresUsageToZero",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Free_RestoresUsageToZero",
            "state": "Passed",
            "durationSeconds": 0.0008069,
            "message": null,
            "stackTrace": null,
            "output": ""
          }
        ]
      }
    },
    "hint": null
  }
}
```

### PlayMode：只选本包 PlayMode 程序集

```json
{
  "result": {
    "success": true,
    "message": "Test job status retrieved.",
    "error": null,
    "data": {
      "job_id": "22fa47eb5d834f48a1779dc8015260a6",
      "status": "succeeded",
      "mode": "PlayMode",
      "started_unix_ms": 1789611060678,
      "finished_unix_ms": 1789611083226,
      "last_update_unix_ms": 1789611083226,
      "progress": {
        "completed": 4,
        "total": 4,
        "current_test_full_name": null,
        "current_test_started_unix_ms": 1789611083182,
        "last_finished_test_full_name": "CK.DynamicAtlas.Tests.PlayMode.R05_CancelBeforePackPlayModeTests.R05_NormalTask_PackSucceeds_UsagePositive_ThenFree",
        "last_finished_unix_ms": 1789611083211,
        "stuck_suspected": false,
        "editor_is_focused": false,
        "blocked_reason": null,
        "failures_so_far": [],
        "failures_capped": false
      },
      "error": null,
      "result": {
        "mode": "PlayMode",
        "summary": {
          "total": 4,
          "passed": 4,
          "failed": 0,
          "skipped": 0,
          "durationSeconds": 2.6823921,
          "resultState": "Passed"
        },
        "results": [
          {
            "name": "CO10_RepeatedInitDestroy_ConfigSnapshotDisposed",
            "fullName": "CK.DynamicAtlas.Tests.PlayMode.R03_LateIoResultPlayModeTests.CO10_RepeatedInitDestroy_ConfigSnapshotDisposed",
            "state": "Passed",
            "durationSeconds": 1.0603882,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked",
            "fullName": "CK.DynamicAtlas.Tests.PlayMode.R03_LateIoResultPlayModeTests.R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked",
            "state": "Passed",
            "durationSeconds": 1.5189392,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R05_CancelledTask_PackResultIsFreed_NotLeaked",
            "fullName": "CK.DynamicAtlas.Tests.PlayMode.R05_CancelBeforePackPlayModeTests.R05_CancelledTask_PackResultIsFreed_NotLeaked",
            "state": "Passed",
            "durationSeconds": 0.0257075,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R05_NormalTask_PackSucceeds_UsagePositive_ThenFree",
            "fullName": "CK.DynamicAtlas.Tests.PlayMode.R05_CancelBeforePackPlayModeTests.R05_NormalTask_PackSucceeds_UsagePositive_ThenFree",
            "state": "Passed",
            "durationSeconds": 0.0289503,
            "message": null,
            "stackTrace": null,
            "output": ""
          }
        ]
      }
    },
    "hint": null
  }
}
```

### 提交失败：指针悬空

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "root": "%TEMP%\\CKOwnerSept17-a31b2b3223a548cbbb4933b4d944aba7",
      "error": "Sharing violation on path %TEMP%\\CKOwnerSept17-a31b2b3223a548cbbb4933b4d944aba7\\AtlasManifest.txt",
      "pointer": "new",
      "newVersionExists": false,
      "oldVersionExists": true,
      "resolved": "%TEMP%\\CKOwnerSept17-a31b2b3223a548cbbb4933b4d944aba7",
      "userNoteExists": true
    },
    "compiler": "codedom"
  }
}
```

### manifest 缓存与新版本数据混用

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "cachedWidth": 4,
      "newVersionDeclaredWidth": 8,
      "requests": [
        {
          "path": "%TEMP%/CKOwnerVersion17-ac76e9bf521a46b8903eaa7aac40d49d/.versions/b/atlas",
          "width": 4,
          "height": 4,
          "length": 16
        }
      ]
    },
    "compiler": "codedom"
  }
}
```

### 清单非法输入矩阵

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "name": "mismatch",
        "accepted": false,
        "width": 0,
        "offset": 0,
        "length": 0
      },
      {
        "name": "bad_header",
        "accepted": true,
        "width": 4,
        "offset": 0,
        "length": 16
      },
      {
        "name": "unknown_header",
        "accepted": true,
        "width": 4,
        "offset": 0,
        "length": 16
      },
      {
        "name": "negative_length",
        "accepted": true,
        "width": 4,
        "offset": -16,
        "length": 16
      },
      {
        "name": "negative_dimensions",
        "accepted": true,
        "width": -4,
        "offset": 0,
        "length": 16
      }
    ],
    "compiler": "codedom"
  }
}
```

### 官方 Sample 导入状态与服务识别

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "name": "Quick Start",
        "path": "D:\\OpenSource\\CK_DynamicAtlas\\Assets\\Samples\\CK Dynamic Atlas\\0.2.0\\Quick Start",
        "imported": false,
        "serviceScene": "unsupported",
        "script": "DynamicAtlasDemo"
      },
      {
        "name": "Dynamic Atlas Demo",
        "path": "D:\\OpenSource\\CK_DynamicAtlas\\Assets\\Samples\\CK Dynamic Atlas\\0.2.0\\Dynamic Atlas Demo",
        "imported": true,
        "serviceScene": null,
        "script": "DynamicAtlasDemo"
      },
      {
        "name": "Packer Benchmark",
        "path": "D:\\OpenSource\\CK_DynamicAtlas\\Assets\\Samples\\CK Dynamic Atlas\\0.2.0\\Packer Benchmark",
        "imported": false,
        "serviceScene": null,
        "script": "PackerBenchmark"
      }
    ],
    "compiler": "codedom"
  }
}
```

### LZ4 垃圾输入：双流返回失败

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "stream": "AsyncPaddedStreamer",
        "size": 0,
        "created": false
      },
      {
        "stream": "ResidentBytesStreamer",
        "size": 0,
        "created": false
      }
    ],
    "compiler": "codedom"
  }
}
```

### 上轮四项非法配置：逐项拒绝

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "input": "atlasSize=2",
        "rejected": true,
        "error": "Owner17: atlasSize(2) 必须 ≥ minContainerSize(64)"
      },
      {
        "input": "minContainerSize=3",
        "rejected": true,
        "error": "Owner17: minContainerSize 必须为 2 的幂且 ≥ 4，当前=3"
      },
      {
        "input": "maxConcurrentLoadTasks=0",
        "rejected": true,
        "error": "Owner17: maxConcurrentLoadTasks 必须 ≥ 1，当前=0"
      },
      {
        "input": "lowWatermark=NaN",
        "rejected": true,
        "error": "Owner17: lowWatermark 必须为有限数，当前=NaN"
      }
    ],
    "compiler": "codedom"
  }
}
```

### 真实 PlayMode 受控 IO 销毁：启动

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "stream": "AsyncPaddedStreamer",
        "entered": true,
        "destroyMs": 252
      },
      {
        "stream": "ResidentBytesStreamer",
        "entered": true,
        "destroyMs": 0
      }
    ],
    "compiler": "codedom"
  }
}
```

### 真实 PlayMode 受控 IO 销毁：结果与清理

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "stream": "AsyncPaddedStreamer",
        "destroyed": true,
        "running": false,
        "results": 0,
        "nativeArrays": 0,
        "cacheEntries": 0
      },
      {
        "stream": "ResidentBytesStreamer",
        "destroyed": true,
        "running": false,
        "results": 1,
        "nativeArrays": 0,
        "cacheEntries": 1
      }
    ],
    "compiler": "codedom"
  }
}
```

### 结束时主工程场景状态

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "playing": false,
      "compiling": false,
      "scene": "",
      "dirty": false,
      "roots": [
        "Main Camera",
        "Directional Light"
      ]
    },
    "compiler": "codedom"
  }
}
```

## 独立临时宿主与 Windows Player

```json
{
  "host": "%TEMP%/CKOwnerAcceptance17-b6956b4341bb4c0ab638873b422bbd76",
  "initialResult": "GENERATE FAIL: 源目录中没有可导出的图集纹理，已中止（旧产物保持不变）。",
  "adjustedResult": "[QuickStart] ✘✘ FAIL：见上方 ✘ 项。",
  "events": "Log: AudioListener component deleted: Component belongs to a disabled built-in package.\nLog: [QuickStart] ══ Quick Start 开始 ══\nLog: [QuickStart] 已初始化 AtlasManager（atlasSize=256, base=QuickStartAtlas, format=DXT5）\nLog: [QuickStart] 开始加载 15 张 emote（3 组）…（若全部失败，请先运行菜单 Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data）\nLog: [QuickStart] 加载完成：15/15，图集占用=0.1318\nLog: [QuickStart] 释放第一组（qs_small）…\nLog: [QuickStart] 加载每组剩余 emote 以触发水位重排…\nLog: [QuickStart] ══ Quick Start 结束 ══\nLog: [判定1] 全部加载成功且占用>0: True ✔\r\n[判定2] 已创建可显示 Sprite（15 个视图）: True ✔\r\n[判定3] 释放后占用回落(0.1318→0.0879): True ✔\r\n[判定4] 观察到重排回调(OnDataRepacked): False ✘ FAIL\r\n\nLog: [QuickStart] ✘✘ FAIL：见上方 ✘ 项。\n",
  "build": "Succeeded errors=0",
  "assemblies": [
    "CK.DynamicAtlas.Editor.dll",
    "CK.DynamicAtlas.QuickStart.dll",
    "CK.DynamicAtlas.QuickStart.Editor.dll",
    "CK.DynamicAtlas.Runtime.dll",
    "CK.Helper.Runtime.dll",
    "CK.RuntimePacker.dll",
    "CK.SAS.Editor.dll",
    "CK.SAS.Runtime.dll"
  ]
}

```

实际 Player 日志摘录（DXT5 格式预置条件与 Editor 运行相同）：

```text
Mono config path = '%TEMP%/CKOwnerAcceptance17-b6956b4341bb4c0ab638873b422bbd76/Player/MonoBleedingEdge/etc'
Input System module state changed to: Initialized.
[PhysX] Initialized MultithreadedTaskDispatcher with 28 workers.
Initialize engine version: 2022.3.62f3 (96770f904ca7)
[Subsystems] Discovering subsystems at path %TEMP%/CKOwnerAcceptance17-b6956b4341bb4c0ab638873b422bbd76/Player/Owner_Data/UnitySubsystems
GfxDevice: creating device client; threaded=0; jobified=0
Direct3D:
    Version:  Direct3D 11.0 [level 11.1]
    Renderer: NVIDIA GeForce RTX 5060 (ID=0x2d05)
    Vendor:   NVIDIA
    VRAM:     7807 MB
    Driver:   32.0.15.8157
Begin MonoManager ReloadAssembly
- Loaded All Assemblies, in  0.100 seconds
- Finished resetting the current domain, in  0.001 seconds
[PhysX] Initialized MultithreadedTaskDispatcher with 28 workers.
UnloadTime: 0.536500 ms
[QuickStart] ══ Quick Start 开始 ══
[QuickStart] 已初始化 AtlasManager（atlasSize=256, base=QuickStartAtlas, format=DXT5）
[QuickStart] 开始加载 15 张 emote（3 组）…（若全部失败，请先运行菜单 Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data）
[QuickStart] 加载完成：15/15，图集占用=0.1318
[QuickStart] 释放第一组（qs_small）…
[QuickStart] 加载每组剩余 emote 以触发水位重排…
[QuickStart] ══ Quick Start 结束 ══
[判定1] 全部加载成功且占用>0: True ✔
[判定2] 已创建可显示 Sprite（15 个视图）: True ✔
[判定3] 释放后占用回落(0.1318→0.0879): True ✔
[判定4] 观察到重排回调(OnDataRepacked): False ✘ FAIL
[QuickStart] ✘✘ FAIL：见上方 ✘ 项。
[ResidentBytesStreamer] Auto released resident atlas: QuickStartAtlas/.versions/20260917_022052_57d29829/qs_large
[ResidentBytesStreamer] Auto released resident atlas: QuickStartAtlas/.versions/20260917_022052_57d29829/qs_small
[ResidentBytesStreamer] Auto released resident atlas: QuickStartAtlas/.versions/20260917_022052_57d29829/qs_medium

Packages/com.ck.dynamicatlas/Samples~/QuickStart/Editor/QuickStartDataGenerator.cs:49:            string prevBase = rcfg.atlasBaseDirectory;
Packages/com.ck.dynamicatlas/Samples~/QuickStart/Editor/QuickStartDataGenerator.cs:51:            rcfg.atlasBaseDirectory = OutputSubDir;
Packages/com.ck.dynamicatlas/Samples~/QuickStart/Editor/QuickStartDataGenerator.cs:57:            rcfg.atlasBaseDirectory = prevBase;
Packages/com.ck.dynamicatlas/Samples~/DynamicAtlasDemo/Test/AtlasManagerTest.cs:179:        string manifestFileName = "AtlasManifest.txt";
Packages/com.ck.dynamicatlas/Samples~/DynamicAtlasDemo/Test/AtlasManagerTest.cs:183:            string[] atlasNames = StreamingAssetFile.ReadAllLines(manifestFileName);
Packages/com.ck.dynamicatlas/Samples~/DynamicAtlasDemo/Test/AtlasManagerTest.cs:223:            Debug.LogError($"Failed to load AtlasManifest: {e}");
ProjectSettings/EditorSettings.asset
log4cxx: setFile(C:\ProgramData\SkyGuard\log\CodexSandboxOffline\sgephook_git.exe.log,true) call failed.
log4cxx: IO Exception : status code = 720003
log4cxx: No output stream or file set for the appender named [file].
log4cxx: setFile(C:\ProgramData\SkyGuard\log\CodexSandboxOffline\sgephook_git.exe.log,true) call failed.
log4cxx: IO Exception : status code = 720003
log4cxx: No output stream or file set for the appender named [file].
   Id   CPU
   --   ---
12692 88.19


```

默认流程首先失败：Generator 固定导入 BC7，而新宿主 DynamicAtlasConfig 默认 Standalone=DXT5。之后仅在临时宿主把生成 PNG 的 Standalone importer override 改为 DXT5，再运行原 Generator/原 Demo；未改 Sample 源码。这一步是定位后续问题的受控前置条件，不能算默认 QuickStart 已通过。

该调整后：Editor 和 Windows Player 均加载 15/15，判定1/2/3通过、判定4失败。Windows BuildPipeline 报 Succeeded errors=0，CLI退出码0；Player真实运行使用 Direct3D11 / NVIDIA GPU，并读到版本目录数据。没有做图像参考像素比对。Windows产物中 .current 与 .versions 均存在，不能把 Android 的路径问题误写成‘所有平台均未打包隐藏文件’。

临时宿主路径：`%TEMP%/CKOwnerAcceptance17-b6956b4341bb4c0ab638873b422bbd76`。
日志：`owner-editor-retry.log`（默认生成）、`owner-quickstart-compatible.log`（调整格式后的Editor）、`owner-build.log`（Windows构建）、`owner-player.log`（实际Player）。临时文件不是仓库交付文件，关键结果已嵌入本MD。初次沙箱进程无法连接现有许可证服务，停止该测试进程后，在允许访问本机服务的环境中重跑；没有安装/购买许可证。

## 可重复探针

除生命周期探针要求真实 PlayMode 外，其他方法体在 EditMode 用 Unity MCP execute_code 执行。只对新建唯一临时目录操作，禁止拿实际产物制造文件锁冲突。

### 版本提交失败探针

```csharp
var root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"CKOwnerSept17-"+Guid.NewGuid().ToString("N"));
var oldDir=System.IO.Path.Combine(root,".versions","old");var newDir=System.IO.Path.Combine(root,".versions","new");
System.IO.Directory.CreateDirectory(oldDir);System.IO.Directory.CreateDirectory(newDir);
System.IO.File.WriteAllText(System.IO.Path.Combine(root,".current"),"old");
System.IO.File.WriteAllText(System.IO.Path.Combine(oldDir,"atlas.txt"),"old payload");
var stagedManifest=System.IO.Path.Combine(newDir,"AtlasManifest.txt");System.IO.File.WriteAllText(stagedManifest,"new manifest");
var target=System.IO.Path.Combine(root,"AtlasManifest.txt");System.IO.File.WriteAllText(target,"old manifest");System.IO.File.WriteAllText(System.IO.Path.Combine(root,"user-notes.txt"),"user data");
var t=typeof(CK.DynamicAtlas.Editor.AtlasDataCompression);var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;string failure=null;
using(var handle=new System.IO.FileStream(target,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.None)){
try{t.GetMethod("CommitVersion",flags).Invoke(null,new object[]{root,newDir,"new"});t.GetMethod("CommitStagedFile",flags).Invoke(null,new object[]{stagedManifest,target});}
catch(Exception e){failure=e.InnerException==null?e.Message:e.InnerException.Message;t.GetMethod("FailAndCleanupVersion",flags).Invoke(null,new object[]{"OwnerSept17 expected failure",newDir});}}
return new{root=root,error=failure,pointer=System.IO.File.ReadAllText(System.IO.Path.Combine(root,".current")),newVersionExists=System.IO.Directory.Exists(newDir),oldVersionExists=System.IO.Directory.Exists(oldDir),resolved=CK.DynamicAtlas.Editor.AtlasDataCompression.ResolveCurrentVersionDir(root),userNoteExists=System.IO.File.Exists(System.IO.Path.Combine(root,"user-notes.txt"))};
```

### 缓存/文件跨版本混用

```csharp
var root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"CKOwnerVersion17-"+Guid.NewGuid().ToString("N"));
var a=System.IO.Path.Combine(root,".versions","a");var b=System.IO.Path.Combine(root,".versions","b");System.IO.Directory.CreateDirectory(a);System.IO.Directory.CreateDirectory(b);
System.IO.File.WriteAllText(System.IO.Path.Combine(root,".current"),"a");System.IO.File.WriteAllText(System.IO.Path.Combine(a,"atlas.txt"),"sprite,4,4\n");System.IO.File.WriteAllText(System.IO.Path.Combine(b,"atlas.txt"),"sprite,8,8\n");
var cfg=ScriptableObject.CreateInstance<CK.DynamicAtlas.Runtime.DynamicAtlasConfig>();cfg.atlasBaseDirectory=root;cfg.useLZ4Compression=false;cfg.padding=0;cfg.residentThresholdBytes=0;
var go=new GameObject("OwnerSept17_Version");var s=go.AddComponent<CK.DynamicAtlas.Runtime.AsyncPaddedStreamer>();
var loader=new CK.DynamicAtlas.Runtime.AtlasDataLoader(s,null,cfg);CK.DynamicAtlas.Runtime.AtlasDataLoader.SpriteInfo info;loader.GetSpriteInfo("atlas","sprite",out info);
System.IO.File.WriteAllText(System.IO.Path.Combine(root,".current"),"b");
loader.Load(new System.Collections.Generic.List<CK.DynamicAtlas.Runtime.AtlasLoadContext>{new CK.DynamicAtlas.Runtime.AtlasLoadContext{atlasName="atlas",spriteName="sprite",Width=4,Height=4}},()=>{});
var q=(System.Collections.Concurrent.ConcurrentQueue<CK.DynamicAtlas.Runtime.AsyncPaddedStreamer.IORequest>)s.GetType().GetField("_requestQueue",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(s);
var report=q.ToArray().Select(r=>new{path=r.FilePath,width=r.Width,height=r.Height,length=r.CompressedSize}).ToArray();
UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(cfg);return new{cachedWidth=info.Width,newVersionDeclaredWidth=8,requests=report};
```

### 清单解析输入矩阵

```csharp
var root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"CKOwnerManifest17-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(root);
var cfg=ScriptableObject.CreateInstance<CK.DynamicAtlas.Runtime.DynamicAtlasConfig>();cfg.atlasBaseDirectory=root;cfg.padding=0;cfg.useLZ4Compression=true;
var cases=new System.Collections.Generic.Dictionary<string,string>{
{"mismatch","#v2,2,4,8,0\nsprite,4,4,16\n"},
{"bad_header","#v2,2,not-format,not-padding,not-lz4\nsprite,4,4,16\n"},
{"unknown_header","#v99,99,4,8,0\nsprite,4,4,16\n"},
{"negative_length","#v2,2,"+(int)cfg.GetPlatformTextureFormat()+",0,1\na,4,4,-16\nb,4,4,16\n"},
{"negative_dimensions","#v2,2,"+(int)cfg.GetPlatformTextureFormat()+",0,1\nsprite,-4,4,16\n"}};
var reports=new System.Collections.Generic.List<object>();
foreach(var kv in cases){System.IO.File.WriteAllText(System.IO.Path.Combine(root,kv.Key+".txt"),kv.Value);var loader=new CK.DynamicAtlas.Runtime.AtlasDataLoader(null,null,cfg);CK.DynamicAtlas.Runtime.AtlasDataLoader.SpriteInfo si;bool accepted=loader.GetSpriteInfo(kv.Key,kv.Key=="negative_length"?"b":"sprite",out si);reports.Add(new{name=kv.Key,accepted=accepted,width=si.Width,offset=si.Offset,length=si.Length});}
UnityEngine.Object.DestroyImmediate(cfg);return reports;
```

### 生命周期启动：必须先确认 Application.isPlaying

```csharp
var cp=new System.CodeDom.Compiler.CompilerParameters();cp.GenerateInMemory=true;cp.CompilerOptions="/nostdlib";cp.ReferencedAssemblies.Add(typeof(object).Assembly.Location);
foreach(var a in AppDomain.CurrentDomain.GetAssemblies().Where(a=>a.GetName().Name=="System"||a.GetName().Name=="System.Core"||a.GetName().Name=="netstandard"))cp.ReferencedAssemblies.Add(a.Location);
cp.ReferencedAssemblies.Add(typeof(CK.DynamicAtlas.Runtime.Testing.IStreamingSource).Assembly.Location);
var cr=new Microsoft.CSharp.CSharpCodeProvider().CompileAssemblyFromSource(cp,"public class Owner17Gate : CK.DynamicAtlas.Runtime.Testing.IStreamingSource {public System.Threading.ManualResetEventSlim Entered=new System.Threading.ManualResetEventSlim(false);public System.Threading.ManualResetEventSlim Gate=new System.Threading.ManualResetEventSlim(false);public System.IO.Stream Open(string p){Entered.Set();Gate.Wait(10000);return new System.IO.MemoryStream(new byte[16]);}public long GetLength(string p){return 16;}public bool Exists(string p){return true;}}");
if(cr.Errors.HasErrors)return cr.Errors.Cast<System.CodeDom.Compiler.CompilerError>().Select(e=>e.ToString()).ToArray();
var cfg=ScriptableObject.CreateInstance<CK.DynamicAtlas.Runtime.DynamicAtlasConfig>();cfg.useLZ4Compression=false;cfg.padding=0;
var states=new System.Collections.Generic.List<object>();var reports=new System.Collections.Generic.List<object>();
foreach(var t in new[]{typeof(CK.DynamicAtlas.Runtime.AsyncPaddedStreamer),typeof(CK.DynamicAtlas.Runtime.ResidentBytesStreamer)}){
var helper=Activator.CreateInstance(cr.CompiledAssembly.GetType("Owner17Gate"));var go=new GameObject("Owner17Gate");var s=go.AddComponent(t);t.GetProperty("Source").SetValue(s,helper);t.GetMethod("Init").Invoke(s,new object[]{cfg});
var requests=new System.Collections.Generic.List<CK.DynamicAtlas.Runtime.AsyncPaddedStreamer.IORequest>{new CK.DynamicAtlas.Runtime.AsyncPaddedStreamer.IORequest{Id=1,FilePath="owner17",CompressedSize=16,Width=4,Height=4,TotalFileSize=16}};
if(s is CK.DynamicAtlas.Runtime.AsyncPaddedStreamer)((CK.DynamicAtlas.Runtime.AsyncPaddedStreamer)s).ProcessBatch(requests,()=>{});else ((CK.DynamicAtlas.Runtime.ResidentBytesStreamer)s).ProcessBatch(requests,null,()=>{});
var entered=(System.Threading.ManualResetEventSlim)helper.GetType().GetField("Entered").GetValue(helper);var gate=(System.Threading.ManualResetEventSlim)helper.GetType().GetField("Gate").GetValue(helper);
bool started=entered.Wait(2000);System.Threading.Tasks.Task.Run(()=>{System.Threading.Thread.Sleep(250);gate.Set();});
var watch=System.Diagnostics.Stopwatch.StartNew();UnityEngine.Object.DestroyImmediate(go);watch.Stop();states.Add(s);reports.Add(new{stream=t.Name,entered=started,destroyMs=watch.ElapsedMilliseconds});}
AppDomain.CurrentDomain.SetData("Owner17.gateStreams",states);AppDomain.CurrentDomain.SetData("Owner17.gateCfg",cfg);return reports;
```

### 生命周期读取结果并释放探针资源

```csharp
var states=(System.Collections.Generic.List<object>)AppDomain.CurrentDomain.GetData("Owner17.gateStreams");var reports=new System.Collections.Generic.List<object>();var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
foreach(var s in states){var t=s.GetType();var q=t.GetField("_resultQueue",flags).GetValue(s);var arrays=new System.Collections.Generic.List<Unity.Collections.NativeArray<byte>>();foreach(var item in (System.Collections.IEnumerable)q){arrays.Add((Unity.Collections.NativeArray<byte>)item.GetType().GetField("Data").GetValue(item));}
var cf=t.GetField("_memoryCache",flags);var cache=cf==null?null:cf.GetValue(s);reports.Add(new{stream=t.Name,destroyed=(UnityEngine.Object)s==null,running=t.GetField("_isRunning",flags).GetValue(s),results=arrays.Count,nativeArrays=arrays.Count(a=>a.IsCreated),cacheEntries=cache==null?0:(int)cache.GetType().GetProperty("Count").GetValue(cache)});
if(t==typeof(CK.DynamicAtlas.Runtime.AsyncPaddedStreamer))t.GetMethod("DrainAndDisposeResults",flags).Invoke(s,null);else{t.GetMethod("DrainResultQueue",flags).Invoke(s,new object[]{true});cache.GetType().GetMethod("Clear").Invoke(cache,null);}}
UnityEngine.Object.DestroyImmediate((UnityEngine.Object)AppDomain.CurrentDomain.GetData("Owner17.gateCfg"));AppDomain.CurrentDomain.SetData("Owner17.gateStreams",null);AppDomain.CurrentDomain.SetData("Owner17.gateCfg",null);return reports;
```

生命周期探针先在 EditMode 试运行过，但发现该条件下 OnDestroy 未触发（_isRunning仍为true），因此该次结果已排除，不能用它指控销毁实现。其产生的数组已手动Dispose，随后进入真实PlayMode重新运行并核验 _isRunning=false；正文只采用真实PlayMode结果。真实PlayMode的Async队列为空，Resident残留1个不含NativeArray的错误结果和1个缓存项；并未声称本次捕获到Resident成功Enqueue竞态下的Native泄漏，该竞态是代码交错分析。

### 独立临时宿主驱动

```csharp
using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
[InitializeOnLoad]
public static class OwnerAcceptance {
 static double start;
 static OwnerAcceptance() { if(SessionState.GetBool("Owner17.running",false)) Watch(); }
 public static void SetupWithMatchingFormat() {
  foreach(var guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/QuickStart/AtlasSrc"})) {
   var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
   importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name="Standalone",overridden=true,format=TextureImporterFormat.DXT5,textureCompression=TextureImporterCompression.Compressed}); importer.SaveAndReimport();
  }
  Setup();
 }
 public static void Build() {
  CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default.enableBuildPreprocess=true;
  CK.DynamicAtlas.Editor.DynamicAtlasEditorConfig.Default.atlasSourceDirectoryOverride="Assets/QuickStart/AtlasSrc";
  CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default.compressionOutputDirectory="QuickStartAtlas";
  CK.DynamicAtlas.Runtime.DynamicAtlasConfig.Default.atlasBaseDirectory="QuickStartAtlas";
  var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/OwnerScene.unity"},locationPathName="Player/Owner.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
  File.WriteAllText("OwnerBuild-result.txt",result.summary.result+" errors="+result.summary.totalErrors);
 }
 public static void Setup() {
  File.WriteAllText("OwnerAcceptance-start.txt", "Clean host compiled; no UnitySkills.\n");
  CK.DynamicAtlas.Samples.QuickStart.EditorTools.QuickStartDataGenerator.Generate();
  if(CK.DynamicAtlas.Editor.AtlasDataCompression.LastError!=null) { File.WriteAllText("OwnerAcceptance-result.txt","GENERATE FAIL: "+CK.DynamicAtlas.Editor.AtlasDataCompression.LastError);EditorApplication.Exit(3);return; }
  var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
  new GameObject("OwnerQuickStart").AddComponent<CK.DynamicAtlas.Samples.QuickStart.QuickStartDemo>();
  EditorSceneManager.SaveScene(scene,"Assets/OwnerScene.unity"); AssetDatabase.SaveAssets();
  SessionState.SetBool("Owner17.running",true); Watch(); EditorApplication.isPlaying=true;
 }
 static void Watch(){start=EditorApplication.timeSinceStartup; Application.logMessageReceived-=OnLog;Application.logMessageReceived+=OnLog;EditorApplication.update-=Tick;EditorApplication.update+=Tick;}
 static void OnLog(string message,string stack,LogType type){
  File.AppendAllText("OwnerAcceptance-events.txt",type+": "+message+"\n");
  if(message.Contains("[QuickStart]")&&(message.Contains("PASS：")||message.Contains("FAIL："))){SessionState.SetBool("Owner17.running",false);File.WriteAllText("OwnerAcceptance-result.txt",message);EditorApplication.delayCall+=()=>EditorApplication.Exit(message.Contains("FAIL")?2:0);}
 }
 static void Tick(){if(EditorApplication.timeSinceStartup-start>90){SessionState.SetBool("Owner17.running",false);File.WriteAllText("OwnerAcceptance-result.txt","TIMEOUT");EditorApplication.Exit(4);}}
}


```

调用顺序：Unity.exe -batchmode -projectPath <临时宿主> -buildTarget Win64 -executeMethod OwnerAcceptance.Setup；默认生成失败退出后，执行 SetupWithMatchingFormat；最后以 -quit -executeMethod OwnerAcceptance.Build 构建。临时 manifest 只显式声明 com.ck.dynamicatlas=file:D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas，由UPM解析其依赖。

## 清理和限制

探针对象、NativeArray和临时缓存已清理；主工程恢复到原先未保存但干净的默认场景（Main Camera/Directional Light），非Play、非编译。验收启动的临时Editor进程均结束，Player日志取证后已停止。未改主工程功能代码或配置。测试工具改写的 EditorSettings 已按验收开始时的字节备份恢复，SHA-256 与HEAD LFS对象一致：`2f0a0db4bdf4c1f3b55a4617d5d16b3a8462926e706c3bca2655d293863615f4`。Git默认LFS过滤器在受限环境尝试写.git/lfs/tmp时报权限错误；已通过字节哈希与禁用过滤器的只读diff确认无功能文件改动，不将该工具权限错误当作代码缺陷。

未运行Android APK/真机、未做公网Git安装、未进行性能签字或全量Demo视觉回归。Android版本指针及unsafe边界问题为源代码分析；没有执行可能越界访问的原生内存探针。

