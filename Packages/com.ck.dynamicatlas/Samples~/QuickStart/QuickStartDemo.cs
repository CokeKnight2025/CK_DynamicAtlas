using System.Collections.Generic;
using System.Text;
using CK.DynamicAtlas.Runtime;
using UnityEngine;

namespace CK.DynamicAtlas.Samples.QuickStart
{
    /// <summary>
    /// Quick Start — 最小可运行闭环：加载 → 检查 → 释放 → 重排 → 检查。
    /// <para>
    /// 第一次接入 Dynamic Atlas 的最小示例。加载随 Sample 自带的 Kenney CC0 emotes 素材
    /// （3 个图集 × 10 张），演示完整生命周期，并在 Console 输出结构化判定（✔/✘）。
    /// </para>
    /// 用法：把本组件挂到场景任意 GameObject，Play 后观察 Console。
    /// 勾选 <see cref="autoRun"/> 后自动执行；也可右键组件标题选 "Run Demo" 手动触发。
    /// <para>
    /// <b>前置步骤</b>：先在编辑器执行菜单
    /// <c>Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data</c>
    /// 复制素材并压缩到 StreamingAssets。未生成数据时加载会全部失败并在 Console 提示。
    /// </para>
    /// </summary>
    [AddComponentMenu("CK/DynamicAtlas/Quick Start Demo")]
    public sealed class QuickStartDemo : MonoBehaviour, IDynamicAtlasHandler
    {
        [Tooltip("Play 后自动执行完整演示流程")]
        public bool autoRun = true;

        [Tooltip("图集边长（像素）。Quick Start 用小图集便于快速触发重排")]
        public int atlasSize = 256;

        [Header("运行时状态（只读观察）")]
        [SerializeField] private int _loadedCount;
        [SerializeField] private int _repackedCount;
        [SerializeField] private float _usagePercent;

        private const string AtlasBaseDir = "QuickStartAtlas"; // 与 QuickStartDataGenerator.OutputSubDir 一致

        // 与 QuickStartDataGenerator.GroupSprites 保持一致的固定清单（运行时无 Editor API，故内联）。
        private static readonly string[] AtlasNames = { "qs_small", "qs_medium", "qs_large" };
        private static readonly string[][] GroupSprites =
        {
            new[] { "emote__", "emote_alert", "emote_anger", "emote_bars", "emote_cash",
                    "emote_circle", "emote_cloud", "emote_cross", "emote_dots1", "emote_dots2" },
            new[] { "emote_dots3", "emote_drop", "emote_drops", "emote_exclamation", "emote_exclamations",
                    "emote_faceAngry", "emote_faceHappy", "emote_faceSad", "emote_heart", "emote_heartBroken" },
            new[] { "emote_hearts", "emote_idea", "emote_laugh", "emote_music", "emote_question",
                    "emote_sleep", "emote_sleeps", "emote_star", "emote_stars", "emote_swirl" },
        };
        private const int InitialPerGroup = 5;   // 初始每组加载 5 张，剩余 5 张供重排填充

        private AtlasManager _manager;
        private DynamicAtlasConfig _cfg;
        private readonly Dictionary<string, SpriteRenderer> _views = new Dictionary<string, SpriteRenderer>();
        private readonly List<string> _loadedKeys = new List<string>();
        private bool _repackObserved;
        private float _usageBeforeRelease;

        private void Start()
        {
            if (autoRun) RunDemo();
        }

        /// <summary>手动触发入口（Inspector 右键）。</summary>
        [ContextMenu("Run Demo")]
        public void RunDemo()
        {
            StopAllCoroutines();
            StartCoroutine(Co_RunDemo());
        }

