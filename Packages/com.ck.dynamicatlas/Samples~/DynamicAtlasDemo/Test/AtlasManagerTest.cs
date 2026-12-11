using CK.DynamicAtlas.Runtime;
using CK.Helper;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
public enum AtlasTestMode
{
    Dynamic,     // 使用动态图集 AtlasManager
    Traditional  // 使用原生对比的 TraditionalAtlasManager
}

public partial class AtlasManagerTest : MonoBehaviour
{
    [Header("Demo Config")]
    [Tooltip("可选：Demo 参数配置。留空则使用代码默认值（与原硬编码一致）。")]
    public DynamicAtlasDemoConfig demoConfig;

    [SerializeField] private Language demoLanguage = Language.Chinese;
    private readonly List<(Text label, string chinese, string english)> _localizedLabels =
        new List<(Text, string, string)>();

    private DynamicAtlasDemoConfig Cfg => _cfg != null ? _cfg : (_cfg = demoConfig != null ? demoConfig : ScriptableObject.CreateInstance<DynamicAtlasDemoConfig>());
    private DynamicAtlasDemoConfig _cfg;

    // ==========================================
    // 抽象策略层 (Strategy Pattern)
    // ==========================================
    private interface IAtlasStrategy
    {
        void LoadSprite(string atlasName, string spriteName, Image image, Action onComplete);
        void ReleaseSprite(string atlasName, string spriteName, Image image);
        void FreeAll();
        void RepackImmediate();
    }

    private class DynamicStrategy : IAtlasStrategy
    {
        private readonly AtlasManager _manager;
        private readonly SpriteHandler _handler;

        public DynamicStrategy(AtlasManager manager, SpriteHandler handler)
        {
            _manager = manager;
            _handler = handler;
        }

        public void LoadSprite(string atlasName, string spriteName, Image image, Action onComplete)
            => _handler.LoadSprite(atlasName, spriteName, image, onComplete);

        public void ReleaseSprite(string atlasName, string spriteName, Image image)
            => _handler.ReleaseSprite(atlasName, spriteName, image);

        public void FreeAll()
        {
            _handler.FreeAll();
            _manager.FreeAll();
        }

        public void RepackImmediate() => _manager.RepackImmediate();
    }

    private class TraditionalStrategy : IAtlasStrategy
    {
        public void LoadSprite(string atlasName, string spriteName, Image image, Action onComplete)
            => TraditionalAtlasManager.Instance.LoadSprite(atlasName, spriteName, image, onComplete);

        public void ReleaseSprite(string atlasName, string spriteName, Image image)
        {
            if (image != null) image.sprite = null;
        }

        public void FreeAll() => TraditionalAtlasManager.Instance.FreeAll();

        public void RepackImmediate()
            => Debug.Log("[AtlasTest] 传统图集模式不支持/不需要强制重排操作。");
    }

    // ==========================================
    // 模式控制开关与策略路由
    // ==========================================
    [Header("Testing Mode")]
    public AtlasTestMode CurrentMode = AtlasTestMode.Dynamic;

    private AtlasManager _atlasManager;
    private IAtlasStrategy _dynamicStrategy;
    private IAtlasStrategy _traditionalStrategy;

    private IAtlasStrategy ActiveStrategy => CurrentMode == AtlasTestMode.Dynamic ? _dynamicStrategy : _traditionalStrategy;

    // ==========================================
    // 基础属性
    // ==========================================
    private int IMAGE_POOL_SIZE = 220;
    private Canvas _canvas;
    private List<(string atlas, string sprite)> _allSprites = new List<(string, string)>();
    private List<string> _allAtlases = new List<string>();
    private List<Image> _imagePool = new List<Image>();
    private List<Text> _imageNamePool = new List<Text>();

    private HashSet<string> _simulatedCache = new HashSet<string>();
    private readonly object _statsLock = new object();
    private System.Random rng;

    private bool _isScrollingTestRunning = false;
    private Text _modeDisplayText;
    private Text _watermarkDisplayText;
    private RectTransform _watermarkBarRect;
    private RectTransform _estimatedUsageFillRect;
    private RectTransform _actualUsageFillRect;
    private RectTransform _highWatermarkLineRect;
    private RectTransform _lowWatermarkLineRect;

    private float originHighWatermark;
    private float originLowWatermark;

    private void Start()
    {
        Instance = this;
        _atlasManager = GetComponent<AtlasManager>();
        if (_atlasManager == null)
        {
            _atlasManager = gameObject.AddComponent<AtlasManager>();
        }

        _atlasManager.Init(DynamicAtlasConfig.Default);

        var spriteHandler = new SpriteHandler(_atlasManager);

        _dynamicStrategy = new DynamicStrategy(_atlasManager, spriteHandler);
        _traditionalStrategy = new TraditionalStrategy();

        Initialize();
        CreateDebugUI();
        RefreshWatermarkUI();
    }

