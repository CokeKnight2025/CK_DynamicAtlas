# CK Dynamic Atlas: second Contractor Owner acceptance review

September 17, 2026. Reviewed commit bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55, package 0.2.0. Comparison baseline from the first review: 1220baa3968b3ce4f409d2e49e932af9d182aa84.

**Full acceptance remains withheld.** Several fixes were verified. Independent checks found blockers in version commits, Android paths, manifest parsing and Quick Start. The delivery team's claim that CO-01–10 were closed and the revision met RC criteria cannot serve as Owner sign-off.

**User-approved direction:** reduce complexity and effort. Use focused automated tests, manual runs or source review according to risk. Remove unnecessary mechanisms, consolidate duplicate settings and correct inaccurate claims. The intention is to close known correctness issues without initiating an architecture or automation overhaul. See §§0.3–0.4.

This review added the report and [measured evidence](2026-09-17-ContractorOwner二次验收实测证据_EN.md). No functional changes were made. The original EditorSettings bytes were restored after testing.

The [issue tracker](2026-09-17-问题收敛跟踪表_EN.md) organizes these same results by stable theme. It adds no new test run.

## 0. Agreed scope and design for the next fix release (September 17)

Close R17-01–10, related open CO items, the Android cleanup boundary and inaccurate delivery records before adding features. P1/P2 determine order. Both are in scope. Make the existing Quick Start work with defaults.

Use one fixed output directory per dataset and overwrite it on generation. Remove .versions/<id>, .current, history retention/cleanup, active-generation switching, pinned readers and hot updates. Downstream integrations may extend this. Package release versions and manifest schema/format validation remain meaningful and independent.

### 0.1 Fixed output and reads

- Each dataset owns one current set, e.g. StreamingAssets/Atlas/ and StreamingAssets/QuickStartAtlas/, each with AtlasManifest.txt, <atlas>.txt and <atlas>.sasdata. Full and Quick own their indexes.
- Editor, Runtime and samples use their configured fixed directories. Android binary data maps to SASManaged/<dataset>/<atlas>.sasdata.mp4. Text uses the platform-aware StreamingAssets reader.
- Replace matching outputs and remove obsolete entries only from the previous tool-owned list. Preserve user and other dataset files.
- Generate offline or before building. Reject generation while playing or entering Play mode. Custom hosts must stop and release the relevant loader/manager before generation and create a new loader afterwards. An active reader cannot hot-swap datasets.
- Migrate once by stopping consumers, cleaning confirmed old tool outputs and regenerating. Exclude obsolete .current/.versions from new packages. No historical migration or runtime compatibility layer is required.

### 0.2 Failure handling

1. Validate configuration, all inputs and complete staged outputs before replacement. Temporary generation files may be removed afterwards. Validation or generation failure leaves formal outputs intact.
2. Surface lock, permission, disk and other replacement IO failures and abort the Player build. State that replacement may be incomplete. Full regeneration is sufficient for recovery.
3. Mark output incomplete before replacement. Clear the marker only after every file and the dataset index have committed. Verify, load and build must reject incomplete data and advise regeneration. The marker represents completeness only.
4. Preserve unrelated files in failure and cleanup. A full regeneration must restore usability. Retain manifest checks, LZ4 rejection, unsafe bounds and resource reclamation.

**Precedence.** These criteria supersede prior requirements for an automatically readable old generation after any failure, active-reader switching, retained generations and automatic rollback. Historical findings below document the reviewed revision. Close R17-01–03 by removing the mechanism and verifying fixed overwrite. Unimplemented LLM setup and native provenance remain separate future deliverables.

### 0.3 Complexity and implementation effort

Use the [design candidate review](2026-09-17-过度设计与过拟合候选清单_EN.md) to identify low-cost simplifications. The ten options are not ten required refactors or new blockers.

