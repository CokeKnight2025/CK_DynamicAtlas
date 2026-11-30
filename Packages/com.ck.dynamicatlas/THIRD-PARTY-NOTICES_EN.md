# Third-Party Software Notices

This package contains third-party software and sample assets licensed under their respective open-source or public-domain terms.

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
* File: `Runtime/Plugins/LZ4/K4os.Compression.LZ4.dll`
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

### Original LZ4 library

K4os ports the LZ4 compression library to C#. The [upstream library notice](https://github.com/MiloszKrajewski/K4os.Compression.LZ4/blob/1.3.8/orig/lib/LICENSE) is reproduced below.

LZ4 Library
Copyright (c) 2011-2016, Yann Collet
All rights reserved.

Redistribution and use in source and binary forms, with or without modification,
are permitted provided that the following conditions are met:

* Redistributions of source code must retain the above copyright notice, this
  list of conditions and the following disclaimer.

* Redistributions in binary form must reproduce the above copyright notice, this
  list of conditions and the following disclaimer in the documentation and/or
  other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR
ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
(INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON
ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

---

## 3. Kenney Game Assets (Demo sample sprites)
* Source URL: https://kenney.nl/assets
* License: Creative Commons Zero (CC0) / Public Domain
* Usage: optional Quick Start and Dynamic Atlas Demo samples

Quick Start uses the [Kenney Emotes Pack](https://kenney.nl/assets/emotes-pack). The Full Demo includes original License.txt files for each artwork group, including [Mobile Controls](https://kenney.nl/assets/mobile-controls). The artwork is CC0. Some button designs identify specific products, whose trademarks remain with their owners. [CC0 terms](https://creativecommons.org/publicdomain/zero/1.0/legalcode)

---

## Android native asset reader (project code)

CK confirms authorship of both Android binaries, which are distributed under the project’s Mulan PSL v2 license. The repository ships the two architecture builds. Rebuilding them from this repository requires the original native source and build scripts, which are currently unavailable.

* Files:
  - `Runtime/StreamingAssetStream/Plugins/Android/armeabi-v7a/libAndroidAssetStream.so`
  - `Runtime/StreamingAssetStream/Plugins/Android/arm64-v8a/libAndroidAssetStream.so`
* ABI: `armeabi-v7a`, `arm64-v8a`
* SHA-256:
  - `armeabi-v7a`: `0F5FE3885C4D0EF6E53ED5D5574FA14EE4A6D73EE2DDE93747D9F3B182EB9E07`
  - `arm64-v8a`: `F1EA5BFBBA8707619BFDA6477182202E9D2A97CB79BE8DBBBC33774CC96961A0`
