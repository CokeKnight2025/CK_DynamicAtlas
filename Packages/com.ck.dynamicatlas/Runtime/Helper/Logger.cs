using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;

namespace CK.Helper
{
public class Logger : MonoBehaviour
{
    [Header("Output")]
    [Tooltip("日志输出目录（位于 persistentDataPath 下）")]
    public string logOutputDirectory = "DeviceLogs";
    [Tooltip("日志文件名前缀（后接时间戳）")]
    public string logFileNamePrefix = "Log_";
    [Tooltip("日志文件后缀")]
    public string logFileExtension = ".txt";

    [Header("Threading")]
    [Tooltip("写线程空闲休眠毫秒数")]
    public int writeThreadSleepMs = 50;
    [Tooltip("销毁时等待写线程结束的毫秒数")]
    public int shutdownTimeoutMs = 500;

    private string logFilePath;
    private StreamWriter streamWriter;
    private Queue<string> logQueue = new Queue<string>();
    private bool isRunning = true;
    private Thread writeThread;
    private readonly object queueLock = new object();

    private void Awake()
    {
        InitLogFile();

        // 监听Unity日志。使用 Threaded 版本可以捕获其他线程抛出的日志
        Application.logMessageReceivedThreaded += HandleLogMessage;

        // 启动独立线程写入，避免I/O操作阻塞Unity主线程导致掉帧
        writeThread = new Thread(WriteLogsToFile);
        writeThread.IsBackground = true;
        writeThread.Start();

        Debug.Log($"[DeviceLogger] 初始化成功！日志将写入: {logFilePath}");
    }

    private void InitLogFile()
    {
        // 使用 persistentDataPath，这是iOS和Android真机上唯一稳定可写的目录
        string directory = Path.Combine(Application.persistentDataPath, logOutputDirectory);
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // 格式化时间，精确到分钟
        string timeStr = DateTime.Now.ToString("yyyyMMdd_HHmm");
        string fileNameBase = $"{logFileNamePrefix}{timeStr}";
        string extension = logFileExtension;

        logFilePath = Path.Combine(directory, fileNameBase + extension);

        // 检查同名文件，如果存在则添加后缀 (例如 _1, _2) 保护旧文件
        int suffix = 1;
        while (File.Exists(logFilePath))
        {
            logFilePath = Path.Combine(directory, $"{fileNameBase}_{suffix}{extension}");
            suffix++;
        }

        // 初始化写入流
        streamWriter = new StreamWriter(logFilePath, true, System.Text.Encoding.UTF8);
        streamWriter.AutoFlush = false; // 关闭自动刷新，由我们自己在线程中控制
    }

    private void HandleLogMessage(string logString, string stackTrace, LogType type)
    {
        // 获取当前毫秒级时间
        string time = DateTime.Now.ToString("HH:mm:ss.fff");
        string logEntry = $"[{time}] [{type}] {logString}";

        // 如果是报错或异常，附加堆栈信息
        if (type == LogType.Exception || type == LogType.Error)
        {
            logEntry += $"\n{stackTrace}";
        }

        // 加锁塞入队列
        lock (queueLock)
        {
            logQueue.Enqueue(logEntry);
        }
    }

    private void WriteLogsToFile()
    {
        while (isRunning)
        {
            string logToWrite = null;
            lock (queueLock)
            {
                if (logQueue.Count > 0)
                {
                    logToWrite = logQueue.Dequeue();
                }
            }

            if (logToWrite != null && streamWriter != null)
            {
                streamWriter.WriteLine(logToWrite);
                // 每次写入后立即 Flush。虽然牺牲了一点点极致性能，但能最大程度防止闪退时丢失最后几行关键日志
                streamWriter.Flush();
            }
            else
            {
                // 队列为空时让线程休息一下，避免CPU空转发热
                Thread.Sleep(writeThreadSleepMs);
            }
        }
    }

    private void OnDestroy()
    {
        isRunning = false;
        Application.logMessageReceivedThreaded -= HandleLogMessage;

        // 等待写入线程安全结束
        if (writeThread != null && writeThread.IsAlive)
        {
            writeThread.Join(shutdownTimeoutMs);
        }

        // 强制把队列里剩下的最后一点日志写完
        lock (queueLock)
        {
            while (logQueue.Count > 0)
            {
                streamWriter?.WriteLine(logQueue.Dequeue());
            }
        }

        // 安全关闭流
        if (streamWriter != null)
        {
            streamWriter.Flush();
            streamWriter.Close();
            streamWriter.Dispose();
            streamWriter = null;
        }
    }
}
}