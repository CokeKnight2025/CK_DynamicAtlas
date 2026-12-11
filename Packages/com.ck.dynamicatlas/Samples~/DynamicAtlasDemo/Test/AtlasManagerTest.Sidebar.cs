using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CK.DynamicAtlas.Runtime;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
public partial class AtlasManagerTest
{
    [Tooltip("Optional 110 lines of atlas,sprite in request order, including repeats (40 distinct keys).")]
    public TextAsset sidebarTrace;
    [Min(1), Tooltip("Group B only. Maximum uploads per frame across both streamers.")]
    public int sidebarUploadsPerFrame = 20;
    private bool _profiling;
    public bool ProfilingSidebar => _profiling;
    public List<SidebarResult> SidebarResults { get; } = new List<SidebarResult>();

    [Serializable]
    public class SidebarResult
    {
        public string state, group;
        public int maxUploadsPerFrame;
        public bool synthetic, batchMode;
        public int requests, firstFrame = -1, lastFrame = -1, slowestFrame = -1;
        public double firstMs = -1, lastMs = -1, slowestMs;
        public AtlasLoadProfile profile;
        public List<SidebarFrame> frames = new List<SidebarFrame>(64);
        public string[] requestOrder;
    }

    [Serializable]
    public class SidebarFrame
    {
        public int frame, visible, uploads;
        public long effectiveBytes, submittedBytes;
        public double frameMs, applyMs, canvasBuildMs = -1;
    }

    private List<(string atlas, string sprite)> SidebarRequests()
    {
        if (sidebarTrace == null)
        {
            var keys = _allSprites.GroupBy(k => k.atlas).SelectMany(g => g.Take(5)).Distinct().Take(40).ToArray();
            if (keys.Length < 40) keys = _allSprites.Distinct().Take(40).ToArray();
            if (keys.Length < 40) throw new InvalidDataException("Generate the Demo atlas data first.");
            return Enumerable.Range(0, 110).Select(i => keys[i % 40]).ToList();
        }

        var known = new HashSet<(string, string)>(_allSprites);
        var items = new List<(string, string)>();
        foreach (var line in sidebarTrace.text.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var key = line.Split(',');
            if (key.Length != 2 || !known.Contains((key[0].Trim(), key[1].Trim())))
                throw new InvalidDataException("Unknown sidebar entry: " + line);
            items.Add((key[0].Trim(), key[1].Trim()));
        }
        if (items.Count != 110 || items.Distinct().Count() != 40)
            throw new InvalidDataException("Expected 110 requests for 40 distinct sprites.");
        return items;
    }

    public void StartSidebarProfile() => StartSidebarProfile(0);

    public void StartBudgetedSidebarProfile() => StartSidebarProfile(Mathf.Max(1, sidebarUploadsPerFrame));

    private void StartSidebarProfile(int limit)
    {
        if (_profiling || _recording || SuiteRunning || _atlasManager.IsRepacking) return;
        List<(string atlas, string sprite)> requests;
        try { requests = SidebarRequests(); }
        catch (InvalidDataException e) { Debug.LogError(e.Message); return; }
        ClearAll();
        if (CurrentMode != AtlasTestMode.Dynamic) ToggleMode();
        _profiling = true;
        SidebarResults.Clear();
        StartCoroutine(ProfileSidebar(requests, limit));
    }

