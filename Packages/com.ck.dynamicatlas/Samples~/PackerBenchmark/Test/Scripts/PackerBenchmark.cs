using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;
using CK.RuntimePacker;

namespace CK.RuntimePacker.Benchmark
{
// ==========================================
// 评测基准测试区
// ==========================================
public class PackerBenchmark : MonoBehaviour
{
    public enum Language { 中文, English }

    [Header("General Settings")]
    public Language language = Language.中文;
    public int atlasWidth = 4096;
    public int atlasHeight = 4096;
    public uint randomSeed = 12345;
    [Tooltip("开启后每次分配都会进行严格重叠与越界检测，算法已优化为增量检测，不会卡顿，也不影响跑分计时。")]
    public bool enableOverlapCheck = true;

    [System.Serializable]
    public class DynamicTestConfig
    {
        public Vector2Int minSize = new Vector2Int(64, 64);
        public Vector2Int maxSize = new Vector2Int(512, 512);
        public int preInsertX = 100;
        public int operateY = 20;
        public int loopZ = 50000;
    }

    [System.Serializable]
    public class SaturationTestConfig
    {
        public Vector2Int minSize = new Vector2Int(64, 64);
        public Vector2Int maxSize = new Vector2Int(512, 512);
        [Tooltip("连续失败多少次后认为图集已满")]
        public int stopAfterConsecutiveFailures = 10;
        [Tooltip("多轮循环测试次数，用于求取平均利用率和耗时")]
        public int loopCount = 5;
    }

    [Header("Test 1: 常规动态插拔测试 (Normal Churn)")]
    public DynamicTestConfig normalTest = new DynamicTestConfig
    { minSize = new Vector2Int(64, 64), maxSize = new Vector2Int(512, 512), preInsertX = 100, operateY = 20, loopZ = 50000 };

    [Header("Test 2: 极端动态插拔测试 (Extreme Churn)")]
    public DynamicTestConfig extremeTest = new DynamicTestConfig
    { minSize = new Vector2Int(16, 16), maxSize = new Vector2Int(128, 128), preInsertX = 5000, operateY = 200, loopZ = 20000 };

    [Header("Test 3: 饱和灌注测试 (Saturation Fill)")]
    public SaturationTestConfig saturationTest = new SaturationTestConfig
    { minSize = new Vector2Int(64, 64), maxSize = new Vector2Int(512, 512), stopAfterConsecutiveFailures = 10, loopCount = 5 };

    // UI Scroll & Background
    private Vector2 scrollPosition;
    private StringBuilder resultLog = new StringBuilder();
    private bool isTesting = false;
    private Texture2D bgTexture;

    // Helper struct for validation
    private struct AllocatedRect
    {
        public uint id;
        public int x, y, w, h;
    }

    private void OnEnable()
    {
        Instance = this;
        bgTexture = new Texture2D(1, 1);
        bgTexture.SetPixel(0, 0, new Color(0.05f, 0.05f, 0.05f, 0.95f));
        bgTexture.Apply();
    }

    private void OnDisable()
    {
        if (bgTexture != null) Destroy(bgTexture);
    }

    private void OnGUI()
    {
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), bgTexture);

        GUILayout.BeginArea(new Rect(10, 10, Screen.width - 20, Screen.height - 20));

        GUILayout.BeginHorizontal();
        if (GUILayout.Button(Lang("开始全套测试", "Start All Benchmarks"), GUILayout.Height(40), GUILayout.Width(200)))
        {
            if (!isTesting) StartCoroutine(RunAllBenchmarks());
        }

        if (GUILayout.Button(Lang("清空日志", "Clear Logs"), GUILayout.Height(40), GUILayout.Width(120)))
        {
            resultLog.Clear();
        }

        if (GUILayout.Button(Lang("切换语言", "Switch Lang"), GUILayout.Height(40), GUILayout.Width(120)))
        {
            language = language == Language.中文 ? Language.English : Language.中文;
        }
        GUILayout.EndHorizontal();

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.normal.textColor = Color.white;

