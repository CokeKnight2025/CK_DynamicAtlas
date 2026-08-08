using System;
using System.IO;
using UnityEngine;

namespace CK.Helper
{
/// <summary>
/// StreamingAssets �ļ�ͬ����������
/// ע�⣺��������ش�������� StreamingAssets �ġ����·���������� "Atlas/myAtlas.txt"
/// </summary>
public static class StreamingAssetFile
{
    /// <summary>
    /// ����ļ��Ƿ���� (ȫƽ̨ͬ��)
    /// </summary>
    public static bool Exists(string relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return false;

#if UNITY_EDITOR || !UNITY_ANDROID
        string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
        return File.Exists(absolutePath);
#else
        // Android ƽ̨ͨ��ԭ�� AssetManager ���
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var assetManager = activity.Call<AndroidJavaObject>("getAssets"))
            using (var inputStream = assetManager.Call<AndroidJavaObject>("open", relativePath))
            {
                if (inputStream != null)
                {
                    inputStream.Call("close"); // �ǵùر�������ֹ���й©
                    return true;
                }
                return false;
            }
        }
        catch (Exception)
        {
            // open ��������Ҳ����ļ���Java ���׳� FileNotFoundException��ֱ�Ӳ��񼴿�
            return false;
        }
#endif
    }

    /// <summary>
    /// ��ȡȫ���ı����� (ȫƽ̨ͬ��)
    /// </summary>
    public static string ReadAllText(string relativePath)
    {
        if (!Exists(relativePath))
        {
            Debug.LogError($"[StreamingAssetFile] �ļ�������: {relativePath}");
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
                // ʹ�� Scanner ֱ�Ӷ�ȡ InputStream ����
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
    /// ��ȡȫ���ֽ����� (ȫƽ̨ͬ��)
    /// </summary>
    public static byte[] ReadAllBytes(string relativePath)
    {
        if (!Exists(relativePath))
        {
            Debug.LogError($"[StreamingAssetFile] �ļ�������: {relativePath}");
            return null;
        }

#if UNITY_EDITOR || !UNITY_ANDROID
        string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
        return File.ReadAllBytes(absolutePath);
#else
        // �������������棡����
        // �� Android ƽ̨��ͨ�� JNI �����Բ�ͬ������ byte[] ��������ص�����ƿ���� GC ���١�
        // ��Ȼ��ܹ����Ѿ����ڡ���ʽ���ؽӿڡ������� Android �˽� .bin �������ļ����������ʽ�ӿڴ�����
        // ������ҵ�����������ͬ���õ� byte[]������������ʱ����� APK ������ persistentDataPath��Ȼ������ԭ�� File ��ȡ��
        
        Debug.LogError("[StreamingAssetFile] �������� Android ƽ̨ʹ�� JNI ͬ����ȡ�������ֽ�����������ʽ���ؽӿڡ�");
        throw new NotSupportedException("Android does not support synchronous ReadAllBytes via JNI for performance reasons.");
#endif
    }

    /// <summary>
    /// ��ȡ�ı��������� (ȫƽ̨ͬ��)
    /// </summary>
    public static string[] ReadAllLines(string relativePath)
    {
        if (!Exists(relativePath))
        {
            Debug.LogError($"[StreamingAssetFile] �ļ�������: {relativePath}");
            return new string[0]; // ���ؿ������ֹ�������쳣
        }

#if UNITY_EDITOR || !UNITY_ANDROID
        string absolutePath = Path.Combine(Application.streamingAssetsPath, relativePath);
        return File.ReadAllLines(absolutePath);
#else
        // Android ƽ̨���������Ч�� ReadAllText (ֻ��Խ1��JNI�߽�)
        string fullText = ReadAllText(relativePath);
        
        if (string.IsNullOrEmpty(fullText))
        {
            return new string[0];
        }

        // ���� Windows(\r\n), Mac(\r), Linux/Android(\n) �����л��з�
        // ʹ�� StringSplitOptions.None ������Ϊ�� File.ReadAllLines һ�£��������У�
        return fullText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
#endif
    }
}
}