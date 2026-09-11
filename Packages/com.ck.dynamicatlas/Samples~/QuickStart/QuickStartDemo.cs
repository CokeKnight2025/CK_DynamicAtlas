using System.Collections.Generic;
using System.Text;
using CK.DynamicAtlas.Runtime;
using UnityEngine;

namespace CK.DynamicAtlas.Samples.QuickStart
{
    /// <summary>
    /// Quick Start — 最小可运行闭环：加载 → 检查 → 释放 → 重排 → 检查。
    /// <para>
    /// 这是「第一次接入 Dynamic Atlas」的最小示例，不依赖任何外部图片资源。
    /// 运行时按固定种子程序化生成 3 组共 18 张确定性 Sprite，演示完整生命周期，
    /// 并在 Console 输出结构化判定结果（✔/✘）。
    /// </para>
    /// 用法：把本组件挂到场景任意 GameObject，Play 后观察 Console。
    /// 勾选 <see cref="autoRun"/> 后自动执行全流程；也可在 Inspector 右键组件标题
    /// 选择 "Run Demo" 手动触发。
    /// <para>
    /// <b>前置步骤</b>：先在编辑器执行菜单
    /// <c>Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data</c>
    /// 生成确定性源图与 StreamingAssets 清单（3 组 × 12 张 32×32，全程确定性、源图 ≪ 1 MiB）。
    /// 未生成数据时加载会全部失败并在 Console 提示。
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

        private const int SpriteSize = 32;          // 每张 32×32
        private const int SpritesPerGroup = 6;      // 每组 6 张 → 共 18 张
        private const string AtlasPrefix = "qs_atlas_";
        private const string AtlasBaseDir = "QuickStartAtlas"; // 与 QuickStartDataGenerator.OutputSubDir 一致

        private static readonly string[] GroupNames = { "ui", "icon", "fx" };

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

            // 1) 初始化：程序化生成确定性配置（小图集便于触发重排）
            _cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            _cfg.atlasSize = atlasSize;
            _cfg.atlasBaseDirectory = AtlasBaseDir;  // 指向 Quick Start 专属输出目录
            _cfg.enableDebugCanvas = false; // Quick Start 不需要调试画布
            _manager = gameObject.AddComponent<AtlasManager>();
            _manager.Init(_cfg);
            _manager.Handler = this;
            Log($"已初始化 AtlasManager（atlasSize={atlasSize}, base={AtlasBaseDir}, format={_cfg.GetPlatformTextureFormat()}）");
            yield return null;

            // 2) 加载：3 组 × 6 张确定性 Sprite（源数据由 QuickStartDataGenerator 生成）
            Log($"开始加载 {GroupNames.Length * SpritesPerGroup} 张 Sprite（3 组）…（若全部失败，请先运行菜单 Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data）");
            int requested = 0;
            foreach (var group in GroupNames)
            {
                for (int i = 0; i < SpritesPerGroup; i++)
                {
                    _manager.EnsureRegionLoaded(AtlasPrefix + group, $"sprite_{i:D2}", ok => { });
                    requested++;
                }
            }
            // 等待加载完成（轮询 loaded 计数）
            float timeout = Time.time + 10f;
            while (_loadedCount < requested && Time.time < timeout) yield return null;
            _usagePercent = _manager.GetActualUsagePercentage();
            _usageBeforeRelease = _usagePercent;
            Log($"加载完成：{_loadedCount}/{requested}，图集占用={_usagePercent:F4}");
            bool loadPass = _loadedCount == requested && _usagePercent > 0f;
            sb.AppendLine($"[判定1] 全部加载成功且占用>0: {loadPass} {(loadPass ? "✔" : "✘ FAIL")}");

            // 3) 检查：随机抽一张确认 Sprite 已建立
            bool spriteOk = _views.Count > 0;
            sb.AppendLine($"[判定2] 已创建可显示 Sprite（{_views.Count} 个视图）: {spriteOk} {(spriteOk ? "✔" : "✘ FAIL")}");

            // 4) 释放：卸载第一组，占用应回落
            Log($"释放第一组（{GroupNames[0]}）…");
            for (int i = 0; i < SpritesPerGroup; i++)
                _manager.UnloadRegion(AtlasPrefix + GroupNames[0], $"sprite_{i:D2}");
            yield return null; yield return null;
            float usageAfterRelease = _manager.GetActualUsagePercentage();
            bool releasePass = usageAfterRelease < _usageBeforeRelease;
            sb.AppendLine($"[判定3] 释放后占用回落({_usageBeforeRelease:F4}→{usageAfterRelease:F4}): {releasePass} {(releasePass ? "✔" : "✘ FAIL")}");

            // 5) 重排：填充触发水位，观察 OnDataRepacked
            Log("填充更多数据以触发水位重排…");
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
            go.transform.position = new Vector3((_loadedCount % 6) * 1.2f - 3f, (_loadedCount / 6) * 1.2f - 1f, 0);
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

        // ── 确定性数据生成（不依赖外部图片） ──────────────────────────────────

        /// <summary>额外加载一组精灵触发水位重排（确定性，非随机压力）。</summary>
        private void TriggerRepackFill()
        {
            // 额外请求一组新精灵（组名相同但序号更高），填充图集触发高水位重排。
            // 这些数据同样由 QuickStartDataGenerator 生成（若存在）；不存在则该步跳过判定。
            foreach (var group in GroupNames)
                for (int i = SpritesPerGroup; i < SpritesPerGroup + 6; i++)
                    _manager.EnsureRegionLoaded(AtlasPrefix + group, $"sprite_{i:D2}", ok => { });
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
