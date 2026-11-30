# P0 development handbook for coordinating CK Dynamic Atlas sessions

> This handbook is the controlling record for the coordinator and workers.
> Read the relevant work package before starting. Submit evidence under the acceptance protocol. The coordinator reviews the result and marks completion.
> September 7, 2026. Baseline ee171744 on UPM_Test, package com.ck.dynamicatlas 0.1.0, Unity 2022.3.62f3.

## 0. Operating principles

1. Claim one package at a time and submit it for acceptance before proceeding.
2. Give each package one owner. File locks below prevent concurrent edits to the same files.
3. Preserve packing, streaming and repack semantics. Limit changes to boundary checks and injection points.
4. Supply compilation, test or build evidence for completion.
5. Update this document's status table and the unreleased changelog.

## 1. Environment

- Discover the UnitySkills REST port. Try Invoke-RestMethod on http://localhost:8090/health, then 8091–8100. The service had previously run on 8091 in bypass mode.
- Use Invoke-RestMethod or the actual C:\Windows\System32\curl.exe. Invoke-WebRequest and the old PowerShell curl alias can block on a script-risk prompt.
- Verify the rebuilt Library/ScriptAssemblies DLL timestamp. A REST response may contain stale data if the server hangs.
- Clean host: use %TEMP%/DA_CleanHost with a file: package dependency and ProjectVersion.txt. Run Unity.exe -batchmode -quit -nographics -projectPath ... -logFile build.log. Require successful batch exit, return code 0 and no error CS entries. Exception in a Test Framework filename does not establish a failure.
- Use server validation for arguments. console_get_logs takes type/limit. Use ?mode=dryRun for allowedParams on first use.
- Resolved test tools: com.unity.test-framework 1.4.6 and com.unity.ext.nunit 2.0.3.

## 2. Baseline already checked by the coordinator

### Complete

| Item | Evidence |
| --- | --- |
| Phase A, W-02 core independence | Bridge compiled without errors. All seven skills remained available. Clean host without UnitySkills compiled six core assemblies, excluded the bridge and exited 0. |
| DynamicAtlasEditorService | PackageInfo paths/versions, conflict-preserving sample import, per-entry generation checks, dirty scene guard and installation verification. |
| Phase C (partial) | Core Editor/DynamicAtlas/AtlasBuildPreprocess.cs exists. AtlasDataCompression.Execute() returns bool. Removed old sample build hook. |

### Outstanding at planning time

- Phase B (W-01) was at 0%, with no test assembly or case.
- Complete Phase C: C3 atomic writes, C4 incremental Android conversion and C6 Player acceptance.
- Phase D: R-01/R-02 fixes after T1 test assemblies.
- Phase E: third-party/path inventory. Phase F: integration and closeout.

## 3. Work packages

Each work package has one role, file lock, dependency set and acceptance criteria.

---

### T1: test baseline (TESTER)