        GUILayout.Label(Lang($"图集: {atlasWidth}x{atlasHeight} | 统一种子: {randomSeed} | 校验检测: {(enableOverlapCheck ? "开" : "关")}",
                             $"Atlas: {atlasWidth}x{atlasHeight} | Seed: {randomSeed} | Validation: {(enableOverlapCheck ? "ON" : "OFF")}"), labelStyle);

        GUIStyle logStyle = new GUIStyle(GUI.skin.textArea);
        logStyle.richText = true;
        logStyle.fontSize = 14;
        logStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f);

        scrollPosition = GUILayout.BeginScrollView(scrollPosition, GUILayout.ExpandHeight(true));
        GUILayout.TextArea(resultLog.ToString(), logStyle, GUILayout.ExpandHeight(true));
        GUILayout.EndScrollView();

        GUILayout.EndArea();
    }

    private void LogMsg(string zh, string en, bool isError = false)
    {
        string msg = Lang(zh, en);
        if (isError) msg = $"<color=red><b>[ERROR]</b> {msg}</color>";
        resultLog.AppendLine(msg);
        if (isError) Debug.LogError(msg); else Debug.Log(msg);
        scrollPosition.y = float.MaxValue;
    }

    private string Lang(string zh, string en) => language == Language.中文 ? zh : en;

    /// <summary>
    /// 智能耗时格式化（低于1ms转微秒）
    /// </summary>
    private string FormatTime(double totalMs)
    {
        if (totalMs > 0 && totalMs < 1.0)
            return $"{(totalMs * 1000.0):F2} μs";
        return $"{totalMs:F2} ms";
    }

    /// <summary>
    /// 程序化入口：触发全套基准测试（供 REST/MCP 自动化与菜单调用；OnGUI 按钮仍走原逻辑）。
    /// 当前场景中的 PackerBenchmark 实例（OnEnable 时登记）。
    /// </summary>
    public static PackerBenchmark Instance { get; private set; }

    /// <summary>触发全套基准测试。返回是否成功启动（正在运行或实例缺失时返回 false）。</summary>
    public static bool StartAllBenchmarks()
    {
        var inst = Instance != null ? Instance : FindObjectOfType<PackerBenchmark>();
        if (inst == null)
        {
            Debug.LogError("[PackerBenchmark] 场景中未找到 PackerBenchmark 实例（需在 Benchmark 场景并处于 Play 模式）。");
            return false;
        }
        if (inst.isTesting)
        {
            Debug.LogWarning("[PackerBenchmark] 基准测试正在运行中。");
            return false;
        }
        Debug.Log("[PackerBenchmark] 程序化触发全套基准测试。");
        inst.StartCoroutine(inst.RunAllBenchmarks());
        return true;
    }

    private IEnumerator RunAllBenchmarks()
    {
        isTesting = true;
        LogMsg("===================================", "===================================");
        LogMsg($"<color=white><b>测试开始: {System.DateTime.Now}</b></color>", $"<color=white><b>Benchmark Started: {System.DateTime.Now}</b></color>");

        yield return StartCoroutine(RunDynamicTest(normalTest, Lang("【测试 1】常规动态插拔测试", "【Test 1】Normal Dynamic Churn Test")));
        yield return StartCoroutine(RunDynamicTest(extremeTest, Lang("【测试 2】极端动态插拔测试", "【Test 2】Extreme Dynamic Churn Test")));
        yield return StartCoroutine(RunSaturationTest(saturationTest, Lang("【测试 3】饱和灌注测试", "【Test 3】Saturation Fill Test")));

        LogMsg("<color=white><b>所有测试均已完成！</b></color>", "<color=white><b>All Benchmarks Completed!</b></color>");
        LogMsg("===================================", "===================================");
        isTesting = false;
    }

    /// <summary>
    /// 动态插拔测试：采用 IBinPacker 接口并全面引入 AllocateBatch
    /// </summary>
    private IEnumerator RunDynamicTest(DynamicTestConfig config, string testName)
    {
        LogMsg($"<color=cyan>--- {testName} ---</color>", $"<color=cyan>--- {testName} ---</color>");
        LogMsg($"配置: 预插 {config.preInsertX} | 每次批量分配 {config.operateY} | 循环 {config.loopZ} 次 | 尺寸 {config.minSize} 至 {config.maxSize}",
               $"Config: Pre-Insert {config.preInsertX} | Batch Allocate {config.operateY} | Loop {config.loopZ} | Size {config.minSize} to {config.maxSize}");

        var rng = new Unity.Mathematics.Random(randomSeed);

        // 注意：这里假设你的具体实现类叫 GuillotierePacker，请根据实际情况调整
        IBinPacker packer = new GuillotierePacker(atlasWidth, atlasHeight, Allocator.Persistent);
        List<AllocatedRect> activeRects = new List<AllocatedRect>(config.preInsertX + config.operateY);

        long maxAreaUsed = 0;
        long currentAreaUsed = 0;

        int totalAllocAttempts = config.preInsertX + (config.operateY * config.loopZ);
        int successAllocs = 0;

        System.GC.Collect();
        Stopwatch allocSw = new Stopwatch();
        Stopwatch freeSw = new Stopwatch();

        // --- 1. 预插入阶段 (使用 AllocateBatch) ---
        NativeArray<int2> preSizes = new NativeArray<int2>(config.preInsertX, Allocator.Persistent);
        NativeArray<int2> prePos = new NativeArray<int2>(config.preInsertX, Allocator.Persistent);
        NativeArray<uint> preIds = new NativeArray<uint>(config.preInsertX, Allocator.Persistent);

        for (int i = 0; i < config.preInsertX; i++)
            preSizes[i] = new int2(rng.NextInt(config.minSize.x, config.maxSize.x + 1), rng.NextInt(config.minSize.y, config.maxSize.y + 1));

        allocSw.Start();
        packer.AllocateBatch(preSizes, prePos, preIds);
        allocSw.Stop();

        for (int i = 0; i < config.preInsertX; i++)
        {
            if (prePos[i].x != -1) // -1 意味着失败
            {
                successAllocs++;
                activeRects.Add(new AllocatedRect { id = preIds[i], x = prePos[i].x, y = prePos[i].y, w = preSizes[i].x, h = preSizes[i].y });
                currentAreaUsed += (preSizes[i].x * preSizes[i].y);
            }
        }
        preSizes.Dispose(); prePos.Dispose(); preIds.Dispose();

        maxAreaUsed = math.max(maxAreaUsed, currentAreaUsed);

        if (enableOverlapCheck)
        {
            if (HasAnyOverlap(activeRects, out string errorMsg))
            {
                LogMsg($"初始插入阶段出现错误: {errorMsg}", $"Error in pre-insert: {errorMsg}", true);
                packer.Dispose();
                yield break;
            }
        }

        LogMsg("预插入完成，进入高频批量动态循环...", "Pre-insert done, entering high-frequency batch loop...");

        // 分配循环中复用的 NativeArray，避免频繁GC
        NativeArray<int2> batchSizes = new NativeArray<int2>(config.operateY, Allocator.Persistent);
        NativeArray<int2> batchPos = new NativeArray<int2>(config.operateY, Allocator.Persistent);
        NativeArray<uint> batchIds = new NativeArray<uint>(config.operateY, Allocator.Persistent);

        AllocatedRect[] rectsToFree = new AllocatedRect[config.operateY];
        List<AllocatedRect> newAllocations = new List<AllocatedRect>(config.operateY);

        int progressStep = math.max(1, config.loopZ / 10);

        // --- 2. 循环插拔阶段 ---
        for (int z = 0; z < config.loopZ; z++)
        {
            // 数据准备
            for (int i = 0; i < config.operateY; i++)
                batchSizes[i] = new int2(rng.NextInt(config.minSize.x, config.maxSize.x + 1), rng.NextInt(config.minSize.y, config.maxSize.y + 1));

            int numToRemove = math.min(config.operateY, activeRects.Count);

            // 选取要释放的目标 (O(1) 删除法)
            for (int i = 0; i < numToRemove; i++)
            {
                int randomIndex = rng.NextInt(0, activeRects.Count - i);
                rectsToFree[i] = activeRects[randomIndex];

                int lastValidIndex = activeRects.Count - 1 - i;
                AllocatedRect temp = activeRects[randomIndex];
                activeRects[randomIndex] = activeRects[lastValidIndex];
                activeRects[lastValidIndex] = temp;
            }

            newAllocations.Clear();

            // === 严格计时区：仅释放 ===
            freeSw.Start();
            for (int i = 0; i < numToRemove; i++)
            {
                packer.Free(rectsToFree[i].id);
            }
            freeSw.Stop();

            // === 严格计时区：批量插入 ===
            allocSw.Start();
            packer.AllocateBatch(batchSizes, batchPos, batchIds);
            allocSw.Stop();

            for (int i = 0; i < config.operateY; i++)
            {
                if (batchPos[i].x != -1) // 成功分配
                {
                    newAllocations.Add(new AllocatedRect { id = batchIds[i], x = batchPos[i].x, y = batchPos[i].y, w = batchSizes[i].x, h = batchSizes[i].y });
                }
            }

            // === 逻辑整理与校验 ===
            for (int i = 0; i < numToRemove; i++)
            {
                currentAreaUsed -= (rectsToFree[i].w * rectsToFree[i].h);
            }

            if (numToRemove > 0)
            {
                activeRects.RemoveRange(activeRects.Count - numToRemove, numToRemove);
            }

            if (enableOverlapCheck && newAllocations.Count > 0)
            {
                if (HasIncrementalOverlap(activeRects, newAllocations, out string errorMsg))
                {
                    LogMsg($"在第 {z} 次循环发现错误: {errorMsg}", $"Error found at loop {z}: {errorMsg}", true);

                    batchSizes.Dispose(); batchPos.Dispose(); batchIds.Dispose();
                    packer.Dispose();
                    yield break;
                }
            }

            for (int i = 0; i < newAllocations.Count; i++)
            {
                successAllocs++;
                currentAreaUsed += (newAllocations[i].w * newAllocations[i].h);
                activeRects.Add(newAllocations[i]);
            }

            maxAreaUsed = math.max(maxAreaUsed, currentAreaUsed);

            if ((z + 1) % progressStep == 0)
            {
                LogMsg($"进度: {z + 1} / {config.loopZ} ...", $"Progress: {z + 1} / {config.loopZ} ...");
                yield return null;
            }
        }

        batchSizes.Dispose();
        batchPos.Dispose();
        batchIds.Dispose();

        if (enableOverlapCheck)
        {
            LogMsg("<color=green>✓ 动态测试终检通过：全程无重叠、无越界！</color>", "<color=green>✓ Dynamic test validation passed: No overlaps or out-of-bounds detected!</color>");
        }

        double maxUtil = (double)maxAreaUsed / ((long)atlasWidth * atlasHeight) * 100.0;
        double avgAllocTimeUs = (allocSw.Elapsed.TotalMilliseconds * 1000.0) / totalAllocAttempts;

        LogMsg($"<color=#00FF00>完成！纯净分配总耗时 (Alloc): {FormatTime(allocSw.Elapsed.TotalMilliseconds)}</color>", $"<color=#00FF00>Done! Pure Alloc Time: {FormatTime(allocSw.Elapsed.TotalMilliseconds)}</color>");
        LogMsg($"<color=#FFAA00>纯净释放总耗时 (Free): {FormatTime(freeSw.Elapsed.TotalMilliseconds)}</color>", $"<color=#FFAA00>Pure Free Time: {FormatTime(freeSw.Elapsed.TotalMilliseconds)}</color>");
        LogMsg($"<color=#00FFFF>单次分配平均耗时 (Avg Alloc): {avgAllocTimeUs:F3} μs (微秒)</color>", $"<color=#00FFFF>Avg Alloc Time: {avgAllocTimeUs:F3} μs</color>");
        LogMsg($"分配成功率: {successAllocs}/{totalAllocAttempts} ({(successAllocs * 100f / totalAllocAttempts):F2}%)", $"Success Rate: {successAllocs}/{totalAllocAttempts} ({(successAllocs * 100f / totalAllocAttempts):F2}%)");
        LogMsg($"历史最高空间利用率: {maxUtil:F2}%", $"Peak Utilization: {maxUtil:F2}%");

        packer.Dispose();
        yield return null;
    }

    /// <summary>
    /// 饱和测试：多轮循环，一直插到彻底装不下，求取平均空间利用率和耗时
    /// </summary>
    private IEnumerator RunSaturationTest(SaturationTestConfig config, string testName)
    {
        LogMsg($"<color=cyan>--- {testName} ---</color>", $"<color=cyan>--- {testName} ---</color>");
        LogMsg($"配置: 循环 {config.loopCount} 轮 | 失败容忍 {config.stopAfterConsecutiveFailures} 次 | 尺寸 {config.minSize} 至 {config.maxSize}",
               $"Config: Loop {config.loopCount} times | Tolerance {config.stopAfterConsecutiveFailures} fails | Size {config.minSize} to {config.maxSize}");

        var rng = new Unity.Mathematics.Random(randomSeed);

        // 统计累加器
        double sumTotalAllocMs = 0;
        double sumAvgAllocUs = 0;
        long sumSuccessCount = 0;
        long sumTotalAttempts = 0;
        double sumUtilization = 0;
        bool anyValidationError = false;

        for (int loopIndex = 0; loopIndex < config.loopCount; loopIndex++)
        {
            // 每一轮都需要重新初始化 Packer
            IBinPacker packer = new GuillotierePacker(atlasWidth, atlasHeight, Allocator.Persistent);
            List<AllocatedRect> activeRects = enableOverlapCheck ? new List<AllocatedRect>() : null;

            long totalAreaUsed = 0;
            int consecutiveFailures = 0;
            int successCount = 0;
            int totalAllocAttempts = 0;

            System.GC.Collect();
            Stopwatch allocSw = new Stopwatch();

            while (consecutiveFailures < config.stopAfterConsecutiveFailures)
            {
                int2 size = new int2(rng.NextInt(config.minSize.x, config.maxSize.x + 1), rng.NextInt(config.minSize.y, config.maxSize.y + 1));

                allocSw.Start();
                bool success = packer.Allocate(size.x, size.y, out int x, out int y, out uint id);
                allocSw.Stop();

                totalAllocAttempts++;

                if (success)
                {
                    consecutiveFailures = 0;
                    successCount++;
                    totalAreaUsed += (size.x * size.y);
                    if (enableOverlapCheck)
                    {
                        activeRects.Add(new AllocatedRect { id = id, x = x, y = y, w = size.x, h = size.y });
                    }
                }
                else
                {
                    consecutiveFailures++;
                }

                // 防止单轮灌注过长卡死主线程
                if (totalAllocAttempts % 5000 == 0) yield return null;
            }

            // 单轮校验
            if (enableOverlapCheck)
            {
                if (HasAnyOverlap(activeRects, out string errorMsg))
                {
                    LogMsg($"第 {loopIndex + 1} 轮校验错误: {errorMsg}", $"Loop {loopIndex + 1} validation error: {errorMsg}", true);
                    anyValidationError = true;
                }
            }

            // 单轮数据结算
            double util = (double)totalAreaUsed / ((long)atlasWidth * atlasHeight) * 100.0;
            double avgAllocTimeUs = (allocSw.Elapsed.TotalMilliseconds * 1000.0) / totalAllocAttempts;

            sumTotalAllocMs += allocSw.Elapsed.TotalMilliseconds;
            sumAvgAllocUs += avgAllocTimeUs;
            sumSuccessCount += successCount;
            sumTotalAttempts += totalAllocAttempts;
            sumUtilization += util;

            LogMsg($"  -> 轮次 {loopIndex + 1}/{config.loopCount} 结束: 利用率 {util:F2}%, 插入成功 {successCount} 个",
                   $"  -> Loop {loopIndex + 1}/{config.loopCount} done: Util {util:F2}%, Success {successCount}");

            packer.Dispose();
            yield return null;
        }

        // 综合校验结果输出
        if (enableOverlapCheck && !anyValidationError)
        {
            LogMsg("<color=green>✓ 饱和多轮终检通过：全程无重叠、无越界！</color>", "<color=green>✓ Saturation multi-loop validation passed: No overlap or out-of-bounds!</color>");
        }

        // 计算平均值
        double avgTotalAllocMs = sumTotalAllocMs / config.loopCount;
        double avgSingleAllocUs = sumAvgAllocUs / config.loopCount;
        double avgSuccessCount = (double)sumSuccessCount / config.loopCount;
        double avgTotalAttempts = (double)sumTotalAttempts / config.loopCount;
        double avgUtilization = sumUtilization / config.loopCount;

        // 输出平均数据面板
        LogMsg($"<color=#00FF00>==== 饱和灌注测试 ({config.loopCount} 轮平均值) ====</color>", $"<color=#00FF00>==== Saturation Fill Test ({config.loopCount} Loops Avg) ====</color>");
        LogMsg($"<color=#00FF00>平均总耗时 (Avg Total Alloc): {FormatTime(avgTotalAllocMs)}</color>", $"<color=#00FF00>Avg Total Alloc Time: {FormatTime(avgTotalAllocMs)}</color>");
        LogMsg($"<color=#00FFFF>平均单次耗时 (Avg Single Alloc): {avgSingleAllocUs:F3} μs (微秒)</color>", $"<color=#00FFFF>Avg Single Alloc Time: {avgSingleAllocUs:F3} μs</color>");
        LogMsg($"平均插入尝试: {avgTotalAttempts:F1} | 成功: {avgSuccessCount:F1}", $"Avg attempts: {avgTotalAttempts:F1} | Success: {avgSuccessCount:F1}");
        LogMsg($"<b>平均最终空间利用率 (Avg Utilization): {avgUtilization:F2}%</b>", $"<b>Avg Final Utilization: {avgUtilization:F2}%</b>");
    }

    /// <summary>
    /// 全量检查 (O(N^2))，包含越界和重叠双重检测
    /// </summary>
    private bool HasAnyOverlap(List<AllocatedRect> rects, out string errorDetails)
    {
        errorDetails = "";
        int count = rects.Count;

        for (int i = 0; i < count; i++)
        {
            AllocatedRect r1 = rects[i];

            if (r1.x < 0 || r1.y < 0 || r1.x + r1.w > atlasWidth || r1.y + r1.h > atlasHeight)
            {
                errorDetails = $"越界错误！ID:{r1.id}[{r1.x},{r1.y},{r1.w},{r1.h}] 超出了图集大小({atlasWidth}x{atlasHeight})";
                return true;
            }

            for (int j = i + 1; j < count; j++)
            {
                AllocatedRect r2 = rects[j];
                if (r1.x < r2.x + r2.w && r1.x + r1.w > r2.x &&
                    r1.y < r2.y + r2.h && r1.y + r1.h > r2.y)
                {
                    errorDetails = $"重叠错误！ID:{r1.id}[{r1.x},{r1.y},{r1.w},{r1.h}] vs ID:{r2.id}[{r2.x},{r2.y},{r2.w},{r2.h}]";
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// 增量检查 (O(New * Active + New^2))
    /// </summary>
    private bool HasIncrementalOverlap(List<AllocatedRect> actives, List<AllocatedRect> news, out string errorDetails)
    {
        errorDetails = "";

        for (int i = 0; i < news.Count; i++)
        {
            AllocatedRect n = news[i];
            if (n.x < 0 || n.y < 0 || n.x + n.w > atlasWidth || n.y + n.h > atlasHeight)
            {
                errorDetails = $"越界错误！新插入 ID:{n.id}[{n.x},{n.y},{n.w},{n.h}] 超出了图集大小({atlasWidth}x{atlasHeight})";
                return true;
            }
        }

        if (HasAnyOverlap(news, out errorDetails))
            return true;

        for (int i = 0; i < news.Count; i++)
        {
            AllocatedRect nRect = news[i];
            for (int j = 0; j < actives.Count; j++)
            {
                AllocatedRect aRect = actives[j];
                if (nRect.x < aRect.x + aRect.w && nRect.x + nRect.w > aRect.x &&
                    nRect.y < aRect.y + aRect.h && nRect.y + nRect.h > aRect.y)
                {
                    errorDetails = $"重叠错误！新插入 ID:{nRect.id}[{nRect.x},{nRect.y},{nRect.w},{nRect.h}] 覆盖了已存在 ID:{aRect.id}[{aRect.x},{aRect.y},{aRect.w},{aRect.h}]";
                    return true;
                }
            }
        }
        return false;
    }
}
}