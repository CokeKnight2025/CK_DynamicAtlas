using CK.DynamicAtlas.Runtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public enum AtlasTestMode
{
    Dynamic,     // 使用动态图集 AtlasManager
    Traditional  // 使用原生对比的 TraditionalAtlasManager
}

public class AtlasManagerTest : MonoBehaviour
{
    // ==========================================
    // 抽象策略层 (Strategy Pattern)
    // ==========================================
    private interface IAtlasStrategy
    {
        void LoadSprite(string atlasName, string spriteName, Image image, Action onComplete);
        void ReleaseSprite(string atlasName, string spriteName, Image image); // [新增] 用于底层引用解绑
        void FreeAll();
        void RepackImmediate();
    }

    private class DynamicStrategy : IAtlasStrategy
    {
        private readonly AtlasManager _manager;
        private readonly SpriteHandler _handler; // [新增] 注入独立的图集应用层处理逻辑

        // 通过构造函数注入非单例的 AtlasManager 与处理逻辑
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
            _handler.FreeAll(); // 连带释放Sprite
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
            // 传统模式通常依赖于场景销毁或 Resources.UnloadUnusedAssets，此处仅清空引用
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

    private float originHighWatermark;
    private float originLowWatermark;

    private void Start()
    {
        // 获取或添加非单例的 AtlasManager
        _atlasManager = GetComponent<AtlasManager>();
        if (_atlasManager == null)
        {
            _atlasManager = gameObject.AddComponent<AtlasManager>();
        }

        _atlasManager.Init(DynamicAtlasConfig.Default); // 使用默认配置初始化

        // [重构] 初始化并注入分离出的 SpriteHandler
        var spriteHandler = new SpriteHandler(_atlasManager);

        // 初始化策略
        _dynamicStrategy = new DynamicStrategy(_atlasManager, spriteHandler);
        _traditionalStrategy = new TraditionalStrategy();

        Initialize();
        CreateDebugUI();
    }

    private void Initialize()
    {
        SetRandom();
        LoadAllAtlasData();

        EnsureCanvas();
        Transform container = CreateContainer();

        for (int i = 0; i < IMAGE_POOL_SIZE; i++)
        {
            GameObject go = new GameObject($"Image_{i}");
            go.transform.SetParent(container, false);
            Image img = go.AddComponent<Image>();
            _imagePool.Add(img);

            go = new GameObject($"ImageName_{i}");
            go.transform.SetParent(container, false);
            Text txt = go.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 14;
            txt.alignment = TextAnchor.UpperCenter;
            txt.color = Color.black;
            _imageNamePool.Add(txt);
        }

        // 使用组件引用替换 Instance
        originHighWatermark = _atlasManager.HighWatermark;
        originLowWatermark = _atlasManager.LowWatermark;
    }