| Candidate | Scope for this release |
|---|---|
| D01 Unused packer settings | Remove or deprecate ineffective fields. No algorithm selector is required. |
| D02 Multiple configs and global overrides | Consolidate necessary parameters for defaults and fixed paths. Explicit arguments suffice. |
| D03 Demo config in core, D04 runtime localization, D06 unused SAS pipeline | Move, deprecate or narrow if inexpensive. Defer migrations unrelated to defects. |
| D05 Test stream in production runtime | Reuse existing test tools and move to the test layer where appropriate. No new SDK. |
| F01 Implementation-bound assertions and false passes | Assert actual behavior for open defects. Leave unrelated tests alone. |
| F02 Quick Start's fixture-dependent timed repack | Allow a simpler sample with repack verified in existing Full Demo/tests. See R17-07. |
| F03 Trigger and pass ambiguity | Label triggers accurately. Narrow suite promises as necessary. No generic scheduler required. |
| D07 Duplicated IO logic | Fix both paths first. No requirement to merge architectures, rewrite packers or rebuild benchmarks. |

Prefer the smallest fix that reduces state and maintenance. Use existing implementations, direct regeneration and clear errors where adequate. Retain runtime repacking, required config isolation, input validation, ownership and advertised platform support.

### 0.4 Proportionate verification

These criteria replace earlier requirements to automate each fix, productize every probe or exhaust all combinations. New test frameworks, public diagnostics, screenshot systems and CI pipelines are outside this acceptance gate.

| Risk or scenario | Minimum acceptable evidence |
|---|---|
| Invalid manifests, unsafe bounds, worker handoff | Existing tests or small controlled probes for the original counterexample and a valid path. Retain key regressions. Timing requires an observable gate, without exhaustive interleavings. |
| Replacement failure, recovery and user files | Representative failure plus path/cleanup review. Lock a file and regenerate manually if suitable. Test distinct implementations separately. |
| Official import, defaults, display/release, repeat runs and coexistence | Follow the README in one combined manual run and record the result. |
| Windows/Android execution and display after repack | Manual build, run and image inspection with relevant logs/screenshots. Missing Android hardware means pending device acceptance. Pixel comparisons and device farms are optional. |
| Unused settings, code, wording and configuration boundaries | Source review, affected assembly compilation and relevant existing cases. |

Manual acceptance is valid evidence. Record revision/environment, actions, expected and observed results, and reviewer in the existing tracker. Use observable controlled evidence for races and unsafe checks.

Check affected paths locally. At final sign-off run the necessary package tests/integration once at a fixed SHA. Roles can share results. The Owner spot-checks risks and expands review for failures, new changes or conflicting evidence. Retired mechanisms need no continuing suite.

## 1. Independent results

| Check | Observed result | Scope |
|---|---|---|
| Package EditMode (Editor and Runtime assemblies) | 39/39 passed, 0 failed, 0 skipped | Current count was 39. The delivery report reused 41. |
| Package PlayMode | 4/4 passed, 0 failed, 0 skipped | R-05 consumed real work with a positive control. R-03 still lacked resource assertions. |
| Independent temporary host without UnitySkills, Full Demo or URP | Core and Quick Start compiled | Local file: install with Quick Start. Public Git installation and a completely sample-free host were not tested here. |
| Unmodified default Quick Start generation | Failed | The BC7 generator disagreed with the fresh host's DXT5 default. All 30 images were skipped. |
| Run original Quick Start after setting generated textures to DXT5 | Checks 1–3 passed, check 4 failed | Controlled diagnostic prerequisite, not a default-path pass. |
| Independent Windows Player build | Succeeded, 0 errors, CLI rc=0 | Core build hook enabled, matching DXT5 input. Pointer and version directory were packaged. |
| Actual Windows Player | 15/15 loaded, usage 0.1318 then 0.0879 after release. No repack callback, final FAIL. | Direct3D11/NVIDIA. Pixel-reference comparison and performance sign-off outside scope. |
| Invalid LZ4 in both streamers | size=0 and no NativeArray | Previous specific counterexample fixed. |
| Four previously invalid settings | Each explicitly rejected | atlasSize=2, minContainerSize=3, zero concurrency and NaN watermark checked separately. |
| Destruction during gated IO in PlayMode | Async left nothing. Resident left one error result and one cache entry, no NativeArray. | Evidence for this interleaving. A narrower success-enqueue race still requires synchronization. |
| Android | No APK/device run. Blocking path found by inspection. | Android as the active Editor build target cannot establish device success. |

