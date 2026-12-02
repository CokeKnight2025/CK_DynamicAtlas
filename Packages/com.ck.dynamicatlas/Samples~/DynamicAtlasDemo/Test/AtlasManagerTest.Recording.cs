using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
public partial class AtlasManagerTest
{
    private const float RecordingHoldSeconds = 2.5f;
    private const float SidebarWidth = 360f;
    private const float PreviewSplit = 0.47f;

    private static readonly string[] RecordingTests =
    {
        "SpaceLocality", "Scrolling", "LifecycleFragmentation", "BaselinePrewarm",
        "Random80Global", "Extreme4PerAtlas", "ScrollMagnified50", "AsyncRepack", "AsyncRepackEdgeCase"
    };

    private bool _recording;
    private bool _showAtlasPreview;
    private int _recordingRound;
    private double _nextRecordingCase;
    private ScrollRect _spriteScroll;
    private RectTransform _previewPanel;
    private PackedAtlasImage _atlasPreview;
    private Text _previewTitle;
    private int _previewVersion = -1;
    private Text _recordingButton;
    private Text _recordingStatus;
    private string _chineseRecordingStatus = "";
    private string _englishRecordingStatus = "";

    private void CreateRecordingControls(Transform parent)
    {
        _recordingButton = CreateButton(parent, "", ToggleRecording, allowDuringSuite: true);
        var previewButton = CreateButton(parent, "", () => _showAtlasPreview = !_showAtlasPreview, allowDuringSuite: true);
        BindLabel(previewButton, "显示 / 隐藏整张图集", "Show / Hide Full Atlas");
        _recordingStatus = CreateTextLabel(parent, "");
        _recordingStatus.rectTransform.sizeDelta = new Vector2(300, 72);
        _recordingStatus.alignment = TextAnchor.MiddleLeft;
        _recordingStatus.fontSize = 17;
        _recordingStatus.color = Color.white;
        RefreshRecordingLabels();

        var panel = new GameObject("RuntimeAtlasPreview", typeof(RectTransform), typeof(Image));
        _previewPanel = (RectTransform)panel.transform;
        _previewPanel.SetParent(_canvas.transform, false);
        _previewPanel.anchorMin = new Vector2(PreviewSplit, 0);
        _previewPanel.anchorMax = Vector2.one;
        _previewPanel.offsetMin = new Vector2(SidebarWidth * (1f - PreviewSplit) + 8f, 12f);
        _previewPanel.offsetMax = new Vector2(-12f, -12f);
        var background = panel.GetComponent<Image>();
        background.color = new Color(0.08f, 0.11f, 0.15f, 1f);
        background.raycastTarget = false;

        _previewTitle = CreateTextLabel(_previewPanel, GetPreviewTitle());
        _previewTitle.color = Color.white;
        _previewTitle.raycastTarget = false;
        _previewTitle.rectTransform.anchorMin = new Vector2(0, 1);
        _previewTitle.rectTransform.anchorMax = Vector2.one;
        _previewTitle.rectTransform.offsetMin = new Vector2(12, -46);
        _previewTitle.rectTransform.offsetMax = new Vector2(-12, -6);

        var viewport = new GameObject("TextureViewport", typeof(RectTransform));
        var viewportRect = (RectTransform)viewport.transform;
        viewportRect.SetParent(_previewPanel, false);
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(12, 12);
        viewportRect.offsetMax = new Vector2(-12, -52);

        var square = new GameObject("AtlasBounds", typeof(RectTransform), typeof(Image));
        square.transform.SetParent(viewportRect, false);
        var squareBackground = square.GetComponent<Image>();
        squareBackground.color = new Color(0.14f, 0.18f, 0.23f, 1f);
        squareBackground.raycastTarget = false;
        var aspect = square.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        var texture = new GameObject("RuntimeAtlasImage", typeof(RectTransform), typeof(PackedAtlasImage));
        _atlasPreview = texture.GetComponent<PackedAtlasImage>();
        _atlasPreview.rectTransform.SetParent(square.transform, false);
        _atlasPreview.rectTransform.anchorMin = Vector2.zero;
        _atlasPreview.rectTransform.anchorMax = Vector2.one;
        _atlasPreview.rectTransform.offsetMin = Vector2.zero;
        _atlasPreview.rectTransform.offsetMax = Vector2.zero;
        _atlasPreview.Cache = (SpriteAssetCache)_atlasManager.Handler;
        _atlasPreview.raycastTarget = false;
        panel.SetActive(false);
        _showAtlasPreview = true;
        RefreshAtlasPreview();
    }

