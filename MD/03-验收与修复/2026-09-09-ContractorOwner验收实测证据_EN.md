# Contractor Owner acceptance evidence

September 9, 2026. Commit `1220baa3968b3ce4f409d2e49e932af9d182aa84`, Unity 2022.3.62f3, Windows Editor with Android as the active build target. The reviewer ran each check independently.

Tests and in-memory probes ran through Unity MCP. Project scripts, asmdefs and configuration assets were untouched. File commit probes used a unique temporary directory. The reviewer disposed late NativeArrays, removed probe objects and configurations, and restored EditorSettings to its HEAD LFS bytes (SHA-256 `2f0a0db4bdf4c1f3b55a4617d5d16b3a8462926e706c3bca2655d293863615f4`). The Console retained existing messages. Errors concerning corrupt inputs were expected.

> Workstation-specific directory prefixes in the captured output are shown as `<TEMP>` and `<REPO>`.

## Independent EditMode run (the two package assemblies)

```json
{
  "result": {
    "success": true,
    "message": "Test job status retrieved.",
    "error": null,
    "data": {
      "job_id": "ff7c0688d6694e82b3210d312d54b00f",
      "status": "succeeded",
      "mode": "EditMode",
      "started_unix_ms": 1788916641282,
      "finished_unix_ms": 1788916648851,
      "last_update_unix_ms": 1788916648851,
      "progress": {
        "completed": 41,
        "total": 41,
        "current_test_full_name": null,
        "current_test_started_unix_ms": 1788916648616,
        "last_finished_test_full_name": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Free_RestoresUsageToZero",
        "last_finished_unix_ms": 1788916648617,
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
          "total": 41,
          "passed": 41,
          "failed": 0,
          "skipped": 0,
          "durationSeconds": 2.8216322,
          "resultState": "Passed"
        },
        "results": [
          {
            "name": "Fixtures_GenerateManifest_CorrectCountAndUnique",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.Fixtures_GenerateManifest_CorrectCountAndUnique",
            "state": "Passed",
            "durationSeconds": 0.0127486,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Fixtures_GenerateSizes_IsDeterministic",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.Fixtures_GenerateSizes_IsDeterministic",
            "state": "Passed",
            "durationSeconds": 0.0013003,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Fixtures_GenerateTextureBytes_CorrectLength",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.Fixtures_GenerateTextureBytes_CorrectLength",
            "state": "Passed",
            "durationSeconds": 0.0002284,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "RectPacker_AllocateBatch_CountsAndPositionsValid",
            "fullName": "CK.DynamicAtlas.Tests.Editor.EditModeSmokeTests.RectPacker_AllocateBatch_CountsAndPositionsValid",
            "state": "Passed",
            "durationSeconds": 0.041195,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "AsyncPaddedStreamer_DefaultSource_IsDefaultStreamingSource",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.AsyncPaddedStreamer_DefaultSource_IsDefaultStreamingSource",
            "state": "Passed",
            "durationSeconds": 0.0015927,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "ResidentBytesStreamer_DefaultClock_IsSystemAtlasClock",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.ResidentBytesStreamer_DefaultClock_IsSystemAtlasClock",
            "state": "Passed",
            "durationSeconds": 0.0012943,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "ResidentBytesStreamer_DefaultSource_IsDefaultStreamingSource",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.ResidentBytesStreamer_DefaultSource_IsDefaultStreamingSource",
            "state": "Passed",
            "durationSeconds": 0.0004136,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "SystemAtlasClock_GetTimestamp_IsMonotonic",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.SystemAtlasClock_GetTimestamp_IsMonotonic",
            "state": "Passed",
            "durationSeconds": 0.0003428,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "SystemAtlasClock_TicksFromSeconds_MatchesStopwatchFrequency",
            "fullName": "CK.DynamicAtlas.Tests.Editor.InjectionSmokeTests.SystemAtlasClock_TicksFromSeconds_MatchesStopwatchFrequency",
            "state": "Passed",
            "durationSeconds": 0.0003773,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R01_Cache_NotEvicted_BeforeAutoReleaseSeconds",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R01_CacheTimeoutReproTests.R01_Cache_NotEvicted_BeforeAutoReleaseSeconds",
            "state": "Passed",
            "durationSeconds": 0.0028043,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R01_ReleaseTicks_IsInitialized_AfterInit",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R01_CacheTimeoutReproTests.R01_ReleaseTicks_IsInitialized_AfterInit",
            "state": "Passed",
            "durationSeconds": 0.0004983,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R02_AtlasBaseDirectory_UsesInjectedConfig_NotDefault",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R02_NonDefaultConfigReproTests.R02_AtlasBaseDirectory_UsesInjectedConfig_NotDefault",
            "state": "Passed",
            "durationSeconds": 0.0329456,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R02_ResidentThreshold_UsesInjectedConfig_NotDefault",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R02_NonDefaultConfigReproTests.R02_ResidentThreshold_UsesInjectedConfig_NotDefault",
            "state": "Passed",
            "durationSeconds": 0.0080809,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R03_Destroy_WithoutInit_DoesNotThrow",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R03_DestroyCleanupTests.R03_Destroy_WithoutInit_DoesNotThrow",
            "state": "Passed",
            "durationSeconds": 0.0012406,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R03_FreeAll_AfterInit_ReleasesPooledContainers",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R03_DestroyCleanupTests.R03_FreeAll_AfterInit_ReleasesPooledContainers",
            "state": "Passed",
            "durationSeconds": 0.0098191,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R03_DestroyCleanupTests.R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked",
            "state": "Passed",
            "durationSeconds": 0.2859093,
            "message": "R-03：销毁后未派发结果应被 Dispose，后台 IO 线程应退出",
            "stackTrace": "at CK.DynamicAtlas.Tests.Editor.R03_DestroyCleanupTests+<R03_LateIoResult_AfterDestroy_IsDisposed_NotLeaked>d__2.MoveNext () [0x001ae] in .\\Packages\\com.ck.dynamicatlas\\Tests\\Editor\\R03_DestroyCleanupTests.cs:126\r\nat UnityEngine.TestTools.TestEnumerator+<Execute>d__7.MoveNext () [0x0004e] in .\\Library\\PackageCache\\com.unity.test-framework@1.4.6\\UnityEngine.TestRunner\\NUnitExtensions\\Attributes\\TestEnumerator.cs:44\r\n",
            "output": ""
          },
          {
            "name": "R04_OutOfRangeRead_IsRejected_NotTreatedAsValidPixels",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R04_CorruptedStreamReproTests.R04_OutOfRangeRead_IsRejected_NotTreatedAsValidPixels",
            "state": "Passed",
            "durationSeconds": 0.0385633,
            "message": null,
            "stackTrace": null,
            "output": "Batch Complete! Total Time: 21.22 ms, Main Thread Time: 0.64 ms\r\n"
          },
          {
            "name": "R04_ShortRead_IsRejected_NotPaddedWithGarbage",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R04_CorruptedStreamReproTests.R04_ShortRead_IsRejected_NotPaddedWithGarbage",
            "state": "Passed",
            "durationSeconds": 0.028724,
            "message": null,
            "stackTrace": null,
            "output": "Batch Complete! Total Time: 12.79 ms, Main Thread Time: 0.15 ms\r\n"
          },
          {
            "name": "R05_CancelledTask_PackResultIsFreed_NotLeaked",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R05_CancelBeforePackReproTests.R05_CancelledTask_PackResultIsFreed_NotLeaked",
            "state": "Passed",
            "durationSeconds": 0.3072719,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R07_Free_ContrastWith_RectPacker_WhichRejectsStaleHandle",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R07_InvalidHandleFreeReproTests.R07_Free_ContrastWith_RectPacker_WhichRejectsStaleHandle",
            "state": "Passed",
            "durationSeconds": 0.0011967,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R07_Free_OutOfRangeIndex_DoesNotCorruptState",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R07_InvalidHandleFreeReproTests.R07_Free_OutOfRangeIndex_DoesNotCorruptState",
            "state": "Passed",
            "durationSeconds": 0.0032949,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R07_Free_StaleGenerationHandle_IsRejected",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R07_InvalidHandleFreeReproTests.R07_Free_StaleGenerationHandle_IsRejected",
            "state": "Passed",
            "durationSeconds": 0.0007626,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_AtlasManager_Init_RejectsInvalidConfig",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_AtlasManager_Init_RejectsInvalidConfig",
            "state": "Passed",
            "durationSeconds": 0.0027067,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_AtlasSize_NotPowerOfTwo_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_AtlasSize_NotPowerOfTwo_Fails",
            "state": "Passed",
            "durationSeconds": 0.0004654,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_AtlasSize_ZeroOrNegative_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_AtlasSize_ZeroOrNegative_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002401,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_MaxBatchCount_NonPositive_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_MaxBatchCount_NonPositive_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002494,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_Padding_NotMultipleOfFour_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_Padding_NotMultipleOfFour_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002681,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_SupportedTextureFormats_Pass",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_SupportedTextureFormats_Pass",
            "state": "Passed",
            "durationSeconds": 0.0004022,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_UnsupportedTextureFormat_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_UnsupportedTextureFormat_Fails",
            "state": "Passed",
            "durationSeconds": 0.000271,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_ValidConfig_Passes",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_ValidConfig_Passes",
            "state": "Passed",
            "durationSeconds": 0.000182,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "R08_Watermark_Inverted_Fails",
            "fullName": "CK.DynamicAtlas.Tests.Editor.R08_ConfigValidationTests.R08_Watermark_Inverted_Fails",
            "state": "Passed",
            "durationSeconds": 0.0002501,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsDoNotOverlap",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_AllocationsDoNotOverlap",
            "state": "Passed",
            "durationSeconds": 0.0090678,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsStayInBounds",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_AllocationsStayInBounds",
            "state": "Passed",
            "durationSeconds": 0.0010216,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_OversizedRequestIsRejected",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_OversizedRequestIsRejected",
            "state": "Passed",
            "durationSeconds": 0.0002693,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_UsedAreaMatchesSumOfAllocated",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Allocate_UsedAreaMatchesSumOfAllocated",
            "state": "Passed",
            "durationSeconds": 0.0003685,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Free_RestoresUsageToZero",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.GuillotierePackerContractTests.Free_RestoresUsageToZero",
            "state": "Passed",
            "durationSeconds": 0.0006438,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsDoNotOverlap",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_AllocationsDoNotOverlap",
            "state": "Passed",
            "durationSeconds": 0.0179124,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_AllocationsStayInBounds",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_AllocationsStayInBounds",
            "state": "Passed",
            "durationSeconds": 0.0033065,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_OversizedRequestIsRejected",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_OversizedRequestIsRejected",
            "state": "Passed",
            "durationSeconds": 0.000429,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Allocate_UsedAreaMatchesSumOfAllocated",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Allocate_UsedAreaMatchesSumOfAllocated",
            "state": "Passed",
            "durationSeconds": 0.0011122,
            "message": null,
            "stackTrace": null,
            "output": ""
          },
          {
            "name": "Free_RestoresUsageToZero",
            "fullName": "CK.DynamicAtlas.Tests.Runtime.RectPackerContractTests.Free_RestoresUsageToZero",
            "state": "Passed",
            "durationSeconds": 0.0009418,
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

## Independent PlayMode run (same assemblies)

```json
{
  "result": {
    "success": true,
    "message": "Test job status retrieved.",
    "error": null,
    "data": {
      "job_id": "8bce477dded049f8a0cba3b022eb7bf4",
      "status": "succeeded",
      "mode": "PlayMode",
      "started_unix_ms": 1788916698817,
      "finished_unix_ms": 1788916703553,
      "last_update_unix_ms": 1788916703553,
      "progress": {
        "completed": 1,
        "total": 0,
        "current_test_full_name": null,
        "current_test_started_unix_ms": 1788916703538,
        "last_finished_test_full_name": "CK_DynamicAtlas",
        "last_finished_unix_ms": 1788916703538,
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
          "total": 0,
          "passed": 0,
          "failed": 0,
          "skipped": 0,
          "durationSeconds": 0.0002728,
          "resultState": "Passed"
        },
        "results": [
          {
            "name": "CK_DynamicAtlas",
            "fullName": "CK_DynamicAtlas",
            "state": "Passed",
            "durationSeconds": 0.0002728,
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

## Blocked IO at destruction: start

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "started": true,
      "destroyed": true
    },
    "compiler": "codedom"
  }
}
```

## Late result after destruction: observe and release probe memory

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "destroyed": true,
      "queuedResults": 1,
      "nativeArrays": 1,
      "nativeBytes": 4096
    },
    "compiler": "codedom"
  }
}
```

## Commit failure and deletion of files outside the output set

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "root": "<TEMP>\\CKOwnerAudit-53422bbbf7f0491ea78027d570d618bf",
      "partialCommitError": "Sharing violation on path <TEMP>\\CKOwnerAudit-53422bbbf7f0491ea78027d570d618bf\\output\\b.txt",
      "afterFailedCommit": [
        {
          "file": "a.txt",
          "value": "NEW"
        },
        {
          "file": "b.txt",
          "value": "OLD"
        }
      ],
      "unrelatedTxtExists": false
    },
    "compiler": "codedom"
  }
}
```

## Corrupt LZ4

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "directDecodeResult": -1,
      "streamerResults": [
        {
          "containerSize": 4,
          "created": true,
          "bytes": 16
        }
      ]
    },
    "compiler": "codedom"
  }
}
```

