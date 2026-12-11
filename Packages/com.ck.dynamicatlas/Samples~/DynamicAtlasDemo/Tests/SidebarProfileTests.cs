#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using CK.DynamicAtlas.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CK.DynamicAtlas.Demo.Tests
{
    public class SidebarProfileTests
    {
        [UnityTest]
        public IEnumerator StreamingCaptureTracksSplitBatchesAndDuplicateRequests()
        {
            var cfg = Object.Instantiate(DynamicAtlasConfig.Default);
            cfg.residentThresholdBytes = 0;
            cfg.maxBatchCount = 1;
            cfg.enableDebugCanvas = false;
            var go = new GameObject("Stream profile");
            try
            {
                var manager = go.AddComponent<AtlasManager>();
                manager.Init(cfg);
                var profile = new AtlasLoadProfile();
                manager.LoadProfile = profile;
                int complete = 0;
                const string atlas = "kenney_board-game-icons-PNG-Default_64px";
                foreach (var sprite in new[] { "arrow_clockwise", "arrow_cross", "arrow_clockwise" })
                    manager.EnsureRegionLoaded(atlas, sprite, ok => { if (ok) ++complete; });
                double timeout = Time.realtimeSinceStartupAsDouble + 10;
                while (complete < 3 && Time.realtimeSinceStartupAsDouble < timeout) yield return null;
                Assert.AreEqual(3, complete);
                Assert.AreEqual(2, profile.loads.Count);
                Assert.AreNotEqual(profile.loads[0].batch, profile.loads[1].batch);
                foreach (var load in profile.loads)
                {
                    Assert.AreEqual("Stream", load.source);
                    Assert.GreaterOrEqual(load.readMs, load.dispatchMs);
                    Assert.GreaterOrEqual(load.decodedMs, load.readMs);
                    Assert.GreaterOrEqual(load.assembledMs, load.decodedMs);
                    Assert.AreEqual(72 * 72, load.effectiveBytes);
                    Assert.AreEqual(128 * 128, load.submittedBytes);
                }
            }
            finally
            {
                Object.Destroy(go);
                Object.Destroy(cfg);
            }
        }

        private const string Small = "kenney_board-game-icons-PNG-Default_64px";
        private const string Large = "kenney_board-game-icons-PNG-Double_128px";
        private static readonly string[] Arrows = { "arrow_clockwise", "arrow_counterclockwise",
            "arrow_cross", "arrow_cross_divided", "arrow_diagonal", "arrow_diagonal_cross",
            "arrow_diagonal_cross_divided", "arrow_horizontal", "arrow_reserve", "arrow_right" };

        private static AtlasManager CreateBudgetedManager(int batchCount = 50)
        {
            var cfg = Object.Instantiate(DynamicAtlasConfig.Default);
            cfg.maxUploadsPerFrame = 1;
            cfg.maxBatchCount = batchCount;
            cfg.residentThresholdBytes = 300000; // 64px and 128px Demo atlases use different readers.
            cfg.enableDebugCanvas = false;
            var manager = new GameObject("Budgeted uploads").AddComponent<AtlasManager>();
            manager.Init(cfg);
            Object.Destroy(cfg);
            manager.LoadProfile = new AtlasLoadProfile();
            return manager;
        }

        private static IEnumerator WaitUntilReady(System.Func<bool> ready)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.IsTrue(ready(), "Timed out waiting for the atlas pipeline.");
        }

        [UnityTest]
        public IEnumerator SharedBudgetPromotesVisibleSpritesAcrossReaders()
        {
            var manager = CreateBudgetedManager();
            try
            {
                // Pause LateUpdate only. The two streamers continue to deliver their results.
                manager.enabled = false;
                var completed = new System.Collections.Generic.List<string>();
                foreach (var name in Arrows.Take(4))
                {
                    manager.EnsureRegionLoaded(Small, name, ok => { if (ok) completed.Add(name); });
                    manager.EnsureRegionLoaded(Large, name + "_1", ok => { if (ok) completed.Add(name + "_1"); });
                }
                yield return WaitUntilReady(() => manager.PendingUploadCount == 8);
                Assert.IsEmpty(completed);
                Assert.IsTrue(manager.PrioritizeUpload(Large, "arrow_cross_1"));
                Assert.IsFalse(manager.PrioritizeUpload(Large, "unknown"));
                manager.enabled = true;
                yield return WaitUntilReady(() => completed.Count == 8);
                Assert.AreEqual("arrow_cross_1", completed[0]);
                var loads = manager.LoadProfile.loads;
                Assert.AreEqual(8, loads.Select(l => l.uploadFrame).Distinct().Count());
                Assert.AreEqual(4, loads.Count(l => l.source == "Stream"));
                Assert.AreEqual(4, loads.Count(l => l.source.StartsWith("Resident")));
                Assert.IsFalse(manager.PrioritizeUpload(Large, "arrow_cross_1"));
                Assert.AreEqual(0, manager.PendingUploadCount);
            }
            finally { Object.Destroy(manager.gameObject); }
        }

        [UnityTest]
        public IEnumerator NextBatchCanStartBeforePreviousUploadsFinish()
        {
            var manager = CreateBudgetedManager(5);
            try
            {
                int complete = 0;
                foreach (var name in Arrows)
                    manager.EnsureRegionLoaded(Small, name, ok => { if (ok) ++complete; });
                yield return WaitUntilReady(() => complete == Arrows.Length);
                var batches = manager.LoadProfile.loads.GroupBy(l => l.batch).OrderBy(g => g.Key).ToArray();
                Assert.AreEqual(2, batches.Length);
                Assert.Less(batches[1].Min(l => l.dispatchFrame), batches[0].Max(l => l.uploadFrame));
                Assert.AreEqual(10, manager.LoadProfile.loads.Select(l => l.uploadFrame).Distinct().Count());
            }
            finally { Object.Destroy(manager.gameObject); }
        }

        [UnityTest]
        public IEnumerator CancelClearAndReuseCannotDeliverStaleResults()
        {
            var manager = CreateBudgetedManager();
            try
            {
                int stale = 0, fresh = 0;
                manager.enabled = false;
                foreach (var name in Arrows)
                    manager.EnsureRegionLoaded(Small, name, ok => ++stale);
                yield return WaitUntilReady(() => manager.PendingUploadCount == Arrows.Length);
                manager.UnloadRegion(Small, Arrows[0]);
                Assert.AreEqual(Arrows.Length - 1, manager.PendingUploadCount);
                manager.FreeAll();
                Assert.AreEqual(0, manager.PendingUploadCount);
                manager.enabled = true;
                manager.EnsureRegionLoaded(Small, Arrows[0], ok => ++stale);
                manager.UnloadRegion(Small, Arrows[0]);
                manager.EnsureRegionLoaded(Small, Arrows[0], ok => { if (ok) ++fresh; });
                yield return WaitUntilReady(() => fresh == 1);
                yield return null;
                Assert.AreEqual(0, stale);
                Assert.AreEqual(1, manager.LoadProfile.loads.Count(l => l.submittedBytes > 0));
                manager.UnloadRegion(Small, Arrows[0]);
                Assert.AreEqual(0, manager.GetActualUsagePercentage(), 1e-6f);
            }
            finally { Object.Destroy(manager.gameObject); }
        }

        [UnityTest]
        public IEnumerator ClearingFromAnUploadCallbackDiscardsTheRemainingBuffers()
        {
            var manager = CreateBudgetedManager();
            try
            {
                manager.enabled = false;
                manager.MaxUploadsPerFrame = 5;
                int callbacks = 0;
                foreach (var name in Arrows)
                    manager.EnsureRegionLoaded(Small, name, ok =>
                    {
                        ++callbacks;
                        manager.FreeAll();
                    });
                yield return WaitUntilReady(() => manager.PendingUploadCount == Arrows.Length);
                manager.enabled = true;
                yield return WaitUntilReady(() => callbacks > 0);
                Assert.AreEqual(1, callbacks);
                Assert.AreEqual(0, manager.PendingUploadCount);
                Assert.AreEqual(1, manager.LoadProfile.loads.Count(l => l.submittedBytes > 0));
                Assert.AreEqual(0, manager.GetActualUsagePercentage(), 1e-6f);
            }
            finally { Object.Destroy(manager.gameObject); }
        }

        [UnityTest]
        public IEnumerator PendingResultsRespectBackpressureAndCanResumeUnlimited()
        {
            var manager = CreateBudgetedManager(5);
            try
            {
                manager.enabled = false;
                int complete = 0;
                foreach (var name in Arrows)
                    manager.EnsureRegionLoaded(Small, name, ok => { if (ok) ++complete; });
                yield return WaitUntilReady(() => manager.PendingUploadCount == 5);
                yield return null;
                yield return null;
                Assert.AreEqual(5, manager.LoadProfile.loads.Count(l => l.dispatchFrame >= 0));
                Assert.AreEqual(0, complete);
                manager.MaxUploadsPerFrame = 0;
                manager.enabled = true;
                yield return WaitUntilReady(() => complete == 10);
                Assert.AreEqual(0, manager.PendingUploadCount);
                Assert.AreEqual(1, manager.LoadProfile.loads.Where(l => l.batch == 1)
                    .Select(l => l.uploadFrame).Distinct().Count());
            }
            finally { Object.Destroy(manager.gameObject); }
        }

        [UnityTest]
        public IEnumerator BudgetedDemoRestoresPreviousSettings()
        {
            yield return OpenDemo();
            var demo = AtlasManagerTest.Instance;
            var manager = demo.GetComponent<AtlasManager>();
            var previous = new AtlasLoadProfile();
            manager.LoadProfile = previous;
            manager.MaxUploadsPerFrame = 7;
            demo.sidebarUploadsPerFrame = 10;
            demo.StartBudgetedSidebarProfile();
            yield return WaitUntilReady(() => !demo.ProfilingSidebar);
            Assert.AreSame(previous, manager.LoadProfile);
            Assert.AreEqual(7, manager.MaxUploadsPerFrame);
            Assert.AreEqual(3, demo.SidebarResults.Count);
            foreach (var run in demo.SidebarResults)
            {
                Assert.AreEqual("B", run.group);
                Assert.AreEqual(10, run.maxUploadsPerFrame);
                Assert.AreEqual(run.state == "resident" ? 0 : 40, run.frames.Sum(f => f.uploads));
                Assert.LessOrEqual(run.frames.Max(f => f.uploads), 10);
                Assert.AreEqual(110, run.frames.Last().visible);
                if (!run.batchMode && run.state != "resident")
                    Assert.GreaterOrEqual(run.lastFrame - run.firstFrame, 3);
            }
        }

        private static IEnumerator OpenDemo()
        {
            string path = AssetDatabase.GUIDToAssetPath("99c9720ab356a0642a771bea13969a05");
            Assert.IsNotEmpty(path);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.IsNotNull(AtlasManagerTest.Instance);
        }

        private static IEnumerator Replay(AtlasManagerTest demo)
        {
            demo.StartSidebarProfile();
            Assert.IsTrue(demo.ProfilingSidebar);
            Assert.IsNull(AtlasManagerTest.StartSuite("Dynamic"));
            Assert.IsFalse(AtlasManagerTest.RunTest("Random80Global"));
            double timeout = Time.realtimeSinceStartupAsDouble + 45;
            while (demo.ProfilingSidebar && Time.realtimeSinceStartupAsDouble < timeout) yield return null;
            Assert.IsFalse(demo.ProfilingSidebar);
            Assert.IsNull(demo.GetComponent<Runtime.AtlasManager>().LoadProfile);
            Assert.AreEqual(0, demo.GetComponent<AtlasManager>().GetActualUsagePercentage(), 1e-6f);
            Assert.AreEqual(3, demo.SidebarResults.Count);
        }

        [UnityTest]
        public IEnumerator InvalidTraceDoesNotStartOrBlockSubsequentReplay()
        {
            yield return OpenDemo();
            var demo = AtlasManagerTest.Instance;
            var invalid = new TextAsset("missing,unknown");
            var incomplete = new TextAsset("kenney_board-game-icons-PNG-Default_64px,arrow_clockwise");
            try
            {
                demo.sidebarTrace = invalid;
                LogAssert.Expect(LogType.Error, "Unknown sidebar entry: missing,unknown");
                demo.StartSidebarProfile();
                Assert.IsFalse(demo.ProfilingSidebar);
                demo.sidebarTrace = incomplete;
                LogAssert.Expect(LogType.Error, "Expected 110 requests for 40 distinct sprites.");
                demo.StartSidebarProfile();
                Assert.IsFalse(demo.ProfilingSidebar);
                Assert.IsEmpty(demo.SidebarResults);
                Assert.IsNull(demo.GetComponent<AtlasManager>().LoadProfile);
                demo.sidebarTrace = null;
                yield return Replay(demo);
            }
            finally
            {
                Object.Destroy(invalid);
                Object.Destroy(incomplete);
            }
        }

        [UnityTest]
        public IEnumerator CustomTracePreservesRepeatsAndOrderAfterReopening()
        {
            yield return OpenDemo();
            var demo = AtlasManagerTest.Instance;
            yield return Replay(demo);
            var first = demo.SidebarResults[0];
            Assert.IsTrue(first.synthetic);
            var reversed = first.requestOrder.Reverse().ToArray();
            var trace = new TextAsset(string.Join("\r\n", reversed) + "\r\n");
            try
            {
                demo.sidebarTrace = trace;
                yield return Replay(demo);
                foreach (var run in demo.SidebarResults)
                {
                    Assert.IsFalse(run.synthetic);
                    CollectionAssert.AreEqual(reversed, run.requestOrder);
                    Assert.AreEqual(110, run.frames.Last().visible);
                    Assert.AreEqual(run.state == "resident" ? 0 : 40, run.profile.loads.Count);
                }
                Assert.AreEqual(40, first.profile.loads.Count);
                Assert.AreNotSame(first.profile, demo.SidebarResults[0].profile);
            }
            finally { Object.Destroy(trace); }
        }

        [UnityTest]
        public IEnumerator ReplayDistinguishesReloadFromResidentViews()
        {
            yield return OpenDemo();
            var demo = AtlasManagerTest.Instance;
            yield return Replay(demo);
            var runs = demo.SidebarResults;
            CollectionAssert.AreEqual(new[] { "initial", "reload", "resident" }, runs.Select(r => r.state));
            foreach (var run in runs)
            {
                int count = run.state == "resident" ? 0 : 40;
                Assert.AreEqual(110, run.requests);
                Assert.AreEqual(110, run.requestOrder.Length);
                Assert.AreEqual(40, run.requestOrder.Distinct().Count());
                CollectionAssert.AreEqual(runs[0].requestOrder, run.requestOrder);
                Assert.AreEqual(110, run.frames.Last().visible);
                Assert.AreEqual(count, run.profile.loads.Count);
                Assert.AreEqual(count, run.frames.Sum(f => f.uploads));
                Assert.AreEqual(run.profile.loads.Sum(l => (long)l.submittedBytes), run.frames.Sum(f => f.submittedBytes));
                Assert.AreEqual(run.profile.loads.Sum(l => (long)l.effectiveBytes), run.frames.Sum(f => f.effectiveBytes));
                Assert.AreEqual(run.frames.Max(f => f.frameMs), run.slowestMs);
                if (!run.batchMode)
                {
                    Assert.GreaterOrEqual(run.firstMs, 0);
                    Assert.GreaterOrEqual(run.lastMs, run.firstMs);
                }
                foreach (var load in run.profile.loads)
                {
                    Assert.Greater(load.batch, 0);
                    Assert.GreaterOrEqual(load.dispatchMs, load.queuedMs);
                    Assert.GreaterOrEqual(load.readMs, load.dispatchMs);
                    Assert.GreaterOrEqual(load.decodedMs, load.readMs);
                    Assert.GreaterOrEqual(load.uploadMs, load.decodedMs);
                    Assert.GreaterOrEqual(load.applyDurationMs, 0);
                    Assert.GreaterOrEqual(load.assembledMs, load.uploadMs);
                    Assert.Greater(load.effectiveBytes, 0);
                    Assert.GreaterOrEqual(load.submittedBytes, load.effectiveBytes);
                    if (run.state == "reload" && load.source != "Stream")
                        Assert.AreEqual("ResidentCache", load.source);
                }
            }
        }
    }
}
#endif
