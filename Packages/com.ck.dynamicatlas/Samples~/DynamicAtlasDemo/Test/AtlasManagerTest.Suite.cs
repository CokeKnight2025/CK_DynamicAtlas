using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CK.DynamicAtlas.Demo
{
public partial class AtlasManagerTest
{
    [Serializable]
    public class CaseResult
    {
        public string testName;
        public string state;
        public int expectedBindings;
        public int actualBindings;
        public string reason;
    }

    [Serializable]
    public class SuiteResult
    {
        public bool success => state == "running" || state == "passed";
        public string runId;
        public string mode;
        public string state;
        public List<CaseResult> results = new List<CaseResult>();
    }

    private SuiteResult _suite;
    private CaseResult _case;
    private readonly Queue<string> _remainingCases = new Queue<string>();
    private readonly Dictionary<int, (string atlas, string sprite)> _expectedViews =
        new Dictionary<int, (string, string)>();
    private int _pendingCallbacks;
    private bool _routineActive;
    private double _deadline;
    private bool SuiteRunning => _suite != null && _suite.state == "running";

    [ContextMenu("Run Dynamic Suite")]
    private void RunDynamicSuite() => StartSuite("Dynamic");

    [ContextMenu("Run Traditional Suite")]
    private void RunTraditionalSuite() => StartSuite("Traditional");

    public static SuiteResult StartSuite(string mode)
    {
        var demo = Instance;
        if (demo == null || demo.SuiteRunning || demo._profiling || demo._recording) return null;
        var selected = demo.CurrentMode;
        if (!string.Equals(mode, "current", StringComparison.OrdinalIgnoreCase) &&
            (!Enum.TryParse(mode, true, out selected) || !Enum.IsDefined(typeof(AtlasTestMode), selected)))
            return null;

        return demo.BeginSuite(selected);
    }

    private SuiteResult BeginSuite(AtlasTestMode selected)
    {
        _case = null;
        if (!_recording || selected != CurrentMode)
        {
            ClearAll();
            if (selected != CurrentMode) ToggleMode();
            SetRandom();
        }
        _suite = new SuiteResult {
            runId = Guid.NewGuid().ToString("N"), mode = selected.ToString(), state = "running"
        };
        _remainingCases.Clear();
        if (_recording)
        {
            foreach (var name in RecordingTests) _remainingCases.Enqueue(name);
            return _suite;
        }
        foreach (var name in AvailableTests)
            if (selected == AtlasTestMode.Dynamic || !name.StartsWith("AsyncRepack", StringComparison.Ordinal))
                _remainingCases.Enqueue(name);
        _remainingCases.Enqueue("Scrolling");
        return _suite;
    }

    public static SuiteResult GetSuiteStatus(string runId)
    {
        var suite = Instance == null ? null : Instance._suite;
        return suite != null && suite.runId == runId ? suite : null;
    }

    private void UpdateSuite()
    {
        if (_recording && _suite.state == "passed")
        {
            _recordingRound++;
            BeginSuite(AtlasTestMode.Dynamic);
        }
        if (!SuiteRunning) return;
        if (_case == null)
        {
            if (_recording && (Time.realtimeSinceStartupAsDouble < _nextRecordingCase || _atlasManager.IsRepacking)) return;
            if (_remainingCases.Count == 0)
            {
                _suite.state = "passed";
                Debug.Log("[AtlasSuite] " + JsonUtility.ToJson(_suite));
                return;
            }
            if (_recording)
                _spriteScroll.verticalNormalizedPosition = 1f;
            else
                ClearAll();
            _expectedViews.Clear();
            _pendingCallbacks = 0;
            _routineActive = false;
            _case = new CaseResult { testName = _remainingCases.Dequeue(), state = "running" };
            _suite.results.Add(_case);
            if (_recording) ShowRecordingCase("运行中", "Running");
            _deadline = Time.realtimeSinceStartupAsDouble + (_case.testName == "Scrolling" ? 120 : 45);
            try
            {
                if (_allAtlases.Count < 3 || _allSprites.Count == 0)
                    _case.reason = "Demo needs a generated Atlas dataset with at least three atlases.";
                else if (_case.testName == "Scrolling") ToggleScrollingTest();
                else if (!InvokeTest(_case.testName)) _case.reason = "Could not start case.";
            }
            catch (Exception e) { _case.reason = e.GetBaseException().Message; }
            return;
        }

        bool timedOut = Time.realtimeSinceStartupAsDouble >= _deadline;
        bool stillRunning = _routineActive || _pendingCallbacks > 0 || (_recording && _atlasManager.IsRepacking);
        if (stillRunning && !timedOut && _case.reason == null) return;
        _case.expectedBindings = _expectedViews.Count;
        foreach (var view in _expectedViews)
        {
            var key = view.Value;
            var sprite = CurrentMode == AtlasTestMode.Traditional
                ? TraditionalAtlasManager.Instance.GetSprite(key.atlas, key.sprite)
                : ((SpriteAssetCache)_atlasManager.Handler).GetSprite(key.atlas, key.sprite);
            if (sprite != null && _imagePool[view.Key].sprite == sprite) _case.actualBindings++;
            else if (_case.reason == null) _case.reason = $"Image_{view.Key} missing {key.atlas}/{key.sprite}";
        }
        if (timedOut) _case.reason = $"Timed out with {_pendingCallbacks} callbacks pending. {_case.reason}";
        if (_case.expectedBindings == 0 && _case.reason == null) _case.reason = "Case requested no visible sprites.";
        _case.state = timedOut ? "timedOut" : _case.reason == null ? "passed" : "failed";
        if (_case.state != "passed")
        {
            _suite.state = _case.state;
            Debug.LogWarning("[AtlasSuite] " + JsonUtility.ToJson(_suite));
            StopScrollingTest();
            _atlasManager.HighWatermark = originHighWatermark;
            _atlasManager.LowWatermark = originLowWatermark;
        }
        if (_recording)
        {
            string bindings = $"{_case.actualBindings}/{_case.expectedBindings}";
            if (_case.state == "passed")
            {
                ShowRecordingCase($"通过 · Sprite {bindings}", $"PASS · {bindings} sprites");
                _nextRecordingCase = Time.realtimeSinceStartupAsDouble + RecordingHoldSeconds;
            }
            else
            {
                ShowRecordingCase($"失败 · Sprite {bindings}\n{_case.reason}", $"FAIL · {bindings} sprites\n{_case.reason}");
                EndRecording();
            }
        }
        _case = null;
    }

    private IEnumerator ObserveRoutine(IEnumerator routine)
    {
        _routineActive = true;
        yield return routine;
        _routineActive = false;
    }
}
}
