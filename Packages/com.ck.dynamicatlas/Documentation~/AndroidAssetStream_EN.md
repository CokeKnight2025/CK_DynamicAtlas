# Reading atlas data from an Android APK

The atlas index gives the offset and byte count for each image. To display a coin, the reader seeks to the coin's offset and reads that range. Desktop and Editor builds use C# FileStream. On Android the file is packaged inside the APK, so `libAndroidAssetStream.so` gives C# access to Android's asset reader.

The build puts each payload at `SASManaged/<dataset>/<atlas>.sasdata.mp4`. The suffix keeps APK packaging from compressing the payload a second time. The data is still atlas data. Decompression, atlas placement and Sprite creation happen above the reader.

## Reimplementing the native reader

The repository includes CK's compiled libraries for two architectures. The original native sources and build scripts are unavailable. A replacement must preserve the exported names, C calling convention and parameter types in the [Unity bindings](../Runtime/StreamingAssetStream/StreamingAssetStream.cs).

| Export | Contract |
| --- | --- |
| `JNI_OnLoad` | Save the JavaVM when Android loads the library so initialization can obtain the current thread's JNI environment. |
| `AndroidStream_Init` | Receive a global Java AssetManager reference on Unity's main thread. Convert it with `AAssetManager_fromJava`. |
| `AndroidStream_Open` | Take a path relative to the APK's assets directory. Open it with `AAssetManager_open`. Each successful call returns its own handle. Return null on failure. |
| `AndroidStream_Read` | Read up to the requested number of bytes into the caller's buffer. Return bytes actually read, including short reads and zero at end of file. |
| `AndroidStream_Seek` | Use `AAsset_seek64` with origins 0, 1 or 2 for start, current position or end. Return the new position or −1 on failure. Offsets and results are 64-bit on both architectures. |
| `AndroidStream_GetLength` | Return the 64-bit file length from `AAsset_getLength64`. |
| `AndroidStream_Close` | Close this handle. Other concurrent readers keep their own handles. |

Link the Android NDK's system `libandroid` and build a library with the same name for both `armeabi-v7a` and `arm64-v8a`. Trial builds with NDK 23.1 were checked against the shipped exports and the Android functions they call. Before replacing the binaries, use a file with known contents on a device to check partial reads, forward and backward seeks, EOF and a missing file. Finish by displaying a known icon in an Android Player. [Android asset API](https://developer.android.com/ndk/reference/group/asset)