## Incompatible manifest header

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "directory": "<TEMP>\\CKOwnerHeader-fc1789d4b03e458294e97a64fe2d63d4",
      "configuredFormat": "ASTC_4x4",
      "configuredPadding": 0,
      "manifestFormat": 4,
      "manifestPadding": 8,
      "accepted": true,
      "length": 16
    },
    "compiler": "codedom"
  }
}
```

## Official Package Manager sample import path

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": [
      {
        "name": "Dynamic Atlas Demo",
        "officialImportPath": "<REPO>\\Assets\\Samples\\CK Dynamic Atlas\\0.1.0\\Dynamic Atlas Demo",
        "isImported": false,
        "serviceRecognizable": false
      },
      {
        "name": "Packer Benchmark",
        "officialImportPath": "<REPO>\\Assets\\Samples\\CK Dynamic Atlas\\0.1.0\\Packer Benchmark",
        "isImported": false,
        "serviceRecognizable": false
      }
    ],
    "compiler": "codedom"
  }
}
```

## Actual queue state in the original R-05 test

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "pendingBeforeAssertion": 1,
      "usageBeforeAssertion": 0,
      "testFinishedWithoutAssertionFailure": true,
      "editorSettingRestored": true
    },
    "compiler": "codedom"
  }
}
```

## Invalid configuration accepted

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "accepted": true,
      "error": null,
      "atlasSize": 2,
      "minContainerSize": 3,
      "maxConcurrentLoadTasks": 0,
      "lowWatermark": "NaN"
    },
    "compiler": "codedom"
  }
}
```