    private void RefreshAtlasPreview()
    {
        bool visible = _showAtlasPreview && CurrentMode == AtlasTestMode.Dynamic;
        if (_previewPanel.gameObject.activeSelf != visible)
        {
            _previewPanel.gameObject.SetActive(visible);
            var scroll = (RectTransform)_spriteScroll.transform;
            scroll.anchorMax = new Vector2(visible ? PreviewSplit : 1f, 1f);
            scroll.offsetMax = new Vector2(visible ? SidebarWidth * (1f - PreviewSplit) : 0f, 0f);
            _spriteScroll.GetComponent<Image>().color = visible
                ? new Color(0.08f, 0.11f, 0.15f, 1f)
                : new Color(1f, 1f, 1f, 0.01f);
            foreach (var label in _imageNamePool) label.gameObject.SetActive(!visible);
            if (!visible)
                foreach (var image in _imagePool) image.gameObject.SetActive(true);
            _previewVersion = -1;
        }

        if (!visible) return;
        var texture = _atlasManager.runtimeAtlas;
        if (_atlasPreview.texture != texture)
        {
            _atlasPreview.texture = texture;
            _previewTitle.text = GetPreviewTitle();
        }

        if (_previewVersion != _atlasPreview.Cache.PreviewVersion)
        {
            _previewVersion = _atlasPreview.Cache.PreviewVersion;
            _atlasPreview.SetVerticesDirty();
        }
        foreach (var image in _imagePool)
        {
            bool hasSprite = image.sprite != null;
            if (image.gameObject.activeSelf != hasSprite) image.gameObject.SetActive(hasSprite);
        }
    }

    private void ToggleRecording()
    {
        if (_recording)
        {
            if (SuiteRunning)
            {
                _suite.state = "cancelled";
                if (_case != null) _case.state = "cancelled";
                _case = null;
                StopScrollingTest();
                _atlasManager.HighWatermark = originHighWatermark;
                _atlasManager.LowWatermark = originLowWatermark;
            }
            SetRecordingStatus($"第 {_recordingRound} 轮 · 已停止", $"Round {_recordingRound} · Stopped");
            EndRecording();
            return;
        }
        if (SuiteRunning || _atlasManager.IsRepacking) return;

        _recording = true;
        BeginSuite(AtlasTestMode.Dynamic);
        _showAtlasPreview = true;
        _recordingRound = 1;
        _nextRecordingCase = 0;
        RefreshRecordingLabels();
    }

    private void EndRecording()
    {
        _recording = false;
        RefreshRecordingLabels();
    }

    private string GetPreviewTitle()
    {
        string title = Local("运行时图集", "Runtime Atlas");
        var texture = _atlasManager.runtimeAtlas;
        return texture == null ? title : $"{title}  ·  {texture.width} × {texture.height}";
    }

    private void RefreshRecordingLabels()
    {
        _recordingButton.text = _recording
            ? Local("停止自动测试循环", "Stop Test Loop")
            : Local("开始自动测试循环", "Start Test Loop");
        _recordingStatus.text = Local(_chineseRecordingStatus, _englishRecordingStatus);
        if (_previewTitle != null) _previewTitle.text = GetPreviewTitle();
    }

    private void SetRecordingStatus(string chinese, string english)
    {
        _chineseRecordingStatus = chinese;
        _englishRecordingStatus = english;
        _recordingStatus.text = Local(chinese, english);
    }

    private void ShowRecordingCase(string chineseDetail, string englishDetail)
    {
        var (chinese, english) = _case.testName switch
        {
            "SpaceLocality" => ("空间局部性", "Spatial Locality"),
            "Scrolling" => ("时间局部性 · 滚动加载", "Temporal Locality · Scrolling"),
            "LifecycleFragmentation" => ("碎片与生命周期", "Fragmentation and Lifecycle"),
            "BaselinePrewarm" => ("冷启动预热", "Baseline Prewarm"),
            "Random80Global" => ("全局随机 80 张", "80 Random Sprites"),
            "Extreme4PerAtlas" => ("每图集 4 张", "Four Sprites per Atlas"),
            "ScrollMagnified50" => ("并发加载 50 张", "Load 50 Concurrently"),
            "AsyncRepack" => ("异步双缓冲重排", "Async Double-Buffer Repack"),
            "AsyncRepackEdgeCase" => ("重排期间提交请求", "Requests During Repack"),
            _ => (_case.testName, _case.testName)
        };
        int total = _suite.results.Count + _remainingCases.Count;
        string progress = $"{_suite.results.Count}/{total}";
        SetRecordingStatus($"第 {_recordingRound} 轮 · {progress}  {chinese}\n{chineseDetail}",
            $"Round {_recordingRound} · {progress}  {english}\n{englishDetail}");
    }
}
}