Unity 2022.3.62f3, clean Git tree at start. Unity MCP and UnitySkills on 8099 were available. A separate temporary host left the main project's imported sample untouched. See the evidence document for raw results, probe code, host driver and logs.

## 2. Status of CO-01–10

| Original issue | Status | Evidence |
|---|---|---|
| CO-01 Native ownership/shutdown | Partial | Improved exception disposal and Async wait. Resident can still write queue/cache after shutdown. R17-05. |
| CO-02 Batch commit consistency | Open, new regressions | Post-switch cleanup removes the current generation. Cached readers cross generations. Android resolution fails. R17-01–03. |
| CO-03 Unrelated file deletion | Original example fixed, boundary open | user-notes.txt survived. Android ownership containment remains incomplete. |
| CO-04 Reject invalid manifests | Partial | Standard layout/format mismatch rejected. Bad/unknown headers and negative dimensions or lengths accepted. R17-04. |
| CO-05 Decode and range validation | Decode example fixed, bounds open | Both streamers reject 0xAB input. Resident lacks full checks for negative offsets and raw copies. |
| CO-06 Format consistency | Mislabeling prevented, partial build possible | Skipping incompatible textures publishes a manifest missing expected entries. R17-09. |
| CO-07 Effective tests | R-05 and nonzero PlayMode pass. Open overall. | R-03's fake-null check does not establish resource release, worker exit or callback count. |
| CO-08 Official Sample detection | Reproduced, open | Official Demo reports isImported=true, service returns null. R17-08. |
| CO-09 Configuration bounds | Four specific counterexamples closed | Individual checks passed. Other combinations were outside this retest. |
| CO-10 Snapshot release | Normal path largely verified | Snapshot field and Destroy exist. Three PlayMode cycles passed. Verify ordering with remaining workers under CO-01. |

Closure requires evidence for the failing behavior. A relevant manual run or controlled probe is acceptable.

## 3. Findings and rework

P1 and P2 set order. All findings remain in scope. Evidence describes the reviewed revision, while §0 defines the replacement contract.

### R17-01 · P1 · Failure after switching the pointer deletes the new generation

**CO-02. Reproduced using production private methods in Execute order.**

[AtlasDataCompression:139](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L139) · [Catch/cleanup:150](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L150) · [CommitVersion:177](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L177)

Execute switches .current and reclaims versions before writing the compatibility root index. If writing the index fails, FailAndCleanupVersion deletes the new directory without restoring the pointer.

With a locked root AtlasManifest.txt in a temporary directory, .current contained “new”, new was missing, old survived and ResolveCurrentVersionDir fell back to root. The probe exercised the actual production commit sequence, without rerunning asset generation.

**Change:** Remove version commits, pointers and retention. Validate, then replace fixed output and the dataset's index. Use the §0.2 incomplete marker on failure.

**Acceptance:** New output has no .current/.versions. Lock a representative file, check clear failure, aborted build, unusable incomplete data and preserved user files. Unlock and regenerate. Pre-replacement validation failure preserves formal outputs. Review equivalent rules for data, index and Android derivatives. Only distinct branches need separate checks.

### R17-02 · P1 · Android pointer resolution bypasses StreamingAssets

**CO-02. Source evidence. No Android native-memory or APK probe.**