    private void Update()
    {
        UpdateSuite();
        RefreshAtlasPreview();
        RefreshWatermarkUI();
    }

    private void Initialize()
    {
        SetRandom();
        LoadAllAtlasData();

        EnsureCanvas();
        Transform container = CreateContainer();

        IMAGE_POOL_SIZE = Cfg.imagePoolSize;
        for (int i = 0; i < IMAGE_POOL_SIZE; i++)
        {
            GameObject go = new GameObject($"Image_{i}");
            go.transform.SetParent(container, false);
            Image img = go.AddComponent<Image>();
            _imagePool.Add(img);

            go = new GameObject($"ImageName_{i}");
            go.transform.SetParent(container, false);
            Text txt = go.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>(Cfg.defaultFontName);
            txt.fontSize = 14;
            txt.alignment = TextAnchor.UpperCenter;
            txt.color = Color.black;
            _imageNamePool.Add(txt);
        }

        originHighWatermark = _atlasManager.HighWatermark;
        originLowWatermark = _atlasManager.LowWatermark;
    }

    private void LoadAllAtlasData()
    {
        _allSprites.Clear();
        _allAtlases.Clear();
        // R17-10：每个数据集固定目录持有自己的索引，Full Demo 读取自己的 Atlas 数据集，
        // 不再依赖 StreamingAssets 根共享总表（会被其他数据集生成覆写）。
        string manifestFileName = "Atlas/AtlasManifest.txt";

        try
        {
            string[] atlasNames = StreamingAssetFile.ReadAllLines(manifestFileName);
            if (atlasNames == null || atlasNames.Length == 0) return;

            // 跳过空行与 # 开头的清单头/注释行（如 #v2,schemaVersion,format,padding,lz4）
            var validAtlasNames = atlasNames
                .Select(n => n?.Trim())
                .Where(n => !string.IsNullOrEmpty(n) && !n.StartsWith("#"))
                .ToList();

            _allAtlases.AddRange(validAtlasNames);

            foreach (string atlasName in validAtlasNames)
            {
                string configFilePath = $"Atlas/{atlasName}.txt";

                try
                {
                    string[] lines = StreamingAssetFile.ReadAllLines(configFilePath);
                    if (lines == null) continue;

                    foreach (string line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        if (line.StartsWith("#")) continue; // 跳过图集清单头
                        string[] parts = line.Split(',');
                        if (parts.Length > 0 && !string.IsNullOrEmpty(parts[0]))
                        {
                            _allSprites.Add((atlasName, parts[0]));
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Error parsing atlas config {configFilePath}: {e}");
                }
            }
            IMAGE_POOL_SIZE = _allAtlases.Count * 4;
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to load AtlasManifest: {e}");
        }

        Debug.Log($"[Atlas] 运行时索引构建完成，共载入 {_allSprites.Count} 个 Sprite。");
    }

    // ==========================================
    // 核心测试用例
    // ==========================================

    public void TestSpaceLocality()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [Test 1] 空间局部性测试：重度系统界面打开 | Mode: {CurrentMode} ---");
        var selectedSprites = _allSprites.Where(s => s.atlas == _allAtlases[0] || s.atlas == _allAtlases[1]).OrderBy(_ => rng.Next()).Take(Cfg.spaceLocalityCount).ToList();
        RunBatch(selectedSprites, 0, "SpaceLocalityTest");
    }

    public void TestLifecycleFragmentation()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [Test 3] 碎片与生命周期测试：界面切换复用 | Mode: {CurrentMode} ---");
        StartCoroutine(ObserveRoutine(LifecycleRoutine()));
    }

    private IEnumerator LifecycleRoutine()
    {
        var spritesA = _allSprites.Where(s => s.atlas == _allAtlases[rng.Next(_allAtlases.Count)]).OrderBy(_ => rng.Next()).Take(Cfg.lifecycleCount).ToList();
        RunBatch(spritesA, 0, "Lifecycle_StepA_Load");
        yield return new WaitForSeconds(Cfg.lifecycleInterval);

        var spritesB = _allSprites.Where(s => s.atlas == _allAtlases[rng.Next(_allAtlases.Count)]).OrderBy(_ => rng.Next()).Take(50).ToList();
        RunBatch(spritesB, 0, "Lifecycle_StepC_Replace");
    }

