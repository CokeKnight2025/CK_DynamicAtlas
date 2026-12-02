# Harness guide

Install the core package in the target Unity project. An assistant can use Editor menus and Play mode logs, or run suitable checks in batchmode. Hosts running UnitySkills also expose a local REST service. Query `GET /health` on the port registered by the host, check the project name and version, then use `GET /skills?brief=1` to discover available operations. The skill endpoints below accept JSON at `POST /skill/<name>`. [Installation prompt](../README_EN.md#install)

With the UnitySkills service bundled in this repository, copy the credential from **Tools → UnitySkills → Copy Access Token** in Unity and set `UNITY_SKILLS_TOKEN` in the client environment. Send `Authorization: Bearer <token>` on direct HTTP requests, including `/health`. Approve pending requests and manage the allowlist in the Unity Editor.

## First successful run

| Step | UnitySkills operation and request body | Editor equivalent and expected result |
| --- | --- | --- |
| Import | `dynamicatlas_sample_import {"sample":"quickstart"}` | Import **Quick Start** from Package Manager → Samples. Wait for compilation. |
| Generate | `dynamicatlas_generate_atlas_data {"sample":"quickstart"}` | In Edit mode use **Tools → CK → DynamicAtlas → Samples → QuickStart → Generate Data**. Check the three generated atlas groups. The build hook may remain disabled. |
| Verify | `dynamicatlas_verify_install {"dataset":"quickstart"}` | Inspect `StreamingAssets/QuickStartAtlas/AtlasManifest.txt` and the indexed files. Read the selected dataset's `ready` flag. |
| Run | `dynamicatlas_open_sample_scene {"sample":"quickstart"}`, then `editor_play` | Open QuickStart.unity and enter Play mode. Resolve any unsaved scene edits with the user before switching. |
| Check | Read this run's `console_get_logs` | Expect 15/15 loaded, 15 display views, reduced occupancy after release and a final PASS. |

## Integrate with an existing UI

1. Find where the host assigns icons, replaces icons in reused views and closes views. Pick one existing loader and one image. Request the same key from two views. Match import settings to the runtime texture format, DXT5 on desktop and ASTC 4×4 on mobile by default. [Runnable two-view example](FirstIntegration_EN.md)
2. Record the view's requested key **before** calling `EnsureRegionLoaded`. A cache hit can invoke its callback synchronously. Assign a completed request only if the view still wants that key. Track references in the host and call `UnloadRegion` when the last user releases the key. [Runtime API](API_EN.md)
3. In Play mode confirm that both views show the icon. Close one and check the other. Repack and check that the remaining view now uses a Sprite on the new texture. Close the last view and verify `OnDataReleased`. Then extend the same loader to other icons. [Demo binding and release code](../Samples~/DynamicAtlasDemo/Test/SpriteHandler.cs)

## Run the Full Demo suite

1. Import **Dynamic Atlas Demo** and generate its Atlas data in Edit mode. For Traditional mode, also run **Tools → Test → 2. 打包所有测试 AssetBundle 与内存分析** (build test AssetBundles and analyze memory). Check the source and output directories before generation.
2. Open `SampleScene.unity`, enter Play mode and wait for the index. For a single case, `dynamicatlas_demo_run_test {"testName":"Random80Global"}` returns `triggered` when the case starts.
3. Call `dynamicatlas_demo_run_all {"mode":"Dynamic"}` and save the returned `runId`. Supported modes are `Dynamic`, `Traditional` and the default `current`. Only one suite can run at a time.
4. Call `dynamicatlas_demo_get_status {"runId":"<returned ID>"}` about once per second until the run reaches a terminal state. Repeat for Traditional mode. Each case clears old views, waits for coroutines and callbacks, then compares each display slot's Sprite to its last requested key.

| State | What to do |
| --- | --- |
| `running` | Stay in Play mode and continue polling the same ID. |
| `passed` | Read `testName`, `expectedBindings` and `actualBindings` for each result. Counts refer to display slots, which may be reused when requests exceed pool capacity. |
| `failed` or `timedOut` | The suite stops at the first failure. Report the mode, case, binding counts, reason and Console errors. Run it again after the fix. |

For example, `SpaceLocality` with 80 expected bindings and 0 actual bindings means the icons failed to appear when the requests completed. A case times out after 45 seconds, or 120 seconds for a scrolling case. Results live on the Demo instance until the next run. Start a new run after leaving Play mode or switching scenes.

A C# harness can call `CK.DynamicAtlas.Demo.AtlasManagerTest.StartSuite("Dynamic")` and `AtlasManagerTest.GetSuiteStatus(runId)` during Play. A UI-driven harness can choose **Run Dynamic Suite** or **Run Traditional Suite** on the component menu and read the terminal JSON prefixed with `[AtlasSuite]`.

## Other entry points

- Use `dynamicatlas_verify_install` to inspect the package version, dataset readiness, missing files or an incomplete generation.
- The import and scene skills accept `quickstart`, `demo` and `benchmark`. Pass `confirm:true` only after the user agrees to discard unsaved scene changes.
- In the Benchmark scene enter Play mode and call `dynamicatlas_benchmark_run {}`, or click **开始全套测试**. Wait for all three workload checks and the completion log. Use the same hardware, build target and conditions for comparisons.
- The package provides a UnitySkills REST bridge. MCP hosts can use their own menu, scene, Play and logging tools. For NUnit discovery and XML results, see [Testing](Testing_EN.md).
