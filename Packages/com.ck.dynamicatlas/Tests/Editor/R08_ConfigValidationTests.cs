using System;
using CK.DynamicAtlas.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// F3 / R-08 配置校验：非法配置在 Init/构建前明确失败，不进入底层。
    ///
    /// 病灶锚点（评估报告 §R-08）：Inspector 看似可配但非法值不报错——
    /// atlasSize 非 2 的幂、padding 非 4 的倍数、水位关系颠倒、
    /// TextureFormat 不满足 4×4 block/16 bytes-per-block 契约时仍进入 IO/装箱/GPU 路径。
    ///
    /// 修复落地（F3：DynamicAtlasConfig.Validate + AtlasManager.Init 入口校验）后，
    /// 每条非法配置都在初始化前抛 ArgumentException。
    /// </summary>
    [TestFixture]
    public class R08_ConfigValidationTests
    {
        private static DynamicAtlasConfig NewValidConfig()
        {
            var cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
            return cfg; // 字段默认值即合法配置
        }

        [Test]
        public void R08_ValidConfig_Passes()
        {
            Assert.DoesNotThrow(() =>
                DynamicAtlasConfig.Validate(NewValidConfig(), "test"),
                "默认合法配置应通过校验");
        }

        [Test]
        public void R08_AtlasSize_NotPowerOfTwo_Fails()
        {
            var cfg = NewValidConfig();
            cfg.atlasSize = 4000; // 非 2 的幂
            var ex = Assert.Throws<ArgumentException>(() =>
                DynamicAtlasConfig.Validate(cfg, "test"));
            StringAssert.Contains("atlasSize", ex.Message);
        }

        [Test]
        public void R08_AtlasSize_ZeroOrNegative_Fails()
        {
            var cfg = NewValidConfig();
            cfg.atlasSize = 0;
            Assert.Throws<ArgumentException>(() => DynamicAtlasConfig.Validate(cfg, "test"));
        }

        [Test]
        public void R08_Padding_NotMultipleOfFour_Fails()
        {
            var cfg = NewValidConfig();
            cfg.padding = 6; // 非 4 的倍数
            var ex = Assert.Throws<ArgumentException>(() =>
                DynamicAtlasConfig.Validate(cfg, "test"));
            StringAssert.Contains("padding", ex.Message);
        }

        [Test]
        public void R08_Watermark_Inverted_Fails()
        {
            var cfg = NewValidConfig();
            cfg.lowWatermark = 0.8f;
            cfg.highWatermark = 0.2f; // 低水位 > 高水位
            var ex = Assert.Throws<ArgumentException>(() =>
                DynamicAtlasConfig.Validate(cfg, "test"));
            StringAssert.Contains("Watermark", ex.Message);
        }

        [Test]
        public void R08_MaxBatchCount_NonPositive_Fails()
        {
            var cfg = NewValidConfig();
            cfg.maxBatchCount = 0;
            Assert.Throws<ArgumentException>(() => DynamicAtlasConfig.Validate(cfg, "test"));
        }

        [TestCase(-1, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        public void UploadBudget_ZeroMeansUnlimited(int limit, bool valid)
        {
            var cfg = NewValidConfig();
            try
            {
                cfg.maxUploadsPerFrame = limit;
                if (valid) Assert.DoesNotThrow(() => DynamicAtlasConfig.Validate(cfg, "test"));
                else Assert.Throws<ArgumentException>(() => DynamicAtlasConfig.Validate(cfg, "test"));
            }
            finally { UnityEngine.Object.DestroyImmediate(cfg); }
        }

        [Test]
        public void R08_UnsupportedTextureFormat_Fails()
        {
            // RGBA32 不是 4×4 block/16 bytes-per-block 的块压缩格式
            Assert.Throws<ArgumentException>(() =>
                DynamicAtlasConfig.ValidateTextureFormat(TextureFormat.RGBA32, "test"));
        }

        [Test]
        public void R08_SupportedTextureFormats_Pass()
        {
            foreach (var fmt in new[] { TextureFormat.DXT5, TextureFormat.ETC2_RGBA8,
                                        TextureFormat.BC7, TextureFormat.ASTC_4x4 })
            {
                Assert.DoesNotThrow(() =>
                    DynamicAtlasConfig.ValidateTextureFormat(fmt, "test"),
                    $"{fmt} 应通过格式校验");
            }
        }

        [Test]
        public void R08_AtlasManager_Init_RejectsInvalidConfig()
        {
            var go = new GameObject("R08_InitReject");
            try
            {
                var mgr = go.AddComponent<AtlasManager>();
                var bad = NewValidConfig();
                bad.padding = 7; // 非法

                var ex = Assert.Throws<ArgumentException>(() => mgr.Init(bad),
                    "AtlasManager.Init 应在进入底层前拒绝非法配置");
                StringAssert.Contains("AtlasManager.Init", ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