## UnitySkills self-check on port 8099

```json
{
  "chunk_id": "93ef27",
  "wall_time_seconds": 0.3659058,
  "exit_code": 0,
  "original_token_count": 256,
  "output": "{\r\n  \"status\": \"success\",\r\n  \"result\": {\r\n    \"success\": true,\r\n    \"packageInstalled\": true,\r\n    \"package\": {\r\n      \"name\": \"com.ck.dynamicatlas\",\r\n      \"version\": \"0.1.0\",\r\n      \"source\": \"Embedded\",\r\n      \"resolvedPath\": \"<REPO>/Packages/com.ck.dynamicatlas\"\r\n    },\r\n    \"assemblies\": {\r\n      \"CK.DynamicAtlas.Runtime\": true,\r\n      \"CK.DynamicAtlas.Editor\": true,\r\n      \"CK.RuntimePacker\": true,\r\n      \"CK.Helper.Runtime\": true,\r\n      \"CK.SAS.Runtime\": true,\r\n      \"CK.DynamicAtlas.Demo\": false,\r\n      \"CK.RuntimePacker.Benchmark\": false\r\n    },\r\n    \"streamingDataReady\": true,\r\n    \"manifestPath\": \"<REPO>/Assets/StreamingAssets\\\\AtlasManifest.txt\",\r\n    \"manifestFound\": true,\r\n    \"sasDataFileCount\": 150,\r\n    \"samplesImported\": {\r\n      \"dynamicAtlasDemo\": false,\r\n      \"packerBenchmark\": false\r\n    },\r\n    \"ready\": true,\r\n    \"message\": \"包已就绪（com.ck.dynamicatlas@0.1.0，Embedded）：核心程序集与图集流式数据齐备。\"\r\n  }\r\n}\r\n"
}
```

