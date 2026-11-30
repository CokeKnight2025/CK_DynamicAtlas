# Evidence from the second Contractor Owner acceptance review

September 17, 2026. HEAD `bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55`, package 0.2.0, Unity 2022.3.62f3.

The main Windows Editor targeted Android. A separate temporary Windows host used a local file: dependency and only the current Quick Start sample. The review driver lived in that host. UnitySkills, URP and Full Demo were absent. Public Git installation was outside this run.

> Workstation-specific directory prefixes in the captured output are shown as `<TEMP>` and `<REPO>`.

## Raw test results

### EditMode: package Editor and Runtime test assemblies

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

### PlayMode: package PlayMode assembly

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

### Commit failure leaves a dangling pointer

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "root": "<TEMP>\\CKOwnerSept17-a31b2b3223a548cbbb4933b4d944aba7",
      "error": "Sharing violation on path <TEMP>\\CKOwnerSept17-a31b2b3223a548cbbb4933b4d944aba7\\AtlasManifest.txt",
      "pointer": "new",
      "newVersionExists": false,
      "oldVersionExists": true,
      "resolved": "<TEMP>\\CKOwnerSept17-a31b2b3223a548cbbb4933b4d944aba7",
      "userNoteExists": true
    },
    "compiler": "codedom"
  }
}
```

### Cached manifest used with a newer generation of data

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
          "path": "<TEMP>/CKOwnerVersion17-ac76e9bf521a46b8903eaa7aac40d49d/.versions/b/atlas",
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

### Invalid manifest input matrix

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

### Official Sample import state and service detection

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "name": "Quick Start",
        "path": "<REPO>\\Assets\\Samples\\CK Dynamic Atlas\\0.2.0\\Quick Start",
        "imported": false,
        "serviceScene": "unsupported",
        "script": "DynamicAtlasDemo"
      },
      {
        "name": "Dynamic Atlas Demo",
        "path": "<REPO>\\Assets\\Samples\\CK Dynamic Atlas\\0.2.0\\Dynamic Atlas Demo",
        "imported": true,
        "serviceScene": null,
        "script": "DynamicAtlasDemo"
      },
      {
        "name": "Packer Benchmark",
        "path": "<REPO>\\Assets\\Samples\\CK Dynamic Atlas\\0.2.0\\Packer Benchmark",
        "imported": false,
        "serviceScene": null,
        "script": "PackerBenchmark"
      }
    ],
    "compiler": "codedom"
  }
}
```

### Invalid LZ4 data: both streamers report failure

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

### Four invalid configurations from the previous review: each rejected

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

### Controlled destruction during IO in PlayMode: start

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

### Controlled destruction during IO in PlayMode: results and cleanup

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

### Main project scene state at completion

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

## Independent temporary host and Windows Player

```json
{
  "host": "<TEMP>/CKOwnerAcceptance17-b6956b4341bb4c0ab638873b422bbd76",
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

Excerpt from the actual Player log. The same DXT5 prerequisite used in the Editor applied here.

```text
Mono config path = '<TEMP>/CKOwnerAcceptance17-b6956b4341bb4c0ab638873b422bbd76/Player/MonoBleedingEdge/etc'
Input System module state changed to: Initialized.
[PhysX] Initialized MultithreadedTaskDispatcher with 28 workers.
Initialize engine version: 2022.3.62f3 (96770f904ca7)
[Subsystems] Discovering subsystems at path <TEMP>/CKOwnerAcceptance17-b6956b4341bb4c0ab638873b422bbd76/Player/Owner_Data/UnitySubsystems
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

The default path failed first. The generator forced BC7, while the clean host's DynamicAtlasConfig defaulted to DXT5 on Standalone. Only in the temporary host, the reviewer changed the generated PNGs' Standalone importer override to DXT5 and reran the original generator and demo. Sample source stayed intact. This diagnostic prerequisite allowed investigation of the next failures.

After that adjustment, both Editor and Windows Player loaded 15/15. Checks 1–3 passed and check 4 failed. Windows BuildPipeline reported Succeeded, errors=0 and CLI exit code 0. The actual Player used Direct3D11 on an NVIDIA GPU and read the version-directory data. No reference-pixel comparison was performed. The Windows build contained both .current and .versions. The Android path finding therefore cannot be generalized to hidden files on every platform.

