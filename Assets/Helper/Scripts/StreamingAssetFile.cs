using System;
using System.IO;
using UnityEngine;

namespace CK.Helper
{
    /// <summary>
    /// StreamingAssets 文件同步读取工具类。
    /// 注意：所有流传输的资源都存放在 StreamingAssets 的相对路径下，例如 "Atlas/myAtlas.txt"。
    /// </summary>
    public static class StreamingAssetFile
    {
        /// <summary>
        /// 判断文件是否存在（全平台同步）。
        /// </summary>
        public static bool Exists(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return false;

#if UNITY_EDITOR || !UNITY_ANDROID
            string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
            return File.Exists(absolutePath);
#else
            // Android 平台通过原生 AssetManager 检查
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var assetManager = activity.Call<AndroidJavaObject>("getAssets"))
                using (var inputStream = assetManager.Call<AndroidJavaObject>("open", relativePath))
                {
                    if (inputStream != null)
                    {
                        inputStream.Call("close"); // 记得关闭流，防止资源泄漏
                        return true;
                    }
                    return false;
                }
            }
            catch (Exception)
            {
                // open 失败时（文件不存在）Java 会抛出 FileNotFoundException，直接捕获即可
                return false;
            }
#endif
        }

        /// <summary>
        /// 读取全部文本内容（全平台同步）。
        /// </summary>
        public static string ReadAllText(string relativePath)
        {
            if (!Exists(relativePath))
            {
                Debug.LogError($"[StreamingAssetFile] 文件不存在: {relativePath}");
                return string.Empty;
            }

#if UNITY_EDITOR || !UNITY_ANDROID
            string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
            return File.ReadAllText(absolutePath);
#else
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var assetManager = activity.Call<AndroidJavaObject>("getAssets"))
                using (var inputStream = assetManager.Call<AndroidJavaObject>("open", relativePath))
                {
                    // 使用 Scanner 直接读取 InputStream 内容
                    using (var scanner = new AndroidJavaObject("java.util.Scanner", inputStream, "UTF-8"))
                    {
                        scanner.Call<AndroidJavaObject>("useDelimiter", "\\A");
                        string text = scanner.Call<bool>("hasNext") ? scanner.Call<string>("next") : string.Empty;
                        inputStream.Call("close");
                        return text;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[StreamingAssetFile] ReadAllText Failed: {ex}");
                return string.Empty;
            }
#endif
        }

        /// <summary>
        /// 读取全部字节内容（全平台同步）。
        /// </summary>
        public static byte[] ReadAllBytes(string relativePath)
        {
            if (!Exists(relativePath))
            {
                Debug.LogError($"[StreamingAssetFile] 文件不存在: {relativePath}");
                return null;
            }

#if UNITY_EDITOR || !UNITY_ANDROID
            string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
            return File.ReadAllBytes(absolutePath);
#else
            // 警告：性能瓶颈！
            // 在 Android 平台，通过 JNI 同步读取大文件为 byte[] 会面临严重的性能瓶颈和 GC 压力。
            // 虽然此功能已经存在（"正式"加载接口），但对于 Android 端 .bin 等大文件，应使用"流式"接口处理。
            // 如果业务端确实需要同步拿到 byte[]，建议先将文件从 APK 解压到 persistentDataPath，然后再走原生 File 读取。

            Debug.LogError("[StreamingAssetFile] 不建议在 Android 平台使用 JNI 同步读取大文件为字节数组，请改用流式加载接口。");
            throw new NotSupportedException("Android does not support synchronous ReadAllBytes via JNI for performance reasons.");
#endif
        }

        /// <summary>
        /// 读取文本为行数组（全平台同步）。
        /// </summary>
        public static string[] ReadAllLines(string relativePath)
        {
            if (!Exists(relativePath))
            {
                Debug.LogError($"[StreamingAssetFile] 文件不存在: {relativePath}");
                return new string[0]; // 返回空数组防止调用方异常
            }

#if UNITY_EDITOR || !UNITY_ANDROID
            string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
            return File.ReadAllLines(absolutePath);
#else
            // Android 平台先读取全部文本（只跨越1次JNI边界）
            string fullText = ReadAllText(relativePath);

            if (string.IsNullOrEmpty(fullText))
            {
                return new string[0];
            }

            // 兼容 Windows(\r\n), Mac(\r), Linux/Android(\n) 三种换行符
            // 使用 StringSplitOptions.None 保持与 File.ReadAllLines 一致（保留空行）
            return fullText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
#endif
        }
    }
}