# CK Dynamic Atlas: Contractor Owner acceptance review

- Review date: September 9, 2026.
- Decision: **Rejected for rework.** The last two commits contain reproduced blockers. Several objectives from the original plan also remain undelivered.
- Scope: 84 changed files between ee171744a64c4ca791f0430bce29206cc76267b3 and HEAD, related callers, the assessment, recommendations, handbook and delivery records.
- Primary commits: edb407b9b2b3557ea5c9ab22659cd48b1b795bff (P0) and 1220baa3968b3ce4f409d2e49e932af9d182aa84 (P1-A).
- The independent Owner used observable behavior and repeatable evidence to assess the Worker/Leader completion records.
- This round added the report and [test evidence](2026-09-09-ContractorOwner验收实测证据_EN.md). It preserved the prior assessment documents and made no functional fixes.

## 1. Decision

| Deliverable | Decision | Basis |
|---|---|---|
| P0 | Reject overall | Failed commits can mix outputs. Cleanup may delete unrelated files. Retain the test infrastructure and Editor decoupling. |
| P1-A | Reject overall | R-03 leaks a late result, R-04 accepts incompatible/corrupt input and the R-05 regression passes without running the packer. |
| Original six objectives | Incomplete | Lite/Full samples, a from-zero LLM install protocol, CI, device evidence and native provenance were explicitly deferred. |
| Open-source release sign-off | Withheld | Close P1 defects and supply installation, platform and native provenance evidence. This is an engineering decision. |

Handbook lines 190–194 and 253–257 explicitly exclude later work. Completing two stages does not establish delivery of the original plan. Deferred scope and regressions in these commits are assessed separately.

## 2. Independent checks and evidence limits

Environment: Unity 2022.3.62f3, Windows Editor, Android active target. Unity MCP selected the intended project. UnitySkills on 8099 was healthy and its verification endpoint responded.

| Check | Result | Interpretation |
|---|---|---|
| Two package assemblies, EditMode | 41/41 passed, 0 failed, 0 skipped, 2.8216322 s | Those assertions passed in this host. |
| Same assemblies, PlayMode | 0 discovered | No PlayMode pass can be claimed. Empty discovery fails acceptance. |
| R-03 block IO, destroy, release gate | One queued result with a created 4,096-byte NativeArray | Deterministic late-result leak. Probe memory was subsequently disposed. |
| Lock second destination during commit | Sharing violation, first file NEW, second OLD | Mixed generations after failure. |
| Add unrelated user-notes.txt to output | CommitStagedOutput deleted it | Cleanup lacked ownership information. |
| Decode sixteen 0xAB bytes as LZ4 | Direct decode returned −1. Streamer produced a valid-looking container and NativeArray. | Decode failure did not propagate. |
| RGBA32/padding=8 manifest with ASTC_4x4/padding=0 config | Logged an error, GetSpriteInfo returned true | Logging did not stop the load. |
| Advance original R-05 to its assertion | pending=1, usage=0, assertion passed | No packing had taken place. |
| Official Sample.FindByPackage | Neither official importPath matched the service's filter | Package Manager imports and automation disagreed. Full assets were not imported in this run. |
| verify_install on 8099 | Embedded core assemblies present, 150 sasdata files, ready=true | Host check works. Clean Git installation and rendered pixels require separate evidence. |

The Leader's 261/261 covered the entire host. The independently filtered package had 41 cases. All passed alongside the counterexamples below.

No fresh Windows Player build/run, Android device run or public Git install took place. Existing C2 results remain delivery-team evidence. Full Demo visuals and performance were outside this run. The reproduced blockers suffice to reject this revision. Platform and install checks remain re-review gates.

## 3. Required fixes

P1 blocks acceptance of this stage. P2 needs a fix or explicitly agreed deferral. Measurements are in the evidence file. Findings from source review are identified separately.

### CO-01 · P1 · R-03 late NativeArray after destruction has no owner

**P1-A, reproduced.**

