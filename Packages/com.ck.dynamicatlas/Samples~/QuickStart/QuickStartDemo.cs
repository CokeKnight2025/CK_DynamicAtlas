using System.Collections.Generic;
using System.Text;
using CK.DynamicAtlas.Runtime;
using UnityEngine;

namespace CK.DynamicAtlas.Samples.QuickStart
{
    /// <summary>
    /// Quick Start — 最小可运行闭环：初始化 → 加载 → 显示 → 释放。
    /// <para>
    /// 第一次接入 Dynamic Atlas 的最小示例。加载随 Sample 自带的 Kenney CC0 emotes 素材
    /// （3 个图集 × 5 张），演示核心生命周期，并在 Console 输出结构化判定（✔/✘）。
    /// 运行时重排能力的验证在 Full Demo 与包测试中完成，本入门示例不承担该职责。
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
        private const int InitialPerGroup = 5;   // 每组加载 5 张（共 15 张）

        private AtlasManager _manager;
        private DynamicAtlasConfig _cfg;
        private GameObject _runtimeHost; // 承载 Manager 及其依赖组件的专用子 GameObject
        private readonly Dictionary<string, SpriteRenderer> _views = new Dictionary<string, SpriteRenderer>();
        private float _usageBeforeRelease;

        private void Start()
        {
            if (autoRun) RunDemo();
        }

        /// <summary>手动触发入口（Inspector 右键）。重复运行前重置上一轮状态。</summary>
        [ContextMenu("Run Demo")]
        public void RunDemo()
        {
            StopAllCoroutines();
            ResetState();
            StartCoroutine(Co_RunDemo());
        }

        /// <summary>
        /// 释放上一轮运行时宿主（Manager 及其依赖组件所在的专用子 GameObject）、
        /// Sprite 视图与配置，保证重复运行从干净状态开始——
        /// 整体销毁子对象可避免在同一 GameObject 上残留已初始化的 Packer/Streamer 依赖组件。
        /// </summary>
        private void ResetState()
        {
            foreach (var kv in _views)
            {
                if (kv.Value == null) continue;
                if (kv.Value.sprite != null) Destroy(kv.Value.sprite);
                Destroy(kv.Value.gameObject);
            }
            _views.Clear();
            _loadedCount = 0;
            _usagePercent = 0f;
            _usageBeforeRelease = 0f;

            if (_runtimeHost != null)
            {
                var manager = _runtimeHost.GetComponent<AtlasManager>();
                if (manager != null) manager.FreeAll(); // 释放池化容器与已加载区域（组件销毁由 Destroy 收尾）
                Destroy(_runtimeHost);
                _runtimeHost = null;
                _manager = null;
            }
            else if (_manager != null)
            {
                _manager.FreeAll();
                _manager = null;
            }
            if (_cfg != null)
            {
                Destroy(_cfg);
                _cfg = null;
            }
        }

        private System.Collections.IEnumerator Co_RunDemo()
        {
            var sb = new StringBuilder();
            Log("══ Quick Start 开始 ══");

            yield return null; // 等待上一轮 AtlasManager 组件销毁收尾（重复运行场景）

            // 1) 初始化：Manager 及依赖组件放到专用子 GameObject，重复运行时整体销毁重建。
            // 宿主对象当帧即生效（不等 Destroy 收尾），保证后续 Init/EnsureRegionLoaded 拿到的是新实例。
            _cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            _cfg.atlasSize = atlasSize;
            _cfg.atlasBaseDirectory = AtlasBaseDir;
            _cfg.enableDebugCanvas = false;
            _runtimeHost = new GameObject("AtlasRuntime");
            _runtimeHost.transform.SetParent(transform, false);
            _manager = _runtimeHost.AddComponent<AtlasManager>();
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

            Log("══ Quick Start 结束 ══");
            bool allPass = loadPass && spriteOk && releasePass;
            Debug.Log(sb.ToString());
            Debug.Log(allPass
                ? "[QuickStart] ✔✔ PASS：初始化→加载→显示→释放 全链路正常。（重排能力验证见 Full Demo 与包测试）"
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
            _loadedCount++;
        }

        public void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlasTexture, Rect newPixelRect)
        {
            // 重排已由 Full Demo/Tests 验证；此处仅保持已显示 Sprite 与新布局同步
            if (_views.TryGetValue($"{atlasName}/{spriteName}", out var sr) && sr != null)
            {
                var old = sr.sprite;
                sr.sprite = Sprite.Create(newAtlasTexture, newPixelRect, new Vector2(0.5f, 0.5f), _cfg.defaultPixelsPerUnit);
                if (old != null) Destroy(old);
            }
        }

        public void OnDataReleased(string atlasName, string spriteName)
        {
            if (_views.TryGetValue($"{atlasName}/{spriteName}", out var sr))
            {
                if (sr != null) { if (sr.sprite != null) Destroy(sr.sprite); Destroy(sr.gameObject); }
                _views.Remove($"{atlasName}/{spriteName}");
            }
        }

        private void Log(string msg) => Debug.Log($"[QuickStart] {msg}");

        private void OnDestroy()
        {
            foreach (var kv in _views)
                if (kv.Value != null && kv.Value.sprite != null) Destroy(kv.Value.sprite);
            _views.Clear();
            // 运行时宿主是本组件创建的子对象；随本对象销毁一并清理（避免残留后台任务）。
            if (_runtimeHost != null)
            {
                if (Application.isPlaying) Destroy(_runtimeHost);
#if UNITY_EDITOR
                else DestroyImmediate(_runtimeHost);
#endif
                _runtimeHost = null;
            }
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
