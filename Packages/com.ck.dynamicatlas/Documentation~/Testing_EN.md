# Testing CK Dynamic Atlas

The package includes NUnit regression suites introduced with the W-01 test baseline.

| Assembly | Location | Execution | Coverage |
| --- | --- | --- | --- |
| `CK.DynamicAtlas.Tests.Editor` | `Tests/Editor/` | EditMode | Smoke checks, configuration, manifests and regressions R-01, R-02, R-04, R-07 and R-08 |
| `CK.DynamicAtlas.Tests.Runtime` | `Tests/Runtime/` | Editor test environment | GuillotierePacker and RectPacker contracts, deterministic fixtures and test doubles |
| `CK.DynamicAtlas.Tests.PlayMode` | `Tests/PlayMode/` | PlayMode | Lifecycle regressions R-03, R-05 and CO-10 |

The assemblies use `defineConstraints = UNITY_INCLUDE_TESTS` and `autoReferenced = false`. The Editor and Runtime test assemblies specify the Editor platform. The PlayMode assembly has an empty `includePlatforms` list. Ordinary Player builds exclude these tests.

## Discover tests in a Git-installed package

Add the package to the host project's `Packages/manifest.json` under `testables`. Preserve other entries. Embedded and local file installations can discover tests directly. The example pins the package to the `v1.1.0` tag so different hosts can test the same revision.