        private System.Collections.IEnumerator Co_RunDemo()
        {
            var sb = new StringBuilder();
            Log("══ Quick Start 开始 ══");

            // 1) 初始化
            _cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            _cfg.atlasSize = atlasSize;
            _cfg.atlasBaseDirectory = AtlasBaseDir;
            _cfg.enableDebugCanvas = false;
            _manager = gameObject.AddComponent<AtlasManager>();
            _manager.Init(_cfg);
            _manager.Handler = this;
            Log($"已初始化 AtlasManager（atlasSize={atlasSize}, base={AtlasBaseDir}, format={_cfg.GetPlatformTextureFormat()}）");
            yield return null;

            // 2) 加载：每组前 5 张（共 15 张）
            int requested = 0;
            for (int g = 0; g < GroupSprites.Length; g++)
                for (int i = 0; i < InitialPerGroup; i++)
                {
                    _manager.EnsureRegionLoaded(AtlasNames[g], GroupSprites[g][i], ok => { });
                    requested++;
                }
            Log($"开始加载 {requested} 张 emote（3 组）…（若全部失败，请先运行菜单 Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data）");

            float timeout = Time.time + 10f;
            while (_loadedCount < requested && Time.time < timeout) yield return null;
            _usagePercent = _manager.GetActualUsagePercentage();
            _usageBeforeRelease = _usagePercent;
            Log($"加载完成：{_loadedCount}/{requested}，图集占用={_usagePercent:F4}");
            bool loadPass = _loadedCount == requested && _usagePercent > 0f;
            sb.AppendLine($"[判定1] 全部加载成功且占用>0: {loadPass} {(loadPass ? "✔" : "✘ FAIL")}");

            // 3) 检查
            bool spriteOk = _views.Count > 0;
            sb.AppendLine($"[判定2] 已创建可显示 Sprite（{_views.Count} 个视图）: {spriteOk} {(spriteOk ? "✔" : "✘ FAIL")}");

            // 4) 释放：卸载第一组已加载的 5 张，占用应回落
            Log($"释放第一组（{AtlasNames[0]}）…");
            for (int i = 0; i < InitialPerGroup; i++)
                _manager.UnloadRegion(AtlasNames[0], GroupSprites[0][i]);
            yield return null; yield return null;
            float usageAfterRelease = _manager.GetActualUsagePercentage();
            bool releasePass = usageAfterRelease < _usageBeforeRelease;
            sb.AppendLine($"[判定3] 释放后占用回落({_usageBeforeRelease:F4}→{usageAfterRelease:F4}): {releasePass} {(releasePass ? "✔" : "✘ FAIL")}");

            // 5) 重排：加载每组剩余 5 张触发水位重排，观察 OnDataRepacked
            Log("加载每组剩余 emote 以触发水位重排…");
            TriggerRepackFill();
            float rTimeout = Time.time + 10f;
            while (!_repackObserved && Time.time < rTimeout) yield return null;
            _usagePercent = _manager.GetActualUsagePercentage();
            sb.AppendLine($"[判定4] 观察到重排回调(OnDataRepacked): {_repackObserved} {(_repackObserved ? "✔" : "✘ FAIL")}");

            Log("══ Quick Start 结束 ══");
            bool allPass = loadPass && spriteOk && releasePass && _repackObserved;
            Debug.Log(sb.ToString());
            Debug.Log(allPass
                ? "[QuickStart] ✔✔ PASS：加载→检查→释放→重排→检查 全链路正常。"
                : "[QuickStart] ✘✘ FAIL：见上方 ✘ 项。");
        }

        // ── IDynamicAtlasHandler ─────────────────────────────────────────────

        public void OnDataLoaded(string atlasName, string spriteName, Texture2D atlasTexture, Rect pixelRect)
        {
            var go = new GameObject($"view_{spriteName}");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3((_loadedCount % 5) * 1.2f - 3f, (_loadedCount / 5) * 1.2f - 1f, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(atlasTexture, pixelRect, new Vector2(0.5f, 0.5f), _cfg.defaultPixelsPerUnit);
            _views[$"{atlasName}/{spriteName}"] = sr;
            _loadedKeys.Add($"{atlasName}/{spriteName}");
            _loadedCount++;
        }

        public void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlasTexture, Rect newPixelRect)
        {
            _repackObserved = true;
            _repackedCount++;
            if (_views.TryGetValue($"{atlasName}/{spriteName}", out var sr) && sr != null)
                sr.sprite = Sprite.Create(newAtlasTexture, newPixelRect, new Vector2(0.5f, 0.5f), _cfg.defaultPixelsPerUnit);
        }

        public void OnDataReleased(string atlasName, string spriteName)
        {
            if (_views.TryGetValue($"{atlasName}/{spriteName}", out var sr))
            {
                if (sr != null) { if (sr.sprite != null) Destroy(sr.sprite); Destroy(sr.gameObject); }
                _views.Remove($"{atlasName}/{spriteName}");
            }
        }

        // ── 重排触发 ─────────────────────────────────────────────────────────

        /// <summary>加载每组剩余 emote（第 6~10 张）触发高水位重排（确定性）。</summary>
        private void TriggerRepackFill()
        {
            for (int g = 0; g < GroupSprites.Length; g++)
                for (int i = InitialPerGroup; i < GroupSprites[g].Length; i++)
                    _manager.EnsureRegionLoaded(AtlasNames[g], GroupSprites[g][i], ok => { });
        }

        private void Log(string msg) => Debug.Log($"[QuickStart] {msg}");

        private void OnDestroy()
        {
            foreach (var kv in _views)
                if (kv.Value != null && kv.Value.sprite != null) Destroy(kv.Value.sprite);
            _views.Clear();
            if (_cfg != null)
            {
#if UNITY_EDITOR
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) Destroy(_cfg);
                else DestroyImmediate(_cfg);
#else
                Destroy(_cfg);
#endif
            }
        }
    }
}
