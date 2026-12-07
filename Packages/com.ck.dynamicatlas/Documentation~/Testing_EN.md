# Testing CK Dynamic Atlas

The package includes NUnit regression suites introduced with the W-01 test baseline.

| Assembly | Location | Execution | Coverage |
| --- | --- | --- | --- |
| `CK.DynamicAtlas.Tests.Editor` | `Tests/Editor/` | EditMode | Smoke checks, configuration, manifests and regressions R-01, R-02, R-04, R-07 and R-08 |
| `CK.DynamicAtlas.Tests.Runtime` | `Tests/Runtime/` | Editor test environment | GuillotierePacker and RectPacker contracts, deterministic fixtures and test doubles |
| `CK.DynamicAtlas.Tests.PlayMode` | `Tests/PlayMode/` | PlayMode | Lifecycle regressions R-03, R-05 and CO-10 |

The assemblies use `defineConstraints = UNITY_INCLUDE_TESTS` and `autoReferenced = false`. The Editor and Runtime test assemblies specify the Editor platform. The PlayMode assembly has an empty `includePlatforms` list. Ordinary Player builds exclude these tests.

## Discover tests in a Git-installed package

Add the package to the host project's `Packages/manifest.json` under `testables`. Preserve other entries. Embedded and local file installations can discover tests directly. The example pins the package to the `v1.0.0` tag so different hosts can test the same revision.

```json
{
  "dependencies": {
    "com.ck.dynamicatlas": "https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.0.0"
  },
  "testables": ["com.ck.dynamicatlas"]
}
```

## Run the suites

In **Window → General → Test Runner**, select **EditMode** or **PlayMode**, then **Run All**. For CI, supply the project path and choose the desired platform:

```powershell
Unity.exe -batchmode -projectPath <project-path> `
  -runTests -testPlatform EditMode `
  -testResults Logs\editmode-results.xml `
  -logFile Logs\test-run.log
```

Check both the exit code and the NUnit XML `<test-run>` counts. A successful run needs discovered tests, meaningful coverage and zero failures. Check skipped cases when a key suite appears to pass without executing.

The development host includes UnitySkills. Start a filtered job and retrieve its result with the returned ID:

```text
POST /skill/test_run         {"testMode":"EditMode","filter":"CK.DynamicAtlas.Tests"}
POST /skill/test_get_result  {"jobId":"<returned job ID>"}
```

## HUD workbench PlayMode tests

Import Dynamic Atlas Demo from a revision containing `HudCustomizationDemo.unity` and generate its atlas data using the [workbench setup steps](../README_EN.md#full-demo-and-benchmark). In the PlayMode tab of Test Runner, run `CK.DynamicAtlas.Demo.Tests.HudWorkbenchTests`. Four tests cover pointer selection and scrolling across the four categories, selection across five themes, pool reuse and release beyond capacity, and language switching during a burst. They also check the right-hand atlas layout and texture binding after repacking.

## Streaming and allocator regressions

R-04 checks out-of-range and short reads in EditMode. R-07 checks invalid allocation handles. The allocator contract test `Free_FullPageCanBeReusedAcrossGenerationWraps` exercises 512 consecutive allocation and release cycles. R-03, R-05 and CO-10 rely on coroutine and destruction behavior and run in PlayMode.

## Manual checks following the CO fixes

On September 10, 2026, the development host ran five targeted checks of races and filesystem state. The temporary scenes were removed the following day. The PlayMode regressions and reusable test doubles retain the relevant coverage. The build commit mechanism subsequently changed to fixed-directory replacement. [Fix report](../../../MD/03-验收与修复/2026-09-10-修复完成报告_EN.md)

| Check | Expected observation and recorded result |
| --- | --- |
| R-03, late IO result (CO-01) | PASS. Stop the worker, wait for exit and release the late result. No NativeArray leak. |
| R-04, malformed manifest (CO-04) | PASS. Two calls to `GetSpriteInfo` returned false. A partial manifest was never cached. |
| R-05, cancelled packing (CO-07) | PASS. `GetActualUsagePercentage()` returned to zero on cancellation and after Free in the positive control. |
| Invalid LZ4 payload (CO-05) | PASS. Decode produced `InvalidDataException`, a zero container size and no usable texture. |
| Locked file during build commit (R17-01) | The fixed-directory mechanism reports replacement IO failures, keeps the `.incomplete` marker, aborts the build and preserves user files. The record calls for a manual locked-file recheck. |

## Fixtures and reusable harness

`AtlasTestFixtures` generates texture bytes, dimensions and manifests in code with seed `0xC0FFEE`. It can run on a machine without imported samples or external assets.

| Interface or implementation | What it controls |
| --- | --- |
| `IStreamingSource`, `DefaultStreamingSource` | Inject a byte source in place of StreamingAssets IO. |
| `IAtlasClock`, `SystemAtlasClock`, `FakeAtlasClock` | Control monotonic time and reproduce cache expiry (R-01). |
| `DelayedStreamingSource` | Delay reads with `DelayMode.None`, `PerByte` or `FixedPerRead` for destruction and late completion cases. |
| `GatedStreamingSource` | Hold an in-flight read at a known point while destroying the consumer. |
| `FakeStreamingSource` | Exercise `CorruptionMode.ShortRead`, `OutOfRange` and `Corrupt`. |

Runtime injection points live under `Runtime/DynamicAtlas/Scripts/Testing/` in `CK.DynamicAtlas.Runtime.Testing`. Test doubles are under `Tests/Runtime/`. The reusable delayed stream grew out of a one-off blocking-stream probe on September 11, 2026.
