using System;
using System.IO;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CK.SAS
{
public class StreamingAssetStream : Stream
{
    public const string Extension = ".sasdata";
    public const string ManagedDirectoryName = "SASManaged";


    private Stream _fallbackStream;
    #if UNITY_ANDROID && !UNITY_EDITOR    
    private const string LibName = "AndroidAssetStream";

    // 静态缓存，避免每次打开文件都产生高昂的 JNI 调用开销
    private static IntPtr s_globalAssetManager = IntPtr.Zero;

    [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
    private static extern void AndroidStream_Init(IntPtr assetManager);

    // 注意：去掉了 assetManager 参数
    [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr AndroidStream_Open([MarshalAs(UnmanagedType.LPStr)] string filename);

    [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
    private static extern int AndroidStream_Read(IntPtr asset, IntPtr buffer, int count);

    [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
    private static extern long AndroidStream_Seek(IntPtr asset, long offset, int whence);

    [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
    private static extern long AndroidStream_GetLength(IntPtr asset);

    [DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
    private static extern void AndroidStream_Close(IntPtr asset);

    private IntPtr _assetPtr = IntPtr.Zero;
    private long _length;

    // 获取并全局缓存 AssetManager
    private static IntPtr GetGlobalAssetManager()
    {
        if (s_globalAssetManager != IntPtr.Zero) return s_globalAssetManager;

        using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        {
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                using (AndroidJavaObject assetManager = activity.Call<AndroidJavaObject>("getAssets"))
                {
                    // 必须创建全局引用 (GlobalRef)，否则局部引用在 using 结束后会被 JVM 回收，导致 C++ 端崩溃
                    s_globalAssetManager = AndroidJNI.NewGlobalRef(assetManager.GetRawObject());
                }
            }
        }
        return s_globalAssetManager;
    }
#endif

    public StreamingAssetStream(string internalPathWithoutExt)
    {
        if (string.IsNullOrEmpty(internalPathWithoutExt))
            throw new ArgumentNullException(nameof(internalPathWithoutExt));
#if UNITY_EDITOR || !UNITY_ANDROID
        // --- 路由 A: 非 Android 平台，补全 .sasdata 并使用 FileStream ---
        string fileName = internalPathWithoutExt + Extension;
        string fullPath = Path.Combine(Application.streamingAssetsPath, fileName);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"找不到底层流资产: {fullPath}");
        _fallbackStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.RandomAccess);
#else        
        string androidActualPath = Path.Combine(ManagedDirectoryName, internalPathWithoutExt) + Extension + ".mp4";
        
        // 现在 Open 不需要传入 AssetManager 了
        _assetPtr = AndroidStream_Open(androidActualPath);

        if (_assetPtr == IntPtr.Zero)
            throw new FileNotFoundException($"无法在 APK 中打开底层流资产: {androidActualPath}");

        _length = AndroidStream_GetLength(_assetPtr);
#endif
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
#if UNITY_EDITOR || !UNITY_ANDROID
            return _fallbackStream.Length;
#else            
            return _length;
#endif
        }
    }

    public override long Position
    {
        get
        {
#if UNITY_EDITOR || !UNITY_ANDROID
            return _fallbackStream.Position;
#else            // SEEK_CUR = 1, offset = 0，即获取当前位置
            return AndroidStream_Seek(_assetPtr, 0, 1);
#endif
        }
        set => Seek(value, SeekOrigin.Begin);
    }

    // 开启 unsafe，使用 fixed 指针替换 GCHandle，实现零 GC 开销读取
    public override unsafe int Read(byte[] buffer, int offset, int count)
    {
#if UNITY_EDITOR || !UNITY_ANDROID
        return _fallbackStream.Read(buffer, offset, count);
#else        
        if (_assetPtr == IntPtr.Zero) throw new ObjectDisposedException(nameof(StreamingAssetStream));
        
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (offset < 0 || offset > buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset));
        if (count < 0 || count > buffer.Length - offset) throw new ArgumentOutOfRangeException(nameof(count));
        if (count == 0) return 0;

        // fixed 会在当前作用域内将 buffer 锁定在内存中，性能远高于 GCHandle.Alloc
        fixed (byte* pBuffer = buffer)
        {
            // 将指针偏移到实际写入位置
            IntPtr ptr = (IntPtr)(pBuffer + offset);
            int bytesRead = AndroidStream_Read(_assetPtr, ptr, count);
            return bytesRead < 0 ? 0 : bytesRead;
        }
#endif
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
#if UNITY_EDITOR || !UNITY_ANDROID
        return _fallbackStream.Seek(offset, origin);
#else        
        if (_assetPtr == IntPtr.Zero) throw new ObjectDisposedException(nameof(StreamingAssetStream));
        
        int whence = origin switch
        {
            SeekOrigin.Begin => 0, 
            SeekOrigin.Current => 1, 
            SeekOrigin.End => 2,
            _ => throw new ArgumentException("Invalid SeekOrigin")
        };
        
        long newPos = AndroidStream_Seek(_assetPtr, offset, whence);
        if (newPos < 0) throw new IOException("Seek failed.");
        return newPos;
#endif
    }

    protected override void Dispose(bool disposing)
    {
#if UNITY_EDITOR || !UNITY_ANDROID
        _fallbackStream?.Dispose();
        _fallbackStream = null;
#else        
        if (_assetPtr != IntPtr.Zero)
        {
            AndroidStream_Close(_assetPtr);
            _assetPtr = IntPtr.Zero;
        }
#endif
        base.Dispose(disposing);
    }


    /// <summary>
    /// 必须在游戏启动时，由 Unity 主线程（如 Awake/Start）调用一次。
    /// </summary>
    public static void InitializeOnMainThread()
    {
#if UNITY_ANDROID && !UNITY_EDITOR        // 提前获取 Java 层的 AssetManager
        IntPtr am = GetGlobalAssetManager();
        // 将其传递给 C++ 并在 Native 层缓存指针
        AndroidStream_Init(am);
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void AutoInitializeAndroidStream()
    {
        InitializeOnMainThread();
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
}