    private void LoadAllAtlasData()
    {
        _allSprites.Clear();
        _allAtlases.Clear();
        string manifestFileName = "AtlasManifest.txt";

        try
        {
            string[] atlasNames = StreamingAssetFile.ReadAllLines(manifestFileName);
            if (atlasNames == null || atlasNames.Length == 0) return;

            _allAtlases.AddRange(atlasNames);

            foreach (string atlasName in atlasNames)
            {
                if (string.IsNullOrWhiteSpace(atlasName)) continue;
                string configFilePath = $"Atlas/{atlasName}.txt";

                try
                {
                    string[] lines = StreamingAssetFile.ReadAllLines(configFilePath);
                    if (lines == null) continue;

                    foreach (string line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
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
        var selectedSprites = _allSprites.Where(s => s.atlas == _allAtlases[0] || s.atlas == _allAtlases[1]).OrderBy(_ => rng.Next()).Take(80).ToList();
        RunBatch(selectedSprites, 0, "SpaceLocalityTest");
    }

    public void TestLifecycleFragmentation()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [Test 3] 碎片与生命周期测试：界面切换复用 | Mode: {CurrentMode} ---");
        StartCoroutine(LifecycleRoutine());
    }

    private IEnumerator LifecycleRoutine()
    {
        var spritesA = _allSprites.Where(s => s.atlas == _allAtlases[rng.Next(_allAtlases.Count)]).OrderBy(_ => rng.Next()).Take(50).ToList();
        RunBatch(spritesA, 0, "Lifecycle_StepA_Load");
        yield return new WaitForSeconds(2.0f);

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
            StartCoroutine(ScrollingRoutine());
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
            yield return new WaitForSeconds(0.2f);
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
        var batch = _allSprites.GroupBy(s => s.atlas).SelectMany(g => g.OrderBy(_ => rng.Next()).Take(4)).OrderBy(_ => rng.Next()).ToList();
        RunBatch(batch, 0, "Extreme4PerAtlas");
    }

    public void TestScrollMagnified50()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [新增] 滚动放大版：一次性随机获取50张全局图片 | Mode: {CurrentMode} ---");
        var batch = _allSprites.OrderBy(_ => rng.Next()).Take(50).ToList();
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
        StartCoroutine(AsyncRepackRoutine());
    }

    private IEnumerator AsyncRepackRoutine()
    {

        // 设定极其敏感的水位线：面积超过 5% 即触顶，跌破 2% 即重排
        _atlasManager.HighWatermark = 0.05f;
        _atlasManager.LowWatermark = 0.02f;

        Debug.Log($"[AsyncRepack] 临时水位线配置 -> High: {_atlasManager.HighWatermark:P0}, Low: {_atlasManager.LowWatermark:P0}");

        // 2. 加载图片以突破 HighWatermark
        Debug.Log("[AsyncRepack] Phase 1: 加载 150 张图片，突破高水位线...");
        int loadCount = Mathf.Min(150, _allSprites.Count);
        var batchToLoad = _allSprites.OrderBy(_ => rng.Next()).Take(loadCount).ToList();

        // 前30个设为“保留区”(用于验证重排后不闪烁)，后120个设为“卸载区”
        var keepBatch = batchToLoad.Take(30).ToList();
        var removeBatch = batchToLoad.Skip(30).ToList();

        RunBatch(batchToLoad, 0, "AsyncRepack_Phase1");
        yield return new WaitForSeconds(1.0f); // 等待图片加载并绘制完毕

        // 3. 开始释放大量图片，强行跌破 LowWatermark
        Debug.Log($"[AsyncRepack] Phase 2: 集中卸载 {removeBatch.Count} 张图片，准备触发异步分帧重排...");
        for (int i = 0; i < removeBatch.Count; i++)
        {
            var item = removeBatch[i];
            int imgIndex = (30 + i) % IMAGE_POOL_SIZE;
            var img = _imagePool[imgIndex];

            // 调用新增的解绑接口，并清除UI与缓存
            ActiveStrategy.ReleaseSprite(item.atlas, item.sprite, img);
            img.sprite = null;
            _imageNamePool[imgIndex].text = "Released";
            _simulatedCache.Remove($"{item.atlas}_{item.sprite}");
        }

        // 4. 观察阶段
        Debug.Log("[AsyncRepack] Phase 3: 等待系统执行后台拷贝与 Swap... 请观察前 30 张图片是否发生闪烁或坐标错乱。");
        yield return new WaitForSeconds(1.0f);

        // 5. 还原配置
        _atlasManager.HighWatermark = originHighWatermark;
        _atlasManager.LowWatermark = originLowWatermark;
        Debug.Log("[AsyncRepack] 测试完成，水位线配置已还原。");
    }

    public void TestAsyncRepackEdgeCase()
    {
        StopScrollingTest();
        Debug.Log($"\n--- [Test 9] 异步重排边界工况测试：重排期间的突发干扰 | Mode: {CurrentMode} ---");
        if (CurrentMode != AtlasTestMode.Dynamic) return;
        StartCoroutine(AsyncRepackEdgeCaseRoutine());
    }

    private IEnumerator AsyncRepackEdgeCaseRoutine()
    {
        _atlasManager.HighWatermark = 0.05f;
        _atlasManager.LowWatermark = 0.02f;

        Debug.Log("[EdgeCase] Phase 1: 加载 100 张图片...");
        int loadCount = Mathf.Min(100, _allSprites.Count);
        var batchToLoad = _allSprites.OrderBy(_ => rng.Next()).Take(loadCount).ToList();
        RunBatch(batchToLoad, 0, "EdgeCase_Load_1");

        yield return new WaitForSeconds(1.0f);

        Debug.Log("[EdgeCase] Phase 2: 瞬间卸载 80 张图片触发重排，并在同一帧立刻下达新的 50 张加载指令！");
        // 卸载后80张
        for (int i = 20; i < loadCount; i++)
        {
            var item = batchToLoad[i];
            ActiveStrategy.ReleaseSprite(item.atlas, item.sprite, _imagePool[i]);
            _imagePool[i].sprite = null;
            _simulatedCache.Remove($"{item.atlas}_{item.sprite}");
        }

        // 此时由于跌破低水位，_atlasManager 会在下一帧或本帧末尾开启 Co_RepackAsync 并设 _isRepacking = true
        // 紧接着我们要求再加载 50 张新图 (故意制造拥堵)
        var edgeBatch = _allSprites.OrderBy(_ => rng.Next()).Skip(150).Take(50).ToList();
        RunBatch(edgeBatch, 20, "EdgeCase_Load_2_DuringRepack");

        Debug.Log("[EdgeCase] Phase 3: 观察 AtlasManager 是否成功将新请求挂起，并在重排完毕后安全恢复加载...");
        yield return new WaitForSeconds(1.0f);

        _atlasManager.HighWatermark = originHighWatermark;
        _atlasManager.LowWatermark = originLowWatermark;
        Debug.Log("[EdgeCase] 边界测试结束。");
    }

    // ==========================================
    // 核心探针框架
    // ==========================================

    private void RunBatch(List<(string atlas, string sprite)> selectedSprites, int poolStartIndex, string testName)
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
        vlg.spacing = 8; // 由于按钮增加到了11个，调小间距防止溢出
        vlg.childControlHeight = false;
        vlg.childForceExpandHeight = false;

        _modeDisplayText = CreateTextLabel(panelGo.transform, GetModeString());
        CreateButton(panelGo.transform, "0. 切换测试模式", ToggleMode);
        CreateButton(panelGo.transform, "1. 空间局部性(重度UI)", TestSpaceLocality);
        CreateButton(panelGo.transform, "2. 时间局部性(长滚动)", ToggleScrollingTest);
        CreateButton(panelGo.transform, "3. 碎片生命周期(切界面)", TestLifecycleFragmentation);
        CreateButton(panelGo.transform, "4. Baseline(纯净加载)", TestBaselinePrewarm);

        CreateButton(panelGo.transform, "5. 随机全局80张图", TestRandom80Global);
        CreateButton(panelGo.transform, "6. 极限工况(每图集4张)", TestExtreme4PerAtlas);
        CreateButton(panelGo.transform, "7. 滚动放大(并发50张)", TestScrollMagnified50);

        CreateButton(panelGo.transform, "8. [验证] 异步双缓冲重排", TestAsyncRepack);
        CreateButton(panelGo.transform, "9. [验证] 异步重排边界中断", TestAsyncRepackEdgeCase);

        CreateButton(panelGo.transform, "10. 清除所有", ClearAll);
        CreateButton(panelGo.transform, "11. 强制重排", RepackageAll);
    }

    private string GetModeString()
    {
        return CurrentMode == AtlasTestMode.Dynamic ? "模式: Dynamic" : "模式: Traditional";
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
        rng = new System.Random(19921001);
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

    private void CreateButton(Transform parent, string text, UnityEngine.Events.UnityAction action)
    {
        GameObject btnGo = new GameObject("TestButton");
        btnGo.transform.SetParent(parent, false);
        RectTransform btnRt = btnGo.AddComponent<RectTransform>();

        // 稍微压缩高度适应屏幕
        btnRt.sizeDelta = new Vector2(300, 48);

        Image btnImg = btnGo.AddComponent<Image>();
        btnImg.color = new Color(0.2f, 0.6f, 1f, 1f);

        Button btn = btnGo.AddComponent<Button>();
        btn.onClick.AddListener(action);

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
        scrollRt.offsetMin = new Vector2(360, 0);
        scrollRt.offsetMax = new Vector2(0, 0);

        Image scrollBg = scrollView.AddComponent<Image>();
        scrollBg.color = new Color(1, 1, 1, 0.01f);
        scrollView.AddComponent<RectMask2D>();

        ScrollRect scrollRect = scrollView.AddComponent<ScrollRect>();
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