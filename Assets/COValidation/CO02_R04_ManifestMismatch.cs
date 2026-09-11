using System.Collections;
using System.IO;
using System.Reflection;
using CK.DynamicAtlas.Runtime;
using UnityEngine;

namespace CK.DynamicAtlas.COValidation
{
    /// <summary>
    /// 人工验证节点 4-2：R-04 清单不匹配 → CO-04 修复验证。
    /// 操作要点：构造 format/padding 与配置不匹配的清单（写入专用测试目录，不污染正式产物），
    /// 调用 GetSpriteInfo，确认返回 false 且不缓存。
    /// 预期（修复后）：
    ///   - GetSpriteInfo 返回 false，Console 出现 "[AtlasDataLoader] 图集 ... 清单校验失败" 错误；
    ///   - 反射查看 _manifestCache，不包含该图集（半份 manifest 不缓存）；
    ///   - 再次调用仍返回 false（缓存中无残留）。
    /// 预期（修复前）：GetSpriteInfo 返回 true（半份清单被缓存并当作有效数据）。
    /// </summary>
    public sealed class CO02_R04_ManifestMismatch : MonoBehaviour
    {
        [Tooltip("Play 后自动执行验证流程")]
        public bool autoRun = true;

        private const string TestDirName = "CO02_Test";
        private const string AtlasName = "CO02_Atlas";

        private DynamicAtlasConfig _cfg;

        private IEnumerator Start()
        {
            if (!autoRun) yield break;

            _cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            _cfg.atlasBaseDirectory = TestDirName; // 专用目录，结束后清理，不动正式 Atlas 产物

            // 写入「格式不匹配」清单：清单声明一个与当前平台格式不同的值
            string dir = Path.Combine(Application.streamingAssetsPath, TestDirName);
            Directory.CreateDirectory(dir);
            string manifestPath = Path.Combine(dir, AtlasName + ".txt");
            int actualFormat = (int)_cfg.GetPlatformTextureFormat(); // 与 AtlasDataLoader 校验口径一致
            int wrongFormat = (actualFormat == (int)TextureFormat.ARGB32)
                ? (int)TextureFormat.DXT5 : (int)TextureFormat.ARGB32;
            File.WriteAllLines(manifestPath, new[]
            {
                $"#v2,2,{wrongFormat},{_cfg.padding},{(_cfg.useLZ4Compression ? 1 : 0)}",
                "sprite_a,16,16,256" // 带压缩长度字段（lz4=1 时需要）
            });
            Debug.Log($"[CO-04] 已写入不匹配清单: {manifestPath}（清单 format={wrongFormat} vs 当前平台配置 format={actualFormat}）");

            yield return null;

            var go = new GameObject("CO02_Streamers");
            var ioStreamer = go.AddComponent<AsyncPaddedStreamer>();
            var residentStreamer = go.AddComponent<ResidentBytesStreamer>();
            var loader = new AtlasDataLoader(ioStreamer, residentStreamer, _cfg);

            bool got = loader.GetSpriteInfo(AtlasName, "sprite_a", out var info);
            Debug.Log($"[CO-04] 第 1 次 GetSpriteInfo 返回: {got}（期望 False）{(got ? " ✘ FAIL 半份清单生效" : " ✔")}");

            // 反射检查清单缓存：修复后头校验失败不应缓存
            var cacheField = typeof(AtlasDataLoader).GetField("_manifestCache",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var cache = cacheField?.GetValue(loader) as System.Collections.IDictionary;
            bool cached = cache != null && cache.Contains(AtlasName);
            Debug.Log($"[CO-04] _manifestCache 是否缓存了 {AtlasName}: {cached}（期望 False）{(cached ? " ✘ FAIL" : " ✔")}");

            // 再验证 padding 不匹配场景（另一个图集名，避免缓存干扰）
            WriteManifest(dir, "CO02_Atlas_Padding",
                $"#v2,2,{(int)_cfg.GetPlatformTextureFormat()},{_cfg.padding + 4},{(_cfg.useLZ4Compression ? 1 : 0)}");
            bool gotPad = loader.GetSpriteInfo("CO02_Atlas_Padding", "sprite_a", out _);
            Debug.Log($"[CO-04] padding 不匹配 GetSpriteInfo 返回: {gotPad}（期望 False）{(gotPad ? " ✘ FAIL" : " ✔")}");

            Debug.Log("[CO-04] 观察期结束。判定标准：两次 GetSpriteInfo 均为 False、缓存为空、");
            Debug.Log("[CO-04] Console 出现 '清单校验失败：纹理格式不匹配 / padding 不匹配' 错误日志。");

            // 清理测试文件（Play 模式下文件已写入磁盘，退出 Play 后保留会污染 StreamingAssets）
            try
            {
                Directory.Delete(dir, true);
                Debug.Log($"[CO-04] 已清理测试目录 {dir}");
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[CO-04] 清理测试目录失败（可手动删除）: {e.Message}");
            }

            Destroy(go);
        }

        private static void WriteManifest(string dir, string atlasName, string header)
        {
            File.WriteAllLines(Path.Combine(dir, atlasName + ".txt"),
                new[] { header, "sprite_a,16,16,256" });
        }

        private void OnDestroy()
        {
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