[AtlasDataLoader:185](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs#L185) · [Android conversion:50](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasBuildPreprocess.cs#L50) · [Stream routing:77](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/StreamingAssetStream/StreamingAssetStream.cs#L77)

ResolveVersionedAtlasDirectory calls File.Exists, File.ReadAllText and Directory.Exists on Application.streamingAssetsPath. APK members need AssetManager. The repository's platform-aware StreamingAssetFile already handles this distinction.

The runtime falls back to Atlas/<name> while the build copies to SASManaged/Atlas/.versions/<id>/<name>.sasdata.mp4. The new manifest is versioned too. Even an APK containing all bytes can resolve different paths or stale root data.

**Change:** Remove version resolution, align fixed build/text/binary paths, use platform-aware text reads and map Android binaries by dataset.

**Acceptance:** Clean Windows and Android outputs have the intended fixed layout. On Android hardware read the matching index and Sprite, inspect the image and verify independence from stale files. Retired pointer compatibility is outside the new contract.

### R17-03 · P1 · Cached manifest and payload can come from different generations

**CO-02. Reproduced.**

[Loader cache:65](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs#L65) · [Load path:236](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs#L236)

_manifestCache keys only by atlasName, while Load resolves .current on every call. Cache an A entry at 4×4, switch to B at 8×8 and Load issues IO for .versions/b/atlas with A's Width=4, Height=4, Length=16.

An atomic writer alone cannot keep such a reader consistent. Different groups can also be first accessed under different generations.

**Change:** Use one configured fixed directory for index and data. Stop and release the loader/manager, regenerate, then initialize a fresh reader.

**Acceptance:** Reject Editor generation during or entering Play. After shutdown change a Sprite's size/offset, regenerate and observe the correct data through a new loader with no stale cache, stream or version path.

### R17-04 · P1 · Invalid manifests can produce negative offsets and unchecked native ranges

**CO-04/05. Parser cases reproduced. Unsafe accesses assessed by inspection.**

[Header parsing:87](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs#L87) · [Entries:144](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs#L144) · [Resident:332](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs#L332) · [Raw branch:381](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs#L381)

Observed GetSpriteInfo results:

| Input | Result |
|---|---|
| Parseable but mismatched format, padding or LZ4 | false, fixed |
| #v2,2,not-format,not-padding,not-lz4 | true |
| Unknown #v99 header | Skipped as a comment, returned true |
| First compressed length −16, second 16 | Second Offset=−16, returned true |
| Width=−4 | true |

Failed TryParse did not invalidate headers. Unknown/partial headers and invalid lengths/dimensions escaped validation. Resident checks offset+size only against the source upper bound. Raw MemCpy lacks complete source/destination bounds.

**Change:** Validate an entire parsed manifest before caching. Distinguish headerless legacy data from damaged/unsupported headers. Check numerical ranges, cumulative lengths, duplicates and limits. Independently check nonnegative offsets, positive lengths, source/destination bounds and overflow at unsafe boundaries.

**Acceptance:** Reject the invalid matrix without caching. Include valid legacy input as a control. Check LZ4 and raw paths of both streamers behind safe bounds.

### R17-05 · P1 · Resident shutdown races with enqueue and tests do not establish cleanup

**CO-01/07. Controlled observation and source-level interleaving analysis.**

[Resident shutdown:134](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs#L134) · [Producer:274](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs#L274) · [R03 test:62](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Tests/PlayMode/R03_LateIoResultPlayModeTests.cs#L62)

A producer checks Volatile.Read immediately before enqueue. OnDestroy can clear the flag and drain the queue between those operations. Visibility cannot make the check and ownership handoff atomic. No completion barrier or lock closes that interval.

In the gated PlayMode run Async exited after approximately 252 ms with zero queued results or NativeArrays. Resident returned immediately and, after IO resumed, added one error result and one cache entry. **The probe observed no remaining Resident NativeArray.** A successful late native enqueue is a narrower risk identified in code.

The PlayMode R-03 test checks streamer==null without gating the read or observing worker exit, queue, native resources or callback count. Replacing Assert.Pass with Unity fake-null cannot establish reclamation.

**Change:** Synchronize stop with ownership transfer. Workers finishing after shutdown dispose their buffers and complete batches without updating abandoned queues/caches. Destroy configuration after its final consumer exits. Review the impact of Async's five-second main-thread wait. Timeout does not prove exit.

**Acceptance:** Reuse the gated read, check the Resident counterexample and retain Async behavior. Observe completion, release and absence of late business callbacks. Review synchronization and add focused controls for distinct success/cancel/error paths.

### R17-06 · P1 · Quick Start defaults fail on Windows

**New sample defect, reproduced in an independent clean host.**

[Generator:102](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Samples~/QuickStart/Editor/QuickStartDataGenerator.cs#L102) · [Default config:111](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/DynamicAtlasConfig.cs#L111) · [Demo:77](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Samples~/QuickStart/QuickStartDemo.cs#L77)

The generator forces Standalone BC7 and the host defaults to DXT5. Format checks correctly skipped all 30 images with no exportable textures. The demo creates its own default configuration, so changing only the host default to BC7 may still leave it inconsistent.

The idempotence check compares PNG contents and textureType but omits target override/format. Platform switches and corrected import settings can therefore skip necessary reimports.

**Change:** Give generator and demo one explicit source for required parameters and verify actual texture formats. Shared constants or arguments suffice. If cheaper, reimport generated sample textures each time while preserving unrelated user settings.

**Acceptance:** Follow the README in a new Standalone host without manual corrections, switch to Android and back, and verify generation/runtime settings agree. Align root and package README recommendations.

### R17-07 · P2 · Sample workload fails to trigger the promised repack

**New sample defect, reproduced in Editor and Windows Player.**

[QuickStartDemo:120](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Samples~/QuickStart/QuickStartDemo.cs#L120) · [TriggerRepackFill:168](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Samples~/QuickStart/QuickStartDemo.cs#L168)

The 16×16 PNGs use padding 4. On a 256 atlas, 15 images occupied 0.1318, dropping to 0.0879 after five releases. Loading 15 more reaches roughly 0.2197, below the 0.75 high watermark. Repacking also requires a later drop below the low watermark.

With the controlled DXT5 prerequisite, the unmodified sample passed checks 1–3 in Editor and Player. After ten seconds check 4 remained false and the final result was FAIL.

**Change:** Prefer Quick Start for init/load/display/release and verify repacking in existing Demo/tests. Update the README and PASS message. If retained in Quick Start, choose geometry, thresholds and release order that exercise the protocol. Reset old manager/Sprites before a repeat run.

**Acceptance:** First and second runs meet the actual documented scope. Demonstrate at least one completed repack with correct live display in the retained test or demo. Manual observation is acceptable. Simply dropping a failure or declaring a timeout successful cannot close this item.

### R17-08 · P2 · Official sample detection still uses the wrong name

**CO-08. Reproduced after importing the real Demo.**

[DynamicAtlasEditorService:109](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/DynamicAtlasEditorService.cs#L109)

officialSegment uses SampleDir (DynamicAtlasDemo) while Unity uses displayName (Dynamic Atlas Demo). Sample API reported isImported=true at Assets/Samples/CK Dynamic Atlas/0.2.0/Dynamic Atlas Demo, but FindImportedScenePath returned null.

**Change and verify:** Use official sample metadata/import path and support the legacy custom path. After UI import REST should return alreadyImported and open the same scene without copying again. Add a Quick Start MapSample route or explicitly report unsupported instead of defaulting to Full Demo.

### R17-09 · P2 · Mixed-format inputs can silently publish a partial dataset

**CO-06. Source evidence.**

[AtlasDataCompression:417](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L417)

A format mismatch warns and continues. When only some inputs match, the generator publishes a new manifest missing the rejected Sprites. Staging checks only written entries and cannot detect the omission.

**Change and verify:** Validate every intended input and report all errors. A mixed group must fail before replacement with existing outputs intact. Use fixed outputs without another pointer or a configurable silent exclusion. Include a mixture of valid and invalid inputs.

### R17-10 · P2 · Quick Start and Full Demo overwrite the same root manifest

**W-05 coexistence. Source and temporary-host generated output.**

[Quick Start generator:45](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Samples~/QuickStart/Editor/QuickStartDataGenerator.cs#L45) · [Compressor:143](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs#L143) · [Full Demo reader:179](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Samples~/DynamicAtlasDemo/Test/AtlasManagerTest.cs#L179)

Quick Start changes the atlas output directory but leaves manifestFileName unchanged. Execute overwrites the root StreamingAssets/AtlasManifest.txt. Full Demo then enumerates qs_* and looks under its own Atlas path. It also reads Atlas/<name>.txt without resolving the version directory, so even Full-only output may use an old index or miss the new one. Ignoring the root file in Git cannot isolate it at runtime.

**Change and verify:** Keep an index under each dataset. Point all consumers to their configured fixed directory. Generate Full→Quick and Quick→Full, run both samples, and regenerate one without altering the other's index/data.

## 4. Additional items

- Android cleanup uses StartsWith(fullManaged) without a directory separator, so SASManagedBackup shares the prefix. Validate normalized directory containment and define handling of corrupt/migrated tracking records. No destructive directory probe was run. [AtlasBuildPreprocess:101](https://github.com/CokeKnight2025/CK_DynamicAtlas/blob/bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasBuildPreprocess.cs#L101)
- Correct the delivery record's 41 tests, CO-08 closure and full Quick Start PASS. Actual counts were 39+4 with the findings above. Keep targeted behavior regressions. Manual checks can cover release failure, official imports and Quick Start.
- Native .so provenance/builds, from-zero LLM protocol, public pinned installation, CI and device release evidence remained outstanding. These exceed the two manual checks previously listed.

## 5. Original six objectives

| Objective | Second review |
|---|---|
| Open-source readiness | Version aligned at 0.2.0, independent host and Windows build demonstrated. Release blockers, Android verification and native provenance remain. |
| Usability | Default Quick Start fails on a clean Windows host. Fix config alignment, actionable input errors and official sample detection. |
| Modularity | Independent host supports core/optional UnitySkills separation. Duplicated version resolution caused path/cache drift. Use fixed dataset paths and shared completeness semantics across Editor/Runtime/Samples. |
| Lite/Full samples | Quick Start now exists with 72 files totaling 34,855 bytes including code/meta, and 30 PNGs around 5 KB independent of Full art. Footprint improvement is real. Runtime completion and coexistence remain open. |
| One-file LLM installation | Full E2E still undelivered. Current guide assumes host tooling. Quick Start routing, first configuration and machine-readable failures need work. |
| Unit testing | 39 EditMode and four PlayMode cases, stream/clock doubles, meaningful R-05 improvement. Prioritize core behavior assertions. Use manual or automated checks per §0.4 for fixed output, platform reads and sample flows. Retire obsolete version-transaction tests. |

## 6. Implementation order and re-review

All batches belong to one fix release. P2 is included. Intermediate verification can be split, with final acceptance covering all batches.

1. Remove version management. Close R17-01/02/03/10 and Android cleanup through fixed directories, per-dataset indexes, offline replacement, completeness state and matching platform reads. Remove pointers, retention, hot switching and compatibility fallback.
2. Close R17-04/05/09 with enforceable manifest integrity, safe ranges, ownership transfer and failure notification.
3. Close R17-06/07/08 by running the real README path in a clean host: official import, default generation, first and repeated runs, and both samples together.
4. Reuse existing tests, adding only targeted checks that detect critical input/resource errors. Accept relevant manual records or source review for the rest. Report skips and zero discovery accurately.
5. At a pinned new SHA, consolidate package tests, default independent-host setup, Windows build/run and Android device icon/load checks. Share evidence and hand off missing environments as pending. Outstanding original features remain separately tracked.

**Decision at this baseline:** withhold RC/full-delivery sign-off and accept the verified improvements. Resolve known issues with fewer mechanisms and use risk-appropriate tests, manual acceptance and source review.