The independent host used a unique per-run directory under the operating system's temporary folder.
Logs included owner-editor-retry.log (default generation), owner-quickstart-compatible.log (Editor with matching format), owner-build.log (Windows build) and owner-player.log (running Player). Key results are reproduced here. The initial sandboxed process could not connect to the existing license service. It was stopped and rerun with local service access. The reviewer made no license installation or purchase.

## Repeatable probes

Except for lifecycle probes requiring actual PlayMode, these method bodies ran in EditMode via Unity MCP execute_code. File-lock tests operated only on newly created unique temporary directories.

### Version commit failure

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

### Cached data and files from different generations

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

### Manifest parser input matrix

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

### Lifecycle setup: first confirm Application.isPlaying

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

### Read lifecycle results and release probe resources

```csharp
var states=(System.Collections.Generic.List<object>)AppDomain.CurrentDomain.GetData("Owner17.gateStreams");var reports=new System.Collections.Generic.List<object>();var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
foreach(var s in states){var t=s.GetType();var q=t.GetField("_resultQueue",flags).GetValue(s);var arrays=new System.Collections.Generic.List<Unity.Collections.NativeArray<byte>>();foreach(var item in (System.Collections.IEnumerable)q){arrays.Add((Unity.Collections.NativeArray<byte>)item.GetType().GetField("Data").GetValue(item));}
var cf=t.GetField("_memoryCache",flags);var cache=cf==null?null:cf.GetValue(s);reports.Add(new{stream=t.Name,destroyed=(UnityEngine.Object)s==null,running=t.GetField("_isRunning",flags).GetValue(s),results=arrays.Count,nativeArrays=arrays.Count(a=>a.IsCreated),cacheEntries=cache==null?0:(int)cache.GetType().GetProperty("Count").GetValue(cache)});
if(t==typeof(CK.DynamicAtlas.Runtime.AsyncPaddedStreamer))t.GetMethod("DrainAndDisposeResults",flags).Invoke(s,null);else{t.GetMethod("DrainResultQueue",flags).Invoke(s,new object[]{true});cache.GetType().GetMethod("Clear").Invoke(cache,null);}}
UnityEngine.Object.DestroyImmediate((UnityEngine.Object)AppDomain.CurrentDomain.GetData("Owner17.gateCfg"));AppDomain.CurrentDomain.SetData("Owner17.gateStreams",null);AppDomain.CurrentDomain.SetData("Owner17.gateCfg",null);return reports;
```

An exploratory EditMode run was excluded because OnDestroy did not run and _isRunning remained true. The reviewer disposed its arrays manually and repeated the probe in actual PlayMode with _isRunning=false. The Async queue was empty. Resident retained one error result without a NativeArray and one cache entry. A successful late Resident enqueue causing a native leak is a possible interleaving identified in code review. This run did not observe that leak.

### Independent temporary host driver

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

Run Unity.exe with -batchmode -projectPath <temporary-host> -buildTarget Win64 -executeMethod OwnerAcceptance.Setup. After the default generator fails, run SetupWithMatchingFormat, then build using -quit -executeMethod OwnerAcceptance.Build. The temporary manifest declared only com.ck.dynamicatlas through a file: URL pointing at the local package. UPM resolved its dependencies.

## Cleanup and limitations

The reviewer cleaned up probe objects, NativeArrays and temporary caches. The main project returned to its original clean, unsaved default scene with Main Camera and Directional Light, outside Play mode or compilation. Temporary Editors exited, and the Player was stopped after collecting its log. Project functionality and configuration were preserved. EditorSettings was restored from the initial byte backup and matched the HEAD LFS object (SHA-256 `2f0a0db4bdf4c1f3b55a4617d5d16b3a8462926e706c3bca2655d293863615f4`). The default Git LFS filter lacked permission to write .git/lfs/tmp. A byte hash and a read-only diff with filters disabled confirmed the working files. The permission error belonged to the review environment.

The review did not run an Android APK on hardware, perform a public Git installation, sign off on performance or perform a full visual regression of the demo. Android pointer handling and unsafe bounds were assessed from source. No native out-of-bounds probe was executed.