- Establish discoverable, runnable NUnit assemblies and minimal fixtures.
- Exclusive files: Packages/com.ck.dynamicatlas/Tests/**.
- Dependencies: none.
- Deliverables:
  1. Tests/Editor/CK.DynamicAtlas.Tests.Editor.asmdef for Editor only. Reference CK.DynamicAtlas.Editor, CK.DynamicAtlas.Runtime, CK.RuntimePacker, UnityEditor.TestRunner and UnityEngine.TestRunner.
  2. Tests/Runtime/CK.DynamicAtlas.Tests.Runtime.asmdef for PlayMode, referencing CK.DynamicAtlas.Runtime, CK.RuntimePacker and UnityEngine.TestRunner.
  3. Tests/Fixtures with deterministic generated texture bytes and manifests, independent of Samples and Kenney assets.
  4. Initially passing packing contracts for disjoint in-bounds rectangles and occupancy matching allocation area.
- Acceptance: both test DLLs exist in Library/ScriptAssemblies. test_discover_start or Test Runner discovers nonzero cases, and all packing contracts pass.
- R-01/R-02 reproducers belong to T3. Runtime code is outside T1.

---

### T2: test seams (TESTER, optionally continuing from T1)

- Inject controllable dependencies for reproducible defects while preserving default runtime behavior.
- Files: new interfaces and minimal injection points under Runtime/DynamicAtlas/Scripts/, plus Tests/**.
- Depends on T1.
- See the [T2 specification](task-packages/T2-测试替身边界_EN.md) for IAtlasClock, IStreamingSource, exact injection points and acceptance.
- Preserve default paths and the existing AtlasManager design.

---

### T3: defect reproducers (TESTER)

- Write minimal cases failing before the fix for R-01, R-02, R-04, R-05 and R-07.
- Files: Tests/**.
- Depends on T1 and T2.
- Initially apply [Ignore("known-issue R-0x")] to each reproducer and document the expected failure. The fixer removes the annotation with the corresponding fix.
- Mapping:
  - R-01: ResidentBytesStreamer immediately evicts despite autoReleaseSeconds>0 because _releaseTicks was never assigned.
  - R-02: AtlasManager.Init receives nondefault settings, but loader and streamers read Default, producing inconsistent padding/paths.
  - R-04: reject truncated files, corrupt LZ4 and invalid ranges before accepting pixels.
  - R-05: cancel after queueing, before packing. A later allocation is left unowned.
  - R-07: compare an invalid/stale GuillotierePacker.Free handle against RectPacker.Free validation.
- Cases must compile. The coordinator samples one enabled reproducer to verify failure. With ignores restored, the suite runs nonzero cases and passes.

---

### F1: R-01/R-02 fixes (FIXER)

- Fix the two blocking runtime defects.
- Files: ResidentBytesStreamer.cs, AtlasManager.cs, AtlasDataLoader.cs and AsyncPaddedStreamer.cs under Runtime/DynamicAtlas/Scripts.
- Depends on T1. Coordinate enabling cases with T3.
- Changes:
  - R-01: convert autoReleaseSeconds to _releaseTicks during ResidentBytesStreamer.Init and address the cache race.
  - R-02: snapshot cfg on the main thread in AtlasManager.Init and pass it to the loader and both streamers. Use Default only at the outer Init boundary.
- Acceptance: formerly ignored R-01/R-02 cases pass, other tests stay green and core compilation is clean.

---

### C1: build commits and incremental Android conversion (BUILDER)

- Complete Phase C atomic writes and incremental conversion.
- Files: Editor/DynamicAtlas/AtlasBuildPreprocess.cs and AtlasDataCompression.cs.
- Dependencies: none beyond the completed portion of Phase C.
- Changes:
  - C3: stage compression in Temp/DynamicAtlasBuild_<guid>. Validate offsets, lengths and nonempty files before replacing StreamingAssets. Return structured failure and preserve old outputs on validation failure.
  - C4: convert SASManaged incrementally from the current manifest. Preserve files outside its ownership.
- Acceptance: simulate missing sources/compression failure. Old outputs survive and generated is false. The normal path produces correct files and core compiles without errors.

---

### C2: Player build acceptance (BUILDER)

- Verify builds in a clean project without imported samples.
- Files: temporary project/configuration only.
- Depends on C1.
- Use minimal art and enableBuildPreprocess. Build Windows, and Android if the SDK is available. Verify generated .sasdata and Android SASManaged/*.sasdata.mp4.
- Require a successful build with verifiable SAS entries, plus a failure case that aborts without a false-success Player.

---

### E1: third-party and path inventory (AUDITOR)

- Cover the inventory portion of W-06-P0/W-07-P0. Native source reconstruction is outside this task.
- Files: root and package THIRD-PARTY-NOTICES.md plus a new Documentation~/ThirdParty.md.
- Dependencies: none.
- Record UnitySkills MIT attribution (Besty0728/CoplayDev, 8e367c5ff4), verify Kenney CC0, record the LZ4 DLL version/origin/SHA-256 and Android ARM64/ARMv7 ABI/hashes/provenance assumptions. Document missing sources.
- Acceptance: binaries and notices traceable by version, source and hash. Explicitly list unresolved provenance.

---

### X1: closeout (INTEGRATOR, coordinator or final session)

- Deliver Phase F.
- Depends on acceptance of T1–T3, F1, C1, C2 and E1.
- Align unityRelease with Collections 2.6.6 (2022.3.20f1, tested on 62f3). Replace the README's <your-org> placeholder, check GBK encoding issues, finish Phase C changelog and update Copilot instructions if bridge paths changed.

---

## 4. Dependencies and order

```
T1 ──► T2 ──► T3 ──► (coordinate enabling cases) ──► F1 ─┐
                                                ├──► X1
C1 ──► C2 ────────────────────────────────────┤
E1 ───────────────────────────────────────────┘
```

- First group: T1, C1 and E1 may proceed independently under separate file locks.
- Second: T2 after T1, C2 after C1.
- Third: T3 after T2. F1 depends on T1 and coordinates test enabling with T3.
- Finish with X1.

## 5. Acceptance protocol

1. Trigger compilation, confirm the relevant DLL timestamp changed and check the Console for errors.
2. Supply test results, build logs or artifact paths corresponding to the acceptance criteria.
3. Update the status and a short evidence statement in §6.
4. Update the unreleased changelog where applicable.
5. Append one row to the [progress log](plan_EN.md).
6. The coordinator reviews completion and spot-checks evidence.

## 6. Status record

| Package | Role | Status | Evidence | Session |
| --- | --- | --- | --- | --- |
| Phase A | — | Complete | Clean bridge compile and clean-host rc=0. | Complete |
| Phase C (partial) | — | Partial | Core hook added and Execute returns bool. | Complete |
| T1 | TESTER | Complete | Editor and Runtime test assemblies compiled. Smoke 4/4, RectPacker 5/5 and GuillotierePacker 5/5. | TESTER-session |
| T2 | TESTER | Complete | Runtime.dll recompiled at 21:04. IAtlasClock, IStreamingSource and DefaultStreamingSource added. InjectionSmokeTests 5/5, EditMode 239/239. | TESTER-session |
| T3 | TESTER | Complete | Clock/stream doubles and ten ignored reproducers. Enabling R-01 produced two expected failures. With ignores, 19/29 passed, zero failed. | TESTER-session |
| F1 | FIXER | Complete | _releaseTicks initialized, config snapshot propagated. Enabled R-01/R-02 and checked instance configuration. Clean compile, 2/2 in each pair, 242/249 overall with one unrelated UnitySkills failure. | FIXER-session |
| C1 | BUILDER | Complete | Staged, validated commits and manifest-owned Android synchronization. All 150 unchanged outputs skipped. Missing sources preserved files and index timestamp, leaving no staging residue. Clean compile, smoke 4/4. | BUILDER-session |
| C2 | BUILDER | Complete | Clean host, three generated BC7 images, empty scene, preprocessing enabled. Windows rc=0, TestAtlas.sasdata and AtlasManifest.txt present, three entries totaling 229 bytes. Removing Assets/Atlas produced BuildFailedException ("Target folder not found"), Result: Failure and no false-success executable. Android rc=0 with assets/SASManaged/Atlas/TestAtlas.sasdata.mp4 byte-identical at 229 B. No staging residue. | BUILDER-session (C2) |
| E1 | AUDITOR | Unstarted | — | Unclaimed |
| CO fixes | FIXER | Complete | CO-01–10 recorded closed. EditMode 41/41, PlayMode 4/4, manual nodes 4-1–4-5 passed on Owner recheck September 10. [Fix report](../03-验收与修复/2026-09-10-修复完成报告_EN.md) | FIXER-session |
| X1 | INTEGRATOR | Complete, pending manual commit review | September 11 RC decision. Cleaned leftovers, extracted DelayedStreamingSource, completed 0.2.0 docs and local unpushed v0.2.0 tag. Clean-host and post-fix Windows/Android builds remain Owner checks. | Coordinator |

## 7. Outside this P0 round

- Remaining W-04 cancellation/repack/handle fixes and Dispose semantics move to P1.
- W-05 Quick Start/Full Demo split with selected Kenney art moves to P1.
- W-06 complete LLM_INSTALL E2E, W-07 native source provenance, W-08 documents and W-09 release/performance evidence move to P1.
- Packing algorithm behavior changes are excluded.