[AsyncPaddedStreamer.cs:70](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs#L70) · [Update:285](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs#L285) · [ResidentBytesStreamer.cs:134](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs#L134)

OnDestroy drains the queue as it exists at that instant. A producer can enqueue afterwards and the destroyed component no longer receives Update. Blocking Open, destroying after IO entered and then releasing the gate left one 4,096-byte NativeArray. Resident has a similar handoff risk identified in code, without an independent reproduction in this round.

Async allocates before Open, range validation and short-read checks. Returning default in catch can lose that local array. Resident can likewise lose an array when decoding throws. Reporting failure alone does not demonstrate disposal.

**Fix:** Give each buffer one owner and exactly one release at completion or handoff. Cover in-flight tasks, queues, batch notifications and errors. Synchronize the handoff with shutdown.

**Recheck:** Gate each streamer before queueing, during IO, after allocation, just before enqueue and after enqueue. Wait for producers to exit. Check queue emptiness, native allocations, callback counts and repeated-run growth.

### CO-02 · P1 · Batch commit can leave old and new outputs mixed

**P0, reproduced.**

[AtlasDataCompression.cs:147](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L147) · [CommitStagedOutput:274](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L274)

Outputs are validated in staging, replaced individually, then the manifest is replaced last. A locked second file leaves the first updated and the second unchanged. Index replacement can fail similarly. The error claiming old outputs were unchanged was incorrect.

**Fix requested at this review:** Commit payloads, index and cleanup under a recoverable protocol, such as a version pointer or complete backup/restore. Account for temporary files, metadata, Android derivatives and interruption.

**Recheck:** Inject failure on first, middle and last output, manifest replacement and cleanup. Verify either the old set by hash or one complete accessible new set.

### CO-03 · P1 · Extension-based cleanup deletes unrelated files

**P0, reproduced.**

[AtlasDataCompression.cs:286](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L286) · [AtlasBuildPreprocess.cs:81](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasBuildPreprocess.cs#L81)

The output directory loses every .txt/.sasdata absent from the new output list. The previous owned set is unknown. A successful commit deleted user-notes.txt. Android suffix-based cleanup has the analogous risk by inspection.

**Fix:** Record and validate the previous tool-owned list. Remove only obsolete entries and check resolved paths remain within the intended destination.

**Recheck:** Mix user text, other tools' sasdata/mp4, metadata and subdirectories. Preserve them across success, failure, empty input and output-directory changes.

### CO-04 · P1 · Incompatible manifests remain usable after an error

**P1-A, reproduced.**

[AtlasDataLoader.cs:79](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs#L79)

A format/padding mismatch logs an error but still caches the manifest and produces SpriteInfo. With ASTC_4x4/0 configured against RGBA32/8, GetSpriteInfo returned true and length 16. Schema version was unchecked. Manifest and config can disagree on LZ4. Skipping an entry without a compressed length also leaves the next offset wrong.

**Fix:** Validate the entire manifest before caching, allocation or IO. Reject incompatible schemas, formats, layouts, compression settings and indeterminate offsets. Use one validated parameter set for indexing, containers and decoding.

**Recheck:** Cover format, padding, LZ4, schema, missing fields, invalid/overflowing lengths and a damaged middle entry. Expect failure with no valid SpriteInfo, partial cache or allocation.

### CO-05 · P1 · Failed LZ4 decode produces a valid-looking image

**R-04 remained open despite the P0/P1-A fix claim. Reproduced.**

[AsyncPaddedStreamer.cs:181](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs#L181) · [ResidentBytesStreamer.cs:303](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs#L303)

Both LZ4 paths ignore Decode's result. The same sixteen 0xAB bytes gave −1 directly, but Async returned ContainerSize=4 with Data.IsCreated=true. File-length checks catch truncation only. Resident source+offset reads also need request bounds beyond TotalFileSize.

**Fix:** Require exactly the expected decoded byte count, propagate failure, release temporary/native buffers and validate ranges with overflow protection before unsafe reads.

**Recheck:** Cover both streamers and container branches with bad LZ4, wrong output length, short read, negative, overflow and out-of-range inputs. Expect failure without leaks. Establish safe boundaries before running potentially invalid native accesses.

### CO-06 · P1 · Header texture format can disagree with actual bytes

**P1-A's new header exposed an existing gap. Source evidence.**

[Header format](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L379) · [Raw texture bytes](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L477)

The header uses the configured target format. Payloads use source.GetRawTextureData() without verifying or transcoding the actual source format. BC7 and ASTC_4x4 both occupy 16 bytes per block, so length checks cannot distinguish their incompatible contents.

The recorded C2 Android build from generated BC7 sources proves build/packaging success. Pixel correctness was not tested here. This finding establishes that the pipeline permits a mismatch.

**Fix:** Verify each source's actual TextureFormat against the target or transcode explicitly. Describe the resulting bytes in the header.

**Recheck:** Reject mismatches before modifying prior output. Compare matching-format images against references in Windows and Android Players.

### CO-07 · P1 · Regression tests pass without exercising the behavior

**P0 infrastructure and P1-A regressions, reproduced.**

[R05_CancelBeforePackReproTests.cs:59](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Tests/Editor/R05_CancelBeforePackReproTests.cs#L59) · [R03_DestroyCleanupTests.cs:126](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Tests/Editor/R03_DestroyCleanupTests.cs#L126) · [Runtime test assembly:10](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Tests/Runtime/CK.DynamicAtlas.Tests.Runtime.asmdef#L10)

R-05 creates a MonoBehaviour in EditMode and expects StartCoroutine to run. After three yields it checks only usage==0. Immediately before the passing assertion, pendingRequests was 1. R-03 ends in unconditional Assert.Pass without checking exit or resources. Both assemblies were Editor-only and PlayMode discovered zero cases.

This invalidates the evidence for the R-05 fix. The underlying release implementation still needs a meaningful test.

**Fix:** Run lifecycle-dependent tests in PlayMode or explicitly drive the scheduler and observe the branch. Add a positive pack control, queue/process/callback counts and release assertions for R-05. Use a controlled IO gate for R-03. Fail CI on total=0.

**Recheck:** Show failing tests with the fix removed and passing tests with it restored. Observe actual allocation and callback before release. Report per-package EditMode/PlayMode counts, skips and coverage boundaries.

### CO-08 · P2 · Automation misses Package Manager's standard sample paths

**P0 Editor service, API measurement and source evidence.**

[DynamicAtlasEditorService.cs:107](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/DynamicAtlasEditorService.cs#L107) · [Custom import path:152](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/DynamicAtlasEditorService.cs#L152)

The service expects /DynamicAtlasDemo/ or /PackerBenchmark/. Sample.FindByPackage returns Assets/Samples/CK Dynamic Atlas/0.1.0/Dynamic Atlas Demo and …/Packer Benchmark. A standard import may therefore look absent and get copied again, risking duplicate GUIDs or assemblies. The duplicate was not actually created in this run.

**Fix and recheck:** Use Unity Sample metadata and import APIs while supporting legacy custom paths. Test UI import then REST verification/import, REST import then UI detection, upgraded versions and different pipelines. Match the intended version and avoid duplicate copies.

### CO-09 · P2 · Validate accepts settings that stall or invalidate execution

**P1-A, reproduced.**

[DynamicAtlasConfig.cs:178](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/DynamicAtlasConfig.cs#L178) · [AtlasManager.cs:170](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasManager.cs#L170)

Validate accepted atlasSize=2, minContainerSize=3, maxConcurrentLoadTasks=0 and lowWatermark=NaN. Block conversion can produce zero dimensions, container alignment is unchecked, no requests dispatch at zero concurrency and NaN bypasses comparisons.

**Fix and recheck:** Derive legal ranges from block geometry, containers, scheduling and watermarks. Check finite numbers, minima, alignment and field relationships before allocation or queueing. Test each invalid value and valid boundaries.

### CO-10 · P2 · Configuration snapshot lacks a destruction owner

**Introduced in P0, omitted from P1-A lifecycle work. Source evidence.**

[AtlasManager.cs:80](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasManager.cs#L80) · [OnDestroy:725](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/1220baa3968b3ce4f409d2e49e932af9d182aa84/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasManager.cs#L725)

Init instantiates a DynamicAtlasConfig each time. The manager keeps no ownership field for destruction. Eventual unused-resource collection is insufficient for deterministic lifetime, while destroying it early can race active consumers.

**Fix and recheck:** Prefer immutable plain data. Otherwise use one owner and destroy the ScriptableObject after consumers stop. Repeat manager creation/destruction, compare snapshot/native/texture counts with baseline and define repeat Init behavior.

## 4. Improvements to retain

The following changes provide useful foundations:

- Editor services and transport are separate. Bridge has its own asmdef and conditional definitions. Core and REST verification work in the current host.
- Production build hook moved from Demo to core. Staging, entry-length validation and error aborts improved. Commit and cleanup ownership remain open.
- Passing cases cover R-01 cache duration, R-02 injection and Guillotiere handle index/generation/kind checks. Review found no new counterexample of comparable severity within the inspected paths.
- Formal test assemblies, clock/stream seams and basic packer contracts now exist.
- Minimal README example, API corrections, third-party binary hashes and obsolete BuildSettings references were addressed.

## 5. Original six objectives

| Objective | Assessment | Remaining work |
|---|---|---|
| Open-source readiness | Foundation present | Android source/provenance/NDK rebuild, version consistency, clean-host and device evidence. ThirdParty.md documents the missing provenance. |
| Ease of use | Partial improvement | Standard imports, real Quick Start, actionable input errors, dataset verification and runtime evidence. |
| Modularity | Clear core/bridge progress | Resolve remaining sample/automation coupling and native/config/resource ownership. Broader refactors follow the original plan. |
| Lite/Full split | Undelivered | package.json still lists only Dynamic Atlas Demo and Packer Benchmark. The benchmark does not exercise atlas loading. The roughly 63 MiB, 28,524-file source set remains unsplit. |
| One-file LLM installation | Incomplete | Need from-zero discovery, pinned source/version, idempotence, verification output, recovery and independent E2E. LLMEntrance assumes tooling and claims MCP Ready while API.md states the dedicated adapter is pending. |
| Sufficient test tooling | Partial | Fix false positives, run real PlayMode, cover IO/codec/build failures and lifetimes, integrate CI and reject empty/skipped coverage. |

Other remaining work includes R-06 repack recovery, full handle/cancellation lifetimes, sequential Demo run-all completion, dirty additive scenes and release/performance evidence. Keep them visible in future work.

Align documentation: Testing.md line 59 still describes R-04/05/07 as ignored. Package version is 0.1.0 while delivery labels use v0.2.0-p0/v0.2.1-p1a. Identify task labels versus installable releases and synchronize README, changelog and test guide.

## 6. Rework packages and evidence

Resolve stage quality first, then finish the broader objectives.

| Work package | Findings | Required verification |
|---|---|---|
| FIX-A Lifetimes/ownership | CO-01, CO-10 | Both gated streams, exceptions, repeated Init/Destroy, queues, NativeArray, textures and snapshots. |
| FIX-B Build consistency/ownership | CO-02, CO-03 | Failures at multiple stages, whole-set hashes, user files and Android derived directories. |
| FIX-C Data protocol/formats | CO-04/05/06 | Manifest compatibility, bad LZ4/bounds, matching/mismatched formats and platform pixels. |
| FIX-D Tests and entry points | CO-07/08/09 | Correct false positives, red/green evidence, nonzero PlayMode, official Sample interoperability and configuration bounds. |
| COMPLETE-E Original scope | W-05/06/07/09 and others | Lite/Full, LLM install protocol, native provenance, CI, independent host and actual Player/device results against the original plan. |

Record finding IDs, SHA, changes, actual commands/arguments, test counts, failures/skips, logs or output files and untested boundaries. Demonstrate a failing baseline and passing fix through behavior. Unconditional pass, empty discovery, exit codes or screenshots alone are insufficient.

## 7. Owner re-review gates

1. Close CO-01–07. Fix CO-08–10 or obtain written Owner acceptance of the limitations and deferral.
2. Discover and run nonzero package suites in both modes. Each counterexample must distinguish the faulty implementation from the fix.
3. Compile in a clean host without UnitySkills/samples. Check the optional bridge, standard Sample UI and automated import separately.
4. Rebuild and run Windows and Android at a stated SHA/version. Check actual images and resource release. Matching APK bytes prove packaging only.
5. For each original objective report passed, explicitly deferred or inapplicable, with evidence. Keep outstanding native provenance, Lite/Full and LLM E2E visible.
6. Correct the Leader records for complete reclamation, failed commits preserving old output and R-04 failure propagation to reflect actual evidence.

**Final decision at this revision:** reject the overall delivery, retain the improvements and repeat these checks on a fixed new commit after rework.
