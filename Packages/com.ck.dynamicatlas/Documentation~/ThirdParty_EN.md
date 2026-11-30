# Third-Party and Path Audit

This document records the third-party components and binary paths that are shipped with the package and that must be traceable for audit purposes.

## 1. Package-level paths

- `Packages/com.ck.dynamicatlas/Runtime/Plugins/LZ4/K4os.Compression.LZ4.dll`
- `Packages/com.ck.dynamicatlas/Runtime/StreamingAssetStream/Plugins/Android/armeabi-v7a/libAndroidAssetStream.so`
- `Packages/com.ck.dynamicatlas/Runtime/StreamingAssetStream/Plugins/Android/arm64-v8a/libAndroidAssetStream.so`
- `Packages/com.besty.unity-skills@8e367c5ff4/`
- `Packages/com.ck.dynamicatlas/Samples~/DynamicAtlasDemo/Atlas/` (Kenney CC0 demo assets)

## 2. Third-party inventory

### 2.1 K4os.Compression.LZ4
- Purpose: runtime LZ4 compression and decompression for atlas payloads.
- Source: https://github.com/MiloszKrajewski/K4os.Compression.LZ4
- License: MIT
- Assembly version: 1.3.8.0
- SHA-256: `2C921B60A1028A6548D102398E3547D63B96539F58FF652E786B674397D39760`

### 2.2 Android native plugin
- Purpose: Android `AssetManager`-backed streaming access for `StreamingAssetStream`.
- ABI: `armeabi-v7a`, `arm64-v8a`
- SHA-256:
  - `armeabi-v7a`: `0F5FE3885C4D0EF6E53ED5D5574FA14EE4A6D73EE2DDE93747D9F3B182EB9E07`
  - `arm64-v8a`: `F1EA5BFBBA8707619BFDA6477182202E9D2A97CB79BE8DBBBC33774CC96961A0`
- Known limitation: no upstream native source tree, NDK build config, or reproducible provenance file is present in the repository. This is recorded as a known limitation and must be resolved before a full source-level audit is possible.

### 2.3 Kenney demo assets
- Purpose: sample sprites used only under the optional Demo.
- Source: https://kenney.nl/assets
- License: CC0 / Public Domain
- Scope: sample-only; not part of the runtime package core.

### 2.4 UnitySkills
- Purpose: editor-side automation package embedded for local tooling.
- Source repository: https://github.com/Besty0728/Unity-Skills
- Embedded revision: `8e367c5ff4`
- License: MIT
- Package metadata SHA-256: `C455660C3EBE177DAAF08B8FA44AC0EDAE52D3D04FDED9111A3F7BA424A682D0` for `package.json`

### 2.5 guillotiere
- Purpose: packer algorithm basis used by the runtime atlas allocator.
- Source: https://github.com/nical/guillotiere
- License: MIT
- Notes: already declared in the package-level notice; this is an algorithmic dependency rather than an embedded binary artifact.

## 3. Known limitations

- The Android `.so` modules are present and hash-verified, but their upstream source tree and native build provenance are not included in this repository.
- The package embeds an editor toolchain dependency (`UnitySkills`) but does not ship the corresponding full source provenance bundle in the package root.
- If a strict source-audit gate is required, the repository must add the native build scripts and a reproducible provenance document before claiming full source-level traceability.

## 4. Verification status

The hashes above were verified against the current working tree on 2026-09-08 using the repository file contents and SHA-256 hashing. The native Android plugins and LZ4 DLL are present and traceable to their binary artifacts, while the source provenance for the Android `.so` remains a documented limitation.