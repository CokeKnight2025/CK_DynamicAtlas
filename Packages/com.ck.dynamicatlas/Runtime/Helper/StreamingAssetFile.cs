using System;
using System.IO;
using UnityEngine;

namespace CK.Helper
{
/// <summary>
/// StreamingAssets 文件同步管理工具
/// 注意：参数请务必传入相对于 StreamingAssets 的【相对路径】，例如 "Atlas/myAtlas.txt"
/// </summary>
public static class StreamingAssetFile
{
    /// <summary>
    /// 检查文件是否存在 (全平台同步)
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
                    inputStream.Call("close"); // 记得关闭流，防止句柄泄漏
                    return true;
                }
                return false;
            }
        }
        catch (Exception)
        {
            // open 方法如果找不到文件，Java 会抛出 FileNotFoundException，直接捕获即可
            return false;
        }
#endif
    }

    /// <summary>
    /// 读取全部文本内容 (全平台同步)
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
    /// 读取全部字节数组 (全平台同步)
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
        // ！！！严正警告！！！
        // 在 Android 平台上通过 JNI 跨语言层同步拷贝 byte[] 会造成严重的性能瓶颈和 GC 卡顿。
        // 既然你架构中已经存在“流式加载接口”，请在 Android 端将 .bin 二进制文件交给你的流式接口处理！
        // 如果你的业务必须在这里同步拿到 byte[]，建议在启动时将其从 APK 拷贝到 persistentDataPath，然后再用原生 File 读取。
        
        Debug.LogError("[StreamingAssetFile] 不建议在 Android 平台使用 JNI 同步读取二进制字节流！请走流式加载接口。");
        throw new NotSupportedException("Android does not support synchronous ReadAllBytes via JNI for performance reasons.");
#endif
    }

    /// <summary>
    /// 读取文本的所有行 (全平台同步)
    /// </summary>
    public static string[] ReadAllLines(string relativePath)
    {
        if (!Exists(relativePath))
        {
            Debug.LogError($"[StreamingAssetFile] 文件不存在: {relativePath}");
            return new string[0]; // 返回空数组防止空引用异常
        }

#if UNITY_EDITOR || !UNITY_ANDROID
        string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
        return File.ReadAllLines(absolutePath);
#else
        // Android 平台：复用最高效的 ReadAllText (只跨越1次JNI边界)
        string fullText = ReadAllText(relativePath);
        
        if (string.IsNullOrEmpty(fullText))
        {
            return new string[0];
        }

        // 兼容 Windows(\r\n), Mac(\r), Linux/Android(\n) 的所有换行符
        // 使用 StringSplitOptions.None 保持行为与 File.ReadAllLines 一致（保留空行）
        return fullText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
#endif
    }
}
}