## Final Editor state

```json
{
  "success": true,
  "message": "Code executed successfully.",
  "data": {
    "result": {
      "scenePath": "",
      "dirty": false,
      "rootObjects": [
        "Main Camera",
        "Directional Light"
      ],
      "playing": false,
      "compiling": false,
      "enterPlayModeOptionsEnabled": false,
      "auditObjects": []
    },
    "compiler": "codedom"
  }
}
```

## Expected error logs

```json
{
  "success": true,
  "message": "Retrieved 4 log entries.",
  "data": [
    {
      "type": "Error",
      "message": "[AsyncPaddedStreamer] IO Error on file fake_atlas: System.IO.InvalidDataException: [AsyncPaddedStreamer] Out-of-range read for fake_atlas: offset 8 + length 16 > source length 16",
      "file": "./Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs",
      "line": 272,
      "stackTrace": null
    },
    {
      "type": "Error",
      "message": "[AsyncPaddedStreamer] IO Error on file fake_atlas: System.IO.InvalidDataException: [AsyncPaddedStreamer] Short read for fake_atlas: expected 32 bytes, got 16",
      "file": "./Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs",
      "line": 272,
      "stackTrace": null
    },
    {
      "type": "Error",
      "message": "[AtlasDataLoader] 图集 mismatch 纹理格式不匹配：清单=RGBA32，配置=ASTC_4x4。请用当前配置重新生成图集数据。",
      "file": "./Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs",
      "line": 87,
      "stackTrace": null
    },
    {
      "type": "Error",
      "message": "[AtlasDataLoader] 图集 mismatch padding 不匹配：清单=8，配置=0。请用当前配置重新生成图集数据。",
      "file": "./Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs",
      "line": 93,
      "stackTrace": null
    }
  ]
}
```