    public void TestBaselinePrewarm()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [Test 4] Baseline 测试：冷启动常驻预热 | Mode: {CurrentMode} ---");
        var baselineSprites = _allSprites.Where(s => s.atlas == _allAtlases[0] || s.atlas == _allAtlases[1] || s.atlas == _allAtlases[2]).Take(IMAGE_POOL_SIZE).ToList();
        _simulatedCache.Clear();
        RunBatch(baselineSprites, 0, "BaselinePrewarm");
    }

    public void ToggleScrollingTest()
    {
        if (_isScrollingTestRunning)
        {
            StopScrollingTest();
        }
        else
        {
            _isScrollingTestRunning = true;
            Debug.Log($"\n--- [Test 2] 时间局部性测试：长列表平滑滚动 | Mode: {CurrentMode} ---");
            StartCoroutine(ObserveRoutine(ScrollingRoutine()));
        }
    }

    private void StopScrollingTest()
    {
        _isScrollingTestRunning = false;
        StopAllCoroutines();
    }

    private IEnumerator ScrollingRoutine()
    {
        int poolIndex = 0;
        int count = 0;
        while (_isScrollingTestRunning)
        {
            var batch = _allSprites.OrderBy(_ => rng.Next()).Take(5).ToList();
            RunBatch(batch, poolIndex, "Scrolling_Tick");
            poolIndex = (poolIndex + 5) % IMAGE_POOL_SIZE;
            count++;
            if (count == 100)
            {
                _isScrollingTestRunning = false;
                break;
            }
            yield return new WaitForSeconds(Cfg.scrollInterval);
        }
        Debug.Log($"\n--- [Test 2] 滚动测试结束 | 共 {count * 5} 张图片 ---");
    }

    public void TestRandom80Global()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [新增] 全局随机获取80张图片 | Mode: {CurrentMode} ---");
        var batch = _allSprites.OrderBy(_ => rng.Next()).Take(Mathf.Min(80, _allSprites.Count)).ToList();
        RunBatch(batch, 0, "Random80Global");
    }

    public void TestExtreme4PerAtlas()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [新增] 极限工况：每个图集随机获取4张图片 | Mode: {CurrentMode} ---");
        var batch = _allSprites.GroupBy(s => s.atlas).SelectMany(g => g.OrderBy(_ => rng.Next()).Take(Cfg.extremePerAtlasCount)).OrderBy(_ => rng.Next()).ToList();
        RunBatch(batch, 0, "Extreme4PerAtlas");
    }

    public void TestScrollMagnified50()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [新增] 滚动放大版：一次性随机获取50张全局图片 | Mode: {CurrentMode} ---");
        var batch = _allSprites.OrderBy(_ => rng.Next()).Take(Cfg.scrollMagnifiedCount).ToList();
        RunBatch(batch, 0, "ScrollMagnified50");
    }

    // ==========================================
    // 双缓冲异步重排测试用例 (Async Repack & Edge Cases)
    // ==========================================

    public void TestAsyncRepack()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [Test 8] 双缓冲异步重排测试：高低水位线机制 | Mode: {CurrentMode} ---");
        if (CurrentMode != AtlasTestMode.Dynamic)
        {
            Debug.LogWarning("Traditional 模式不支持动态重排测试！");
            return;
        }
        StartCoroutine(ObserveRoutine(RepackRoutine(false)));
    }

    private IEnumerator RepackRoutine(bool submitDuringRepack)
    {
        // Arm the watermark on the first allocations. Select thresholds from the measured
        // peak and retained areas: different source images occupy different numbers of blocks.
        _atlasManager.HighWatermark = 0.00001f;
        _atlasManager.LowWatermark = 0f;
        try
        {
            int loadCount = Mathf.Min(IMAGE_POOL_SIZE, submitDuringRepack ? 100 : 150);
            int keep = submitDuringRepack ? 20 : 30;
            var batch = _allSprites.OrderBy(_ => rng.Next()).Take(loadCount).ToList();
            bool loaded = false;
            RunBatch(batch, 0, submitDuringRepack ? "EdgeCase_Load_1" : "AsyncRepack_Phase1", () => loaded = true);
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (!loaded && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (!loaded || !_atlasManager.HasHitHighWatermark)
            {
                FailRepack("Initial batch did not finish and reach the high watermark.");
                yield break;
            }

            if (_recording)
            {
                ShowRecordingCase("重排前 · 初始图片已装入", "Before repack · Initial batch loaded");
                yield return new WaitForSecondsRealtime(RecordingHoldSeconds);
                ShowRecordingCase("释放图片并触发双缓冲重排", "Releasing sprites and triggering repack");
            }

            float peak = _atlasManager.GetActualUsagePercentage();
            for (int i = keep; i < batch.Count; i++)
            {
                var item = batch[i];
                _expectedViews.Remove(i);
                ActiveStrategy.ReleaseSprite(item.atlas, item.sprite, _imagePool[i]);
                _imagePool[i].sprite = null;
                _imageNamePool[i].text = "Released";
                _simulatedCache.Remove($"{item.atlas}_{item.sprite}");
            }

            float retained = _atlasManager.GetActualUsagePercentage();
            if (retained >= peak || retained <= 0f)
            {
                FailRepack($"Expected retained usage between zero and {peak}, got {retained}.");
                yield break;
            }
            _atlasManager.HighWatermark = Mathf.Lerp(retained, peak, 0.75f);
            _atlasManager.LowWatermark = Mathf.Lerp(retained, peak, 0.25f);
            deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (!_atlasManager.IsRepacking && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (!_atlasManager.IsRepacking)
            {
                FailRepack("Watermark repack did not start.");
                yield break;
            }

            var oldTexture = _atlasManager.runtimeAtlas;
            bool resumed = !submitDuringRepack;
            if (submitDuringRepack)
            {
                var extra = _allSprites.Except(batch).OrderBy(_ => rng.Next()).Take(50).ToList();
                RunBatch(extra, keep, "EdgeCase_Load_2_DuringRepack", () => resumed = true);
            }
            deadline = Time.realtimeSinceStartupAsDouble + 15;
            while ((_atlasManager.IsRepacking || !resumed) && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            if (_atlasManager.IsRepacking || !resumed || _atlasManager.runtimeAtlas == oldTexture)
            {
                FailRepack("Repack did not swap the texture and complete outstanding requests.");
                yield break;
            }
            Debug.Log(submitDuringRepack ? "[EdgeCase] 边界测试结束。" : "[AsyncRepack] 分帧重排执行完毕！");
        }
        finally
        {
            _atlasManager.HighWatermark = originHighWatermark;
            _atlasManager.LowWatermark = originLowWatermark;
        }
    }

    private void FailRepack(string reason)
    {
        if (_case != null) _case.reason = reason;
        Debug.LogWarning("[AsyncRepack] " + reason);
    }

    public void TestAsyncRepackEdgeCase()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [Test 9] 异步重排边界工况测试：重排期间的突发干扰 | Mode: {CurrentMode} ---");
        if (CurrentMode != AtlasTestMode.Dynamic) return;
        StartCoroutine(ObserveRoutine(RepackRoutine(true)));
    }

    // ==========================================
    // 程序化入口（供 REST/MCP 自动化与人工菜单共用；UI 按钮仍走原方法）
    // ==========================================

    /// <summary>当前场景中的 Demo 实例（Start 时登记）。</summary>
    public static AtlasManagerTest Instance { get; private set; }

    /// <summary>可按名字触发的 Demo 测试名（大小写不敏感，不含 "Test" 前缀也可）。</summary>
    public static readonly string[] AvailableTests =
    {
        "SpaceLocality", "LifecycleFragmentation", "BaselinePrewarm",
        "Random80Global", "Extreme4PerAtlas", "ScrollMagnified50",
        "AsyncRepack", "AsyncRepackEdgeCase"
    };

    /// <summary>
    /// 按名字触发一个 Demo 测试。返回是否成功找到并触发。
    /// 需在 Play 模式且场景中存在 AtlasManagerTest。
    /// </summary>
    public static bool RunTest(string testName)
    {
        return Instance != null && !Instance.SuiteRunning && !Instance._profiling && !Instance._recording && Instance.InvokeTest(testName);
    }

    private bool InvokeTest(string testName)
    {
        if (string.IsNullOrWhiteSpace(testName))
        {
            Debug.LogError("[AtlasManagerTest] 测试名不能为空。可用: " + string.Join(", ", AvailableTests));
            return false;
        }

        string normalized = testName.Trim();
        if (!normalized.StartsWith("Test", System.StringComparison.OrdinalIgnoreCase))
            normalized = "Test" + normalized;

        var method = typeof(AtlasManagerTest).GetMethod(normalized,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        if (method == null || method.GetParameters().Length != 0)
        {
            Debug.LogError($"[AtlasManagerTest] 未找到测试: {testName}。可用: {string.Join(", ", AvailableTests)}");
            return false;
        }

        Debug.Log($"[AtlasManagerTest] 程序化触发测试: {normalized}");
        method.Invoke(this, null);
        return true;
    }

    // ==========================================
    // 核心探针框架
    // ==========================================

    private void RunBatch(List<(string atlas, string sprite)> selectedSprites, int poolStartIndex, string testName, Action onFinished = null)
    {
        if (selectedSprites.Count == 0) return;

        int targetCount = selectedSprites.Count;
        int loadedCount = 0;
        int newSpriteCount = 0;
        int cachedSpriteCount = 0;
        float totalNewAreaPixels = 0f;

        System.Diagnostics.Stopwatch stopwatch = new System.Diagnostics.Stopwatch();
        stopwatch.Start();

        for (int i = 0; i < targetCount; i++)
        {
            var item = selectedSprites[i];
            int imgIndex = (poolStartIndex + i) % IMAGE_POOL_SIZE;
            var trackedCase = _case;
            if (trackedCase != null)
            {
                _expectedViews[imgIndex] = item;
                _pendingCallbacks++;
            }
            var img = _imagePool[imgIndex];
            var txt = _imageNamePool[imgIndex];

            txt.text = $"{item.atlas}/{item.sprite}";
            string spriteKey = $"{item.atlas}_{item.sprite}";
            bool isNew = !_simulatedCache.Contains(spriteKey);

            if (isNew)
            {
                _simulatedCache.Add(spriteKey);
                newSpriteCount++;
            }
            else
            {
                cachedSpriteCount++;
            }

            bool isNewForCallback = isNew;

            Action onComplete = () =>
            {
                if (trackedCase != null && trackedCase == _case) _pendingCallbacks--;
                if (isNewForCallback && img != null && img.sprite != null)
                {
                    float area = img.sprite.rect.width * img.sprite.rect.height;
                    lock (_statsLock)
                    {
                        totalNewAreaPixels += area;
                    }
                }

                int currentLoaded = System.Threading.Interlocked.Increment(ref loadedCount);
                if (currentLoaded >= targetCount)
                {
                    stopwatch.Stop();
                    onFinished?.Invoke();
                    float areaMP = totalNewAreaPixels / 1000000f;
                    Debug.Log($"[{testName}] Batch Info: {targetCount} req. Time: {stopwatch.ElapsedMilliseconds} ms. Hits: {cachedSpriteCount}, Misses: {newSpriteCount}. NEW Area: {areaMP:F2} MP.");
                }
            };

            ActiveStrategy.LoadSprite(item.atlas, item.sprite, img, onComplete);
        }
    }

    // ==========================================
    // 抽象层调用
    // ==========================================

    private void RepackageAll()
    {
        ActiveStrategy.RepackImmediate();
    }

    private void ClearAll()
    {
        StopScrollingTest();
        _simulatedCache.Clear();

        ActiveStrategy.FreeAll();

        for (int i = 0; i < _imagePool.Count; i++)
        {
            if (_imagePool[i] != null) _imagePool[i].sprite = null;
        }
        for (int i = 0; i < _imageNamePool.Count; i++)
        {
            if (_imageNamePool[i] != null) _imageNamePool[i].text = "";
        }
    }

    // ==========================================
    // UI 生成与底层设施
    // ==========================================

    private void CreateDebugUI()
    {
        EnsureCanvas();

        GameObject panelGo = new GameObject("DebugTestPanel");
        panelGo.transform.SetParent(_canvas.transform, false);
        RectTransform panelRt = panelGo.AddComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0, 0);
        panelRt.anchorMax = new Vector2(0, 1);
        panelRt.pivot = new Vector2(0, 0.5f);
        panelRt.offsetMin = new Vector2(0, 0);
        panelRt.offsetMax = new Vector2(340, 0);

        Image panelBg = panelGo.AddComponent<Image>();
        panelBg.color = new Color(0, 0, 0, 0.8f);

        VerticalLayoutGroup vlg = panelGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 40, 20);
        vlg.spacing = 8;
        vlg.childControlHeight = false;
        vlg.childForceExpandHeight = false;

        _modeDisplayText = CreateTextLabel(panelGo.transform, GetModeString());
        CreateWatermarkDisplay(panelGo.transform);
        var languageButton = CreateButton(panelGo.transform, "", ToggleLanguage, allowDuringSuite: true);
        BindLabel(languageButton, "English", "中文");
        CreateLocalizedButton(panelGo.transform, "侧栏采样 A · 110 次请求", "Sidebar A · 110 requests", StartSidebarProfile);
        CreateLocalizedButton(panelGo.transform, "侧栏采样 B · 分帧上传", "Sidebar B · Upload budget", StartBudgetedSidebarProfile);
        CreateRecordingControls(panelGo.transform);
        CreateLocalizedButton(panelGo.transform, "0. 切换测试模式", "0. Switch Test Mode", ToggleMode);
        CreateLocalizedButton(panelGo.transform, "1. 空间局部性(重度UI)", "1. Spatial Locality", TestSpaceLocality);
        CreateLocalizedButton(panelGo.transform, "2. 时间局部性(长滚动)", "2. Temporal Locality", ToggleScrollingTest);
        CreateLocalizedButton(panelGo.transform, "3. 碎片生命周期(切界面)", "3. Fragmentation and Lifecycle", TestLifecycleFragmentation);
        CreateLocalizedButton(panelGo.transform, "4. Baseline(纯净加载)", "4. Baseline Prewarm", TestBaselinePrewarm);
        CreateLocalizedButton(panelGo.transform, "5. 随机全局80张图", "5. 80 Random Sprites", TestRandom80Global);
        CreateLocalizedButton(panelGo.transform, "6. 极限工况(每图集4张)", "6. Four Sprites per Atlas", TestExtreme4PerAtlas);
        CreateLocalizedButton(panelGo.transform, "7. 滚动放大(并发50张)", "7. Load 50 Concurrently", TestScrollMagnified50);
        CreateLocalizedButton(panelGo.transform, "8. [验证] 异步双缓冲重排", "8. Async Double-Buffer Repack", TestAsyncRepack);
        CreateLocalizedButton(panelGo.transform, "9. [验证] 异步重排边界中断", "9. Requests During Repack", TestAsyncRepackEdgeCase);
        CreateLocalizedButton(panelGo.transform, "10. 清除所有", "10. Clear All", ClearAll);
        CreateLocalizedButton(panelGo.transform, "11. 强制重排", "11. Force Repack", RepackageAll);
    }

    private string Local(string chinese, string english) => demoLanguage == Language.Chinese ? chinese : english;

    private void BindLabel(Text label, string chinese, string english)
    {
        _localizedLabels.Add((label, chinese, english));
        label.text = Local(chinese, english);
    }

    private void CreateLocalizedButton(Transform parent, string chinese, string english, UnityEngine.Events.UnityAction action)
    {
        BindLabel(CreateButton(parent, "", action), chinese, english);
    }

    private void ToggleLanguage()
    {
        demoLanguage = demoLanguage == Language.Chinese ? Language.English : Language.Chinese;
        foreach (var (label, chinese, english) in _localizedLabels) label.text = Local(chinese, english);
        _modeDisplayText.text = GetModeString();
        RefreshWatermarkUI();
        RefreshRecordingLabels();
    }

    private string GetModeString()
    {
        return Local($"模式: {CurrentMode}", $"Mode: {CurrentMode}");
    }

    private void ToggleMode()
    {
        CurrentMode = CurrentMode == AtlasTestMode.Dynamic ? AtlasTestMode.Traditional : AtlasTestMode.Dynamic;
        if (_modeDisplayText != null) _modeDisplayText.text = GetModeString();

        Debug.Log($"\n[AtlasTest] ---------------- 已切换至 {CurrentMode} 模式 ----------------");
        SetRandom();
        ClearAll();
    }

    private void SetRandom()
    {
        rng = new System.Random(Cfg.randomSeed);
    }

    private Text CreateTextLabel(Transform parent, string text)
    {
        GameObject txtGo = new GameObject("ModeText");
        txtGo.transform.SetParent(parent, false);
        RectTransform txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.sizeDelta = new Vector2(300, 35);

        Text txtComponent = txtGo.AddComponent<Text>();
        txtComponent.text = text;
        txtComponent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txtComponent.fontSize = 20;
        txtComponent.alignment = TextAnchor.MiddleCenter;
        txtComponent.color = Color.yellow;
        return txtComponent;
    }

    private void CreateWatermarkDisplay(Transform parent)
    {
        GameObject rootGo = new GameObject("WatermarkDisplay");
        rootGo.transform.SetParent(parent, false);

        RectTransform rootRt = rootGo.AddComponent<RectTransform>();
        rootRt.sizeDelta = new Vector2(300, 128);

        LayoutElement layout = rootGo.AddComponent<LayoutElement>();
        layout.preferredWidth = 300;
        layout.preferredHeight = 128;

        Image rootBg = rootGo.AddComponent<Image>();
        rootBg.color = new Color(1f, 1f, 1f, 0.08f);

        GameObject titleGo = new GameObject("Title");
        titleGo.transform.SetParent(rootGo.transform, false);
        RectTransform titleRt = titleGo.AddComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0, 1);
        titleRt.anchorMax = new Vector2(1, 1);
        titleRt.offsetMin = new Vector2(10, -34);
        titleRt.offsetMax = new Vector2(-10, -8);

        Text titleText = titleGo.AddComponent<Text>();
        BindLabel(titleText, "动态图集水位监控", "Atlas Watermarks");
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        titleText.fontSize = 16;
        titleText.alignment = TextAnchor.MiddleLeft;
        titleText.color = Color.cyan;

        GameObject detailGo = new GameObject("Detail");
        detailGo.transform.SetParent(rootGo.transform, false);
        RectTransform detailRt = detailGo.AddComponent<RectTransform>();
        detailRt.anchorMin = new Vector2(0, 1);
        detailRt.anchorMax = new Vector2(1, 1);
        detailRt.offsetMin = new Vector2(10, -88);
        detailRt.offsetMax = new Vector2(-10, -36);

        _watermarkDisplayText = detailGo.AddComponent<Text>();
        _watermarkDisplayText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _watermarkDisplayText.fontSize = 13;
        _watermarkDisplayText.alignment = TextAnchor.UpperLeft;
        _watermarkDisplayText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _watermarkDisplayText.verticalOverflow = VerticalWrapMode.Overflow;
        _watermarkDisplayText.color = Color.white;

        GameObject barGo = new GameObject("UsageBar");
        barGo.transform.SetParent(rootGo.transform, false);
        _watermarkBarRect = barGo.AddComponent<RectTransform>();
        _watermarkBarRect.anchorMin = new Vector2(0.5f, 0);
        _watermarkBarRect.anchorMax = new Vector2(0.5f, 0);
        _watermarkBarRect.pivot = new Vector2(0.5f, 0);
        _watermarkBarRect.sizeDelta = new Vector2(260, 24);
        _watermarkBarRect.anchoredPosition = new Vector2(0, 12);

        Image barBg = barGo.AddComponent<Image>();
        barBg.color = new Color(0.12f, 0.12f, 0.12f, 1f);

        GameObject actualGo = new GameObject("ActualFill");
        actualGo.transform.SetParent(barGo.transform, false);
        _actualUsageFillRect = actualGo.AddComponent<RectTransform>();
        _actualUsageFillRect.anchorMin = new Vector2(0, 0);
        _actualUsageFillRect.anchorMax = new Vector2(0, 1);
        _actualUsageFillRect.pivot = new Vector2(0, 0.5f);
        _actualUsageFillRect.sizeDelta = new Vector2(0, 0);
        _actualUsageFillRect.anchoredPosition = Vector2.zero;

        Image actualFill = actualGo.AddComponent<Image>();
        actualFill.color = new Color(0.2f, 0.95f, 0.45f, 0.95f);

        GameObject estimatedGo = new GameObject("EstimatedFill");
        estimatedGo.transform.SetParent(barGo.transform, false);
        _estimatedUsageFillRect = estimatedGo.AddComponent<RectTransform>();
        _estimatedUsageFillRect.anchorMin = new Vector2(0, 0);
        _estimatedUsageFillRect.anchorMax = new Vector2(0, 1);
        _estimatedUsageFillRect.pivot = new Vector2(0, 0.5f);
        _estimatedUsageFillRect.sizeDelta = new Vector2(0, 0);
        _estimatedUsageFillRect.anchoredPosition = Vector2.zero;

        Image estimatedFill = estimatedGo.AddComponent<Image>();
        estimatedFill.color = new Color(0.15f, 0.7f, 1f, 0.45f);

        GameObject lowLineGo = new GameObject("LowWatermarkLine");
        lowLineGo.transform.SetParent(barGo.transform, false);
        _lowWatermarkLineRect = lowLineGo.AddComponent<RectTransform>();
        _lowWatermarkLineRect.anchorMin = new Vector2(0, 0);
        _lowWatermarkLineRect.anchorMax = new Vector2(0, 1);
        _lowWatermarkLineRect.pivot = new Vector2(0.5f, 0.5f);
        _lowWatermarkLineRect.sizeDelta = new Vector2(2, 0);

        Image lowLine = lowLineGo.AddComponent<Image>();
        lowLine.color = new Color(1f, 0.9f, 0.2f, 1f);

        GameObject highLineGo = new GameObject("HighWatermarkLine");
        highLineGo.transform.SetParent(barGo.transform, false);
        _highWatermarkLineRect = highLineGo.AddComponent<RectTransform>();
        _highWatermarkLineRect.anchorMin = new Vector2(0, 0);
        _highWatermarkLineRect.anchorMax = new Vector2(0, 1);
        _highWatermarkLineRect.pivot = new Vector2(0.5f, 0.5f);
        _highWatermarkLineRect.sizeDelta = new Vector2(2, 0);

        Image highLine = highLineGo.AddComponent<Image>();
        highLine.color = new Color(1f, 0.35f, 0.35f, 1f);
    }

    private void RefreshWatermarkUI()
    {
        if (_watermarkDisplayText == null || _watermarkBarRect == null) return;

        float high = 0f, low = 0f, estimated = 0f, actual = 0f;
        bool hasHighHit = false, hasLowHit = false, isRepacking = false;

        if (_atlasManager != null)
        {
            high = Mathf.Clamp01(_atlasManager.HighWatermark);
            low = Mathf.Clamp01(_atlasManager.LowWatermark);
            estimated = Mathf.Clamp01(_atlasManager.GetEstimatedUsagePercentage());
            actual = Mathf.Clamp01(_atlasManager.GetActualUsagePercentage());
            hasHighHit = _atlasManager.HasHitHighWatermark;
            hasLowHit = _atlasManager.HasHitLowWatermark;
            isRepacking = _atlasManager.IsRepacking;
        }

        _watermarkDisplayText.text = demoLanguage == Language.Chinese
            ? $"模式: {CurrentMode}  状态: {(isRepacking ? "重排中" : "空闲")}\n" +
            $"当前占用 估算:{estimated:P1}  实际:{actual:P1}\n" +
            $"上水位:{high:P0} {(hasHighHit ? "已触发" : "未触发")}  下水位:{low:P0} {(hasLowHit ? "已触发" : "未触发")}\n" +
            "绿=实际占用  蓝=估算占用"
            : $"{CurrentMode}  ·  {(isRepacking ? "Repacking" : "Idle")}\n" +
            $"Estimated: {estimated:P1}  Actual: {actual:P1}\n" +
            $"High: {high:P0}{(hasHighHit ? " hit" : "")}  Low: {low:P0}{(hasLowHit ? " hit" : "")}\n" +
            "Green: actual  Blue: estimated";

        float barWidth = _watermarkBarRect.rect.width;
        if (barWidth <= 0f) barWidth = _watermarkBarRect.sizeDelta.x;

        SetWatermarkBarWidth(_actualUsageFillRect, barWidth, actual);
        SetWatermarkBarWidth(_estimatedUsageFillRect, barWidth, estimated);
        SetWatermarkLinePosition(_lowWatermarkLineRect, barWidth, low);
        SetWatermarkLinePosition(_highWatermarkLineRect, barWidth, high);
    }

    private void SetWatermarkBarWidth(RectTransform rect, float barWidth, float ratio)
    {
        if (rect != null) rect.sizeDelta = new Vector2(barWidth * Mathf.Clamp01(ratio), 0f);
    }

    private void SetWatermarkLinePosition(RectTransform rect, float barWidth, float ratio)
    {
        if (rect != null) rect.anchoredPosition = new Vector2(barWidth * Mathf.Clamp01(ratio), 0f);
    }

    private Text CreateButton(Transform parent, string text, UnityEngine.Events.UnityAction action, bool allowDuringSuite = false)
    {
        GameObject btnGo = new GameObject("TestButton");
        btnGo.transform.SetParent(parent, false);
        RectTransform btnRt = btnGo.AddComponent<RectTransform>();
        btnRt.sizeDelta = new Vector2(300, 36);

        Image btnImg = btnGo.AddComponent<Image>();
        btnImg.color = new Color(0.2f, 0.6f, 1f, 1f);

        Button btn = btnGo.AddComponent<Button>();
        btn.onClick.AddListener(() => { if (!_profiling && (allowDuringSuite || (!SuiteRunning && !_recording))) action(); });

        GameObject txtGo = new GameObject("Text");
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(5, 5);
        txtRt.offsetMax = new Vector2(-5, -5);

        Text txtComponent = txtGo.AddComponent<Text>();
        txtComponent.text = text;
        txtComponent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txtComponent.alignment = TextAnchor.MiddleCenter;
        txtComponent.color = Color.white;
        txtComponent.resizeTextForBestFit = true;
        txtComponent.resizeTextMinSize = 14;
        txtComponent.resizeTextMaxSize = 22;
        return txtComponent;
    }

    private void EnsureCanvas()
    {
        if (_canvas == null)
        {
            GameObject canvasGo = new GameObject("TestCanvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
        }
    }

    private Transform CreateContainer()
    {
        EnsureCanvas();

        GameObject scrollView = new GameObject("ScrollView");
        scrollView.transform.SetParent(_canvas.transform, false);
        RectTransform scrollRt = scrollView.AddComponent<RectTransform>();

        scrollRt.anchorMin = new Vector2(0, 0);
        scrollRt.anchorMax = new Vector2(1, 1);
        scrollRt.offsetMin = new Vector2(SidebarWidth, 0);
        scrollRt.offsetMax = new Vector2(0, 0);

        Image scrollBg = scrollView.AddComponent<Image>();
        scrollBg.color = new Color(1, 1, 1, 0.01f);
        scrollView.AddComponent<RectMask2D>();

        ScrollRect scrollRect = _spriteScroll = scrollView.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.scrollSensitivity = 25f;

        GameObject content = new GameObject("ImageContent");
        content.transform.SetParent(scrollView.transform, false);
        RectTransform contentRt = content.AddComponent<RectTransform>();

        contentRt.anchorMin = new Vector2(0, 1);
        contentRt.anchorMax = new Vector2(1, 1);
        contentRt.pivot = new Vector2(0.5f, 1);
        contentRt.offsetMin = new Vector2(0, 0);
        contentRt.offsetMax = new Vector2(0, 0);
        contentRt.sizeDelta = new Vector2(0, 0);

        GridLayoutGroup grid = content.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(80, 80);
        grid.spacing = new Vector2(10, 10);
        grid.constraint = GridLayoutGroup.Constraint.Flexible;
        grid.padding = new RectOffset(10, 10, 10, 10);

        ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.content = contentRt;
        scrollRect.viewport = scrollRt;

        return content.transform;
    }
}
}
