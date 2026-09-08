# Third-Party Software Notices

This project contains third-party software, embedded tooling, and sample assets licensed under their respective open-source or public-domain terms.

## 1. guillotiere (Rust original implementation)
* URL: https://github.com/nical/guillotiere
* License: MIT

The runtime packer implementation uses the guillotiere algorithm design as the core allocation strategy. The upstream project is the canonical implementation by Nicolas Silva.

Copyright (c) 2019 Nicolas Silva

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
the Software, and to permit persons to whom the Software is furnished to do so,
subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS
FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

---

## 2. K4os.Compression.LZ4
* File: `Packages/com.ck.dynamicatlas/Runtime/Plugins/LZ4/K4os.Compression.LZ4.dll`
* Source URL: https://github.com/MiloszKrajewski/K4os.Compression.LZ4
* License: MIT
* Assembly version: 1.3.8.0
* SHA-256: `2C921B60A1028A6548D102398E3547D63B96539F58FF652E786B674397D39760`

This DLL is used for compressed atlas payload encoding/decoding in the runtime packer pipeline.

Copyright (c) 2017 Milosz Krajewski

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

---

## 3. Kenney Game Assets (Demo sample sprites)
* Source URL: https://kenney.nl/assets
* License: Creative Commons Zero (CC0) / Public Domain
* Usage: optional Demo sample only

The demo sample bundles Kenney game-icon sprites used solely as test/demo textures. These assets are released under CC0; no attribution is required. They are not part of the core library and are only included in the optional sample.

---

## 4. UnitySkills (embedded editor automation package)
* Path: `Packages/com.besty.unity-skills@8e367c5ff4/`
* Source repository: https://github.com/Besty0728/Unity-Skills
* Embedded revision: `8e367c5ff4`
* License: MIT (declared in package metadata via `licensesUrl` and package author metadata)
* SHA-256: `C455660C3EBE177DAAF08B8FA44AC0EDAE52D3D04FDED9111A3F7BA424A682D0` for `package.json`

This project embeds the UnitySkills editor automation package for local tool integration. It is used as a development-time automation dependency and is not part of the runtime atlas engine.

---

## 5. Android native asset-stream library (known limitation)
* Files:
  - `Packages/com.ck.dynamicatlas/Runtime/StreamingAssetStream/Plugins/Android/armeabi-v7a/libAndroidAssetStream.so`
  - `Packages/com.ck.dynamicatlas/Runtime/StreamingAssetStream/Plugins/Android/arm64-v8a/libAndroidAssetStream.so`
* ABI: `armeabi-v7a`, `arm64-v8a`
* SHA-256:
  - `armeabi-v7a`: `0F5FE3885C4D0EF6E53ED5D5574FA14EE4A6D73EE2DDE93747D9F3B182EB9E07`
  - `arm64-v8a`: `F1EA5BFBBA8707619BFDA6477182202E9D2A97CB79BE8DBBBC33774CC96961A0`

Known limitation: the repository does not contain the upstream native C/C++ source, NDK build scripts, or reproducible build instructions for these two binaries. The binary is therefore recorded as a source-unknown Android plugin until a full provenance package is supplied. This is a documented limitation and not a claim of undisclosed origin.