## Reproduction probe source

The following C# method bodies ran in EditMode via `execute_code(action="execute")` using a disposable empty scene. Start and observe background probes in separate calls and retain cleanup. Use temporary files for locking and cleanup checks.

### R-03 setup (in-memory blocking stream)

```csharp
var cp=new System.CodeDom.Compiler.CompilerParameters(); cp.GenerateInMemory=true; cp.CompilerOptions="/nostdlib";
cp.ReferencedAssemblies.Add(typeof(object).Assembly.Location);
foreach(var a in AppDomain.CurrentDomain.GetAssemblies().Where(a=>a.GetName().Name=="System"||a.GetName().Name=="System.Core"||a.GetName().Name=="netstandard")) cp.ReferencedAssemblies.Add(a.Location);
cp.ReferencedAssemblies.Add(typeof(CK.DynamicAtlas.Runtime.Testing.IStreamingSource).Assembly.Location);
var cr=new Microsoft.CSharp.CSharpCodeProvider().CompileAssemblyFromSource(cp,"public class OwnerBlockingSource : CK.DynamicAtlas.Runtime.Testing.IStreamingSource { public System.Threading.ManualResetEventSlim Entered = new System.Threading.ManualResetEventSlim(false); public System.Threading.ManualResetEventSlim Gate = new System.Threading.ManualResetEventSlim(false); public System.IO.Stream Open(string path) { Entered.Set(); Gate.Wait(10000); return new System.IO.MemoryStream(new byte[16]); } public long GetLength(string path){return 16;} public bool Exists(string path){return true;} }");
if(cr.Errors.HasErrors) return cr.Errors.Cast<System.CodeDom.Compiler.CompilerError>().Select(e=>e.ToString()).ToArray();
var helper=Activator.CreateInstance(cr.CompiledAssembly.GetType("OwnerBlockingSource"));
var go=new GameObject("OwnerAudit_LateResult");
var streamer=go.AddComponent<CK.DynamicAtlas.Runtime.AsyncPaddedStreamer>();
streamer.Source=(CK.DynamicAtlas.Runtime.Testing.IStreamingSource)helper;
var cfg=ScriptableObject.CreateInstance<CK.DynamicAtlas.Runtime.DynamicAtlasConfig>(); cfg.useLZ4Compression=false; cfg.padding=0;
streamer.Init(cfg);
streamer.ProcessBatch(new System.Collections.Generic.List<CK.DynamicAtlas.Runtime.AsyncPaddedStreamer.IORequest>{new CK.DynamicAtlas.Runtime.AsyncPaddedStreamer.IORequest{Id=1,FilePath="owner-fake",Offset=0,CompressedSize=16,Width=4,Height=4,TotalFileSize=16}},()=>{});
bool started=((System.Threading.ManualResetEventSlim)helper.GetType().GetField("Entered").GetValue(helper)).Wait(2000);
UnityEngine.Object.DestroyImmediate(go);
AppDomain.CurrentDomain.SetData("OwnerAudit.LateStreamer",streamer);
AppDomain.CurrentDomain.SetData("OwnerAudit.LateCfg",cfg);
((System.Threading.ManualResetEventSlim)helper.GetType().GetField("Gate").GetValue(helper)).Set();
return new {started=started,destroyed=streamer==null};
```

### R-03 observation and cleanup

```csharp
var streamer=(CK.DynamicAtlas.Runtime.AsyncPaddedStreamer)AppDomain.CurrentDomain.GetData("OwnerAudit.LateStreamer");
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
var q=(System.Collections.Concurrent.ConcurrentQueue<CK.DynamicAtlas.Runtime.AsyncPaddedStreamer.IOResult>)streamer.GetType().GetField("_resultQueue",flags).GetValue(streamer);
var items=q.ToArray(); var report=new {destroyed=streamer==null,queuedResults=q.Count,nativeArrays=items.Count(x=>x.Data.IsCreated),nativeBytes=items.Where(x=>x.Data.IsCreated).Sum(x=>x.Data.Length)};
streamer.GetType().GetMethod("DrainAndDisposeResults",flags).Invoke(streamer,null);
UnityEngine.Object.DestroyImmediate((UnityEngine.Object)AppDomain.CurrentDomain.GetData("OwnerAudit.LateCfg"));
AppDomain.CurrentDomain.SetData("OwnerAudit.LateStreamer",null); AppDomain.CurrentDomain.SetData("OwnerAudit.LateCfg",null);
return report;
```

### Build commit lock conflict and cleanup scope

```csharp
var root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"CKOwnerAudit-"+Guid.NewGuid().ToString("N")); System.IO.Directory.CreateDirectory(root);
var stage=System.IO.Path.Combine(root,"stage"); var output=System.IO.Path.Combine(root,"output"); System.IO.Directory.CreateDirectory(stage); System.IO.Directory.CreateDirectory(output);
System.IO.File.WriteAllText(System.IO.Path.Combine(stage,"a.txt"),"NEW"); System.IO.File.WriteAllText(System.IO.Path.Combine(stage,"b.txt"),"NEW");
var files=System.IO.Directory.GetFiles(stage); foreach(var f in files) System.IO.File.WriteAllText(System.IO.Path.Combine(output,System.IO.Path.GetFileName(f)),"OLD");
var method=typeof(CK.DynamicAtlas.Editor.AtlasDataCompression).GetMethod("CommitStagedOutput",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
string error=null; var locked=System.IO.Path.Combine(output,System.IO.Path.GetFileName(files[1]));
using(var handle=new System.IO.FileStream(locked,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.None)){try{method.Invoke(null,new object[]{stage,output});}catch(Exception e){error=e.InnerException==null?e.Message:e.InnerException.Message;}}
var values=files.Select(f=>new{file=System.IO.Path.GetFileName(f),value=System.IO.File.ReadAllText(System.IO.Path.Combine(output,System.IO.Path.GetFileName(f)))}).ToArray();
System.IO.File.WriteAllText(System.IO.Path.Combine(output,"user-notes.txt"),"unrelated owner data");
method.Invoke(null,new object[]{stage,output});
return new{root=root,partialCommitError=error,afterFailedCommit=values,unrelatedTxtExists=System.IO.File.Exists(System.IO.Path.Combine(output,"user-notes.txt"))};
```

### Incompatible manifest header

```csharp
var cfg=ScriptableObject.CreateInstance<CK.DynamicAtlas.Runtime.DynamicAtlasConfig>(); cfg.padding=0; cfg.useLZ4Compression=false;
var dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"CKOwnerHeader-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(dir);
cfg.atlasBaseDirectory=dir.Replace("\\","/");
System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"mismatch.txt"),"#v2,1,4,8,0\nsprite,4,4\n");
var loader=new CK.DynamicAtlas.Runtime.AtlasDataLoader(null,null,cfg); CK.DynamicAtlas.Runtime.AtlasDataLoader.SpriteInfo info;
bool accepted=loader.GetSpriteInfo("mismatch","sprite",out info);
var report=new{directory=dir,configuredFormat=cfg.GetPlatformTextureFormat().ToString(),configuredPadding=cfg.padding,manifestFormat=4,manifestPadding=8,accepted=accepted,length=info.Length};
UnityEngine.Object.DestroyImmediate(cfg); return report;
```

### Observe LZ4 results and clean up

```csharp
var s=(CK.DynamicAtlas.Runtime.AsyncPaddedStreamer)AppDomain.CurrentDomain.GetData("OwnerAudit.Corrupt");
var q=(System.Collections.Concurrent.ConcurrentQueue<CK.DynamicAtlas.Runtime.AsyncPaddedStreamer.IOResult>)s.GetType().GetField("_resultQueue",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s);
var results=q.ToArray().Select(x=>new {containerSize=x.ContainerSize,created=x.Data.IsCreated,bytes=x.Data.IsCreated?x.Data.Length:0}).ToArray();
var src=Enumerable.Repeat((byte)0xAB,16).ToArray();var dest=new byte[16];
var decode=K4os.Compression.LZ4.LZ4Codec.Decode(src,0,16,dest,0,16);
UnityEngine.Object.DestroyImmediate(s.gameObject);UnityEngine.Object.DestroyImmediate((UnityEngine.Object)AppDomain.CurrentDomain.GetData("OwnerAudit.CorruptCfg"));
AppDomain.CurrentDomain.SetData("OwnerAudit.Corrupt",null);AppDomain.CurrentDomain.SetData("OwnerAudit.CorruptCfg",null);return new{directDecodeResult=decode,streamerResults=results};
```

For the LZ4 observation, create AsyncPaddedStreamer with the package's FakeStreamingSource (16 bytes, declaredLength=16, Corrupt mode), useLZ4Compression=true, padding=0 and minContainerSize=4. Initialize, then ProcessBatch with Width=4, Height=4, CompressedSize=16 and TotalFileSize=16. Store the streamer and configuration under OwnerAudit.Corrupt and OwnerAudit.CorruptCfg in AppDomain before observation. Decode returned −1 for the same sixteen 0xAB bytes, yet the streamer's queued result reported ContainerSize=4 and Data.IsCreated=true.

For R-05, obtain the IEnumerator from R05_CancelledTask_PackResultIsFreed_NotLeaked(). Advance it through three yields in three separate Editor calls. Before the final MoveNext executes the assertion and finally block, read _pendingRequests.Count and GetActualUsagePercentage. The values were 1 and 0. The last MoveNext returned false normally. The probe preserved the original assertions and did not manually advance the underlying packing coroutine. This exposed the missing execution path.

The first UnitySkills self-check passed dryRun=true and received UNKNOWN_PARAM from schema validation. The read-only endpoint accepted the discovered empty argument object {}. This attempt made no business-state writes.