    // A dedicated, unclipped grid keeps all requested images on screen at any resolution.
    private Image[] CreateSidebarGrid(Transform parent, int count)
    {
        var views = new Image[count];
        for (int i = 0; i < count; ++i)
        {
            var image = new GameObject("Slot " + i, typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2((i % 11) / 11f, (9 - i / 11) / 10f);
            rect.anchorMax = new Vector2((i % 11 + 1) / 11f, (10 - i / 11) / 10f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            views[i] = image;
        }
        return views;
    }

    private IEnumerator ProfileSidebar(List<(string atlas, string sprite)> requests, int limit)
    {
        string group = limit == 0 ? "A" : "B";
        int previousLimit = _atlasManager.MaxUploadsPerFrame;
        var previousProfile = _atlasManager.LoadProfile;
        var panel = new GameObject($"Sidebar {group}", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(_canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(SidebarWidth, 0);
        rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = Color.gray;
        var grid = CreateSidebarGrid(rect, requests.Count);
        var reopen = CreateSidebarGrid(rect, requests.Count);
        var order = requests.Select(key => key.atlas + "," + key.sprite).ToArray();
        var eof = new WaitForEndOfFrame();
        var canvas = ProfilerRecorder.StartNew(ProfilerCategory.Gui, "Canvas.BuildBatch", 1);
        try
        {
            _atlasManager.MaxUploadsPerFrame = limit;
            foreach (string state in new[] { "initial", "reload", "resident" })
            {
                SetRecordingStatus($"侧栏采样 {group} · {state}", $"Sidebar {group} · {state}");
                var views = state == "resident" ? reopen : grid;
                yield return null; // Exclude setup, release and report generation.
                var result = new SidebarResult {
                    group = group, maxUploadsPerFrame = limit,
                    state = state, synthetic = sidebarTrace == null, requests = requests.Count,
                    requestOrder = order, batchMode = Application.isBatchMode, profile = new AtlasLoadProfile()
                };
                SidebarResults.Add(result);
                _atlasManager.LoadProfile = result.profile;
                int pending = requests.Count;
                for (int i = 0; i < requests.Count; ++i)
                {
                    var key = requests[i];
                    var view = views[i];
                    _dynamicStrategy.LoadSprite(key.atlas, key.sprite, view, () => {
                        view.enabled = view.sprite != null;
                        --pending;
                    });
                }

                while (true)
                {
                    // WaitForEndOfFrame never resumes in the batch editor. There we check
                    // bindings only and leave the render milestones unset.
                    if (!result.batchMode) yield return eof;
                    var frame = new SidebarFrame { frame = Time.frameCount };
                    foreach (var view in views)
                        if (view.isActiveAndEnabled && view.sprite != null &&
                            (result.batchMode || (!view.canvasRenderer.cull && view.canvasRenderer.materialCount > 0)))
                            ++frame.visible;
                    bool complete = pending == 0 && frame.visible == requests.Count;
                    if (!result.batchMode && frame.visible > 0 && result.firstFrame < 0)
                    {
                        result.firstFrame = frame.frame;
                        result.firstMs = result.profile.ElapsedMs;
                    }
                    if (!result.batchMode && complete)
                    {
                        result.lastFrame = frame.frame;
                        result.lastMs = result.profile.ElapsedMs;
                    }
                    yield return null; // Delta and recorder now describe the completed frame.
                    frame.frameMs = Time.unscaledDeltaTime * 1000.0;
                    if (canvas.Valid && canvas.Count > 0) frame.canvasBuildMs = canvas.LastValue / 1e6;
                    result.frames.Add(frame);
                    if (frame.frameMs > result.slowestMs)
                    {
                        result.slowestFrame = frame.frame;
                        result.slowestMs = frame.frameMs;
                    }
                    if (complete) break;
                    if (result.profile.ElapsedMs > 15000 || (pending == 0 && views.Any(v => v.sprite == null)))
                    {
                        SetRecordingStatus("采样失败，请检查日志", "Capture failed. See log.");
                        Debug.LogError($"[Sidebar {group}] {state} failed, {frame.visible}/{requests.Count} bound.");
                        yield break;
                    }
                }

                _atlasManager.LoadProfile = null;
                foreach (var load in result.profile.loads)
                {
                    var frame = result.frames.Find(f => f.frame == load.uploadFrame);
                    if (frame == null || load.submittedBytes == 0) continue;
                    ++frame.uploads;
                    frame.effectiveBytes += load.effectiveBytes;
                    frame.submittedBytes += load.submittedBytes;
                    frame.applyMs += load.applyDurationMs;
                }

                for (int i = 0; i < views.Length; ++i)
                {
                    views[i].enabled = false;
                    if (state == "initial")
                        _dynamicStrategy.ReleaseSprite(requests[i].atlas, requests[i].sprite, views[i]);
                }
            }

            string run = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            foreach (var result in SidebarResults)
            {
                string file = Path.Combine(Application.persistentDataPath, $"sidebar-{group}-{limit}-{run}-{result.state}.json");
                File.WriteAllText(file, JsonUtility.ToJson(result, true));
                Debug.Log($"[Sidebar {group}] {result.state} loads={result.profile.loads.Count} " +
                    $"first={result.firstMs:F2}ms last={result.lastMs:F2}ms worst={result.slowestMs:F2}ms {file}");
            }
            var initial = SidebarResults[0];
            SetRecordingStatus($"采样 {group} · 初次加载\n首张 {initial.firstMs:F1} / 末张 {initial.lastMs:F1} ms\n最慢帧 {initial.slowestMs:F1} ms",
                $"Group {group} · Initial\nFirst {initial.firstMs:F1} / last {initial.lastMs:F1} ms\nWorst frame {initial.slowestMs:F1} ms");
        }
        finally
        {
            canvas.Dispose();
            _atlasManager.MaxUploadsPerFrame = previousLimit;
            _atlasManager.LoadProfile = previousProfile;
            _dynamicStrategy.FreeAll();
            Destroy(panel);
            _profiling = false;
        }
    }
}
}