```json
{
  "dependencies": {
    "com.ck.dynamicatlas": "https://github.com/CokeKnight2025/CK_DynamicAtlas.git?path=/Packages/com.ck.dynamicatlas#v1.1.0"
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

## Upload budget results

**1.1.0 · 2026-12-11**　Try 20 uploads per frame for views that release atlas regions and reopen with source bytes still cached. This reduced the median worst frame on reload by 27% and delayed the last icon by one frame. The initial load saved only 0.06 ms on its worst frame. Reopening with retained regions required no uploads. The runtime defaults to unlimited uploads and Demo B defaults to 20.

All three settings use the same package version. Times are in ms. Each opening contributes one worst frame. P95 is the 95th percentile of those frames. All other results are medians.

| State | Cap per frame | First icon | All icons | Worst frame | Worst frame P95 | Last frame number |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Initial | Unlimited | 11.941 | 11.941 | 4.814 | 6.19 | 4 |
| Initial | 20 | 10.411 | 13.394 | 4.755 | 5.75 | 5 |
| Initial | 10 | 9.700 | 15.988 | 4.741 | 5.89 | 7 |
| Reload | Unlimited | 7.185 | 7.185 | 3.589 | 4.15 | 4 |
| Reload | 20 | 6.221 | 8.808 | 2.620 | 3.24 | 5 |
| Reload | 10 | 5.523 | 11.261 | 2.083 | 2.71 | 7 |
| Retained | Unlimited | 2.532 | 2.532 | 3.052 | 3.70 | 1 |
| Retained | 20 | 2.537 | 2.537 | 3.025 | 3.60 | 1 |
| Retained | 10 | 2.540 | 2.540 | 3.004 | 3.53 | 1 |

On reload, a cap of 20 brought the first icon forward by 0.96 ms and delayed the last by 1.62 ms. A cap of 10 reduced the worst frame by 42% and delayed the last icon by 4.08 ms (three frames). Each initial load and reload submitted 5,324,800 bytes regardless of the cap.

### Conditions and reproduction

- Windows Unity 2022.3.62f3 Editor with rendering enabled, 2388 × 1137, RTX 5090, VSync 1. Take the first five entries per Demo atlas in manifest order, select the first 40 distinct sprites and cycle through them to fill 110 slots. All settings used profiling and equal priority.
- For [Sidebar A/B](../README_EN.md#full-demo-and-benchmark) comparisons, keep the request order fixed. Start timing after initializing a fresh manager for each setting. Load, release regions and reload from `ResidentCache`, then bind retained regions to new views. The OS file cache may already be warm. See the frame-end criteria below.
- Rotate through all six permutations of the three settings. Each run used three warm-up rounds and 120 measured rounds. The table shows the isolated Editor run. A repeat after functional tests brought the total to 2,160 openings. A cap of 20 reduced the worst frame on reload by 23%–27% and added one frame to completion in both runs.
- These simulated requests exclude app prefab setup. Android hardware was unavailable. Replay an app trace on target devices and check worst-frame P95, time to the last icon and peak temporary memory before changing defaults or adding staging buffers.

### Regression coverage

All 71 distinct checks passed across 48 EditMode tests, 22 PlayMode functional tests and one performance comparison. Four integration tests and the comparison used a separate validation harness, so the package Test Runner alone will show a different count.

- With a cap of 10, the dynamic atlas passed nine scenarios with 1,020 bindings, including loads during repacking. The traditional atlas passed seven scenarios with 920 bindings.
- Coverage included shared limits across readers, priority, backlog recovery, cancellation and reuse, clearing pending uploads inside a callback, HUD and repeated Quick Start runs. Shortened packer checks ran 1,000 regular, 100 extreme and 50 saturation iterations.
- All 28,656 files across the three reimported samples matched their UPM sources byte for byte.

## Sidebar A

Follow the [Demo steps](../README_EN.md#full-demo-and-benchmark). Keep device, frame target and build settings fixed across repetitions. Check the actual source reported for each load.

- `initial` starts the run, `reload` releases and rebuilds regions, and `resident` binds cached sprites to fresh views. Only newly queued regions appear in `profile.loads`. The Demo coalesces repeated requests.
- `queuedMs`, `dispatchMs`, `readMs`, `decodedMs`, `uploadMs` and `assembledMs` are elapsed milliseconds since capture started. Sources are Resident, ResidentCache and Stream. Read completion includes scheduling and shared read waits. Time between decode and upload includes queueing.
- Match `uploadFrame` to `frames` and the Unity Profiler. Frame totals include upload count, padded compressed block bytes, container payload and main-thread `Apply` duration. Actual GPU traffic requires separate measurement. `canvasBuildMs` uses the global `Canvas.BuildBatch` marker and defaults to -1 if unavailable. Check the UI and main-thread timeline for other costs.
- `firstMs` and `lastMs` sample the end of the rendered frame with the first and all 110 bound, unculled slots. These approximate render submission. Display latency is outside the measurement. Editor batch mode checks bindings only and leaves render metrics at -1. `slowestMs` uses the following frame’s `unscaledDeltaTime`.
- In an app, assign a fresh `AtlasLoadProfile` to `manager.LoadProfile` before requesting regions. After callbacks finish, set it back to null and serialize the saved capture with `JsonUtility.ToJson`. Avoid reading in-flight records across threads. Instrument window start, visible controls and prefab time in the host.

## Sidebar B

Alternate A and B on the same device and build with identical request order. A has no cap. B uses **Sidebar Uploads Per Frame**. Both show all 110 slots with equal priority. Each report includes `group` and `maxUploadsPerFrame`. Compare first and last rendered frames, worst frame and uploads per frame. Spreading uploads can delay the last icon while total payload stays the same.

- Set `DynamicAtlasConfig.maxUploadsPerFrame` before `Init` or `manager.MaxUploadsPerFrame` at runtime. Zero is unlimited. A positive value limits distinct images per manager per frame. Actual time varies with the images. Both readers share a queue drained in LateUpdate when enabled. Completion still follows assembly.
- Call `manager.PrioritizeUpload(atlasName, spriteName)` after requesting a visible region to promote it among decoded results. Packing and IO order are unchanged. Returns false for unknown or completed regions.
- `manager.PendingUploadCount` counts decoded results awaiting upload. The next IO batch can start while earlier uploads are pending. Dispatch pauses at `maxBatchCount` pending results. The current batch can still finish. This count limit allows large containers to use more temporary memory.
