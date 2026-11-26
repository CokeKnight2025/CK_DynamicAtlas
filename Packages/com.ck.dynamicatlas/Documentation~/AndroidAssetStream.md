# Android 怎么读取图集文件

比如背包要显示一张金币图标，图集索引已经记下它的数据从文件的哪个位置开始、占多少字节。游戏可以直接跳到那个位置，只读需要的这一段。编辑器和桌面端用 C# 的 `FileStream`。在 Android 上，文件放在 APK 里面，`libAndroidAssetStream.so` 帮 C# 调用 Android 自带的读文件接口。

构建时，图集数据会放到 `SASManaged/<数据集>/<图集名>.sasdata.mp4`。这里的 `.mp4` 后缀用来避免 APK 打包时再次压缩，内容仍是图集数据。读取库只交付字节，解压、摆放图片和创建 Sprite 都由上层处理。

## 如果以后需要重写

[Unity 端的调用代码](../Runtime/StreamingAssetStream/StreamingAssetStream.cs) 给出了完整的参数类型。现有两个库来自项目作者 CK，原生源码暂未收录。替代实现需要导出以下函数，保留这些名字和 C 调用方式。

| 函数 | 约定 |
|---|---|
| `JNI_OnLoad` | Android 加载库时保存 JavaVM。后续初始化需要它取得当前线程的 JNI 环境。 |
| `AndroidStream_Init` | Unity 在主线程传入 Java AssetManager 的全局引用。用 `AAssetManager_fromJava` 转为可供原生代码使用的管理器。 |
| `AndroidStream_Open` | 接收 APK 的 assets 目录下的相对路径。用 `AAssetManager_open` 打开，每次返回一个独立的文件句柄，失败返回空。 |
| `AndroidStream_Read` | 把指定字节数读入调用方提供的缓冲区，返回实际读到的数量。遇到文件末尾可以少读，读完返回 0。 |
| `AndroidStream_Seek` | 用 `AAsset_seek64` 从文件开头、当前位置或末尾跳转（依次为 0、1、2），返回新位置，失败返回负值。偏移和结果在两种 CPU 上都是 64 位。 |
| `AndroidStream_GetLength` | 用 `AAsset_getLength64` 返回文件的总字节数，同样使用 64 位。 |
| `AndroidStream_Close` | 用 `AAsset_close` 释放这一次打开的句柄。其他并行读取使用各自的句柄。 |

用 Android NDK 链接系统的 `libandroid`，分别生成 `armeabi-v7a` 和 `arm64-v8a` 的同名库。本项目已用 NDK 23.1 按这些约定试编了两个架构，并核对了它们与现有库的导出名称和调用的 Android 函数。替换包内文件前，还要在设备上用已知字节的文件核对分段读取、前后跳转、文件末尾和打开不存在的文件，最后在 Android Player 里实际显示一张图。[Android 官方接口说明](https://developer.android.com/ndk/reference/group/asset)
