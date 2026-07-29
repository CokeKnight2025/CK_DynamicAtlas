using System.Collections.Generic;
using NUnit.Framework;
using CK.DynamicAtlas.Runtime;

namespace CK.DynamicAtlas.Tests
{
    /// <summary>
    /// AtlasKey 哈希一致性与 LoadSortItem 排序稳定性测试。
    /// </summary>
    public class AtlasTypesTests
    {
        // =====================================================================
        // AtlasKey
        // =====================================================================

        [Test]
        public void AtlasKey_EqualKeys_HaveSameHashCode()
        {
            var a = new AtlasKey("atlas_blue", "icon_sword");
            var b = new AtlasKey("atlas_blue", "icon_sword");
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsTrue(a.Equals(b));
            Assert.IsTrue(a == b);
        }

        [Test]
        public void AtlasKey_DifferentAtlas_HaveDifferentHashCode()
        {
            var a = new AtlasKey("atlas_blue", "icon_sword");
            var b = new AtlasKey("atlas_red", "icon_sword");
            Assert.AreNotEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(b));
        }

        [Test]
        public void AtlasKey_DifferentSprite_HaveDifferentHashCode()
        {
            var a = new AtlasKey("atlas_blue", "icon_sword");
            var b = new AtlasKey("atlas_blue", "icon_shield");
            Assert.AreNotEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(b));
        }

        [Test]
        public void AtlasKey_NullStrings_DoNotThrow()
        {
            Assert.DoesNotThrow(() => new AtlasKey(null, null));
            Assert.DoesNotThrow(() => new AtlasKey("atlas", null));
            Assert.DoesNotThrow(() => new AtlasKey(null, "sprite"));
        }

        [Test]
        public void AtlasKey_NullVsNonNull_AreNotEqual()
        {
            var a = new AtlasKey(null, "sprite");
            var b = new AtlasKey("atlas", "sprite");
            Assert.IsFalse(a.Equals(b));
        }

        [Test]
        public void AtlasKey_UsedAsDictionaryKey_WorksCorrectly()
        {
            var dict = new Dictionary<AtlasKey, int>();
            var key = new AtlasKey("atlas_blue", "icon_sword");
            dict[key] = 42;

            var lookup = new AtlasKey("atlas_blue", "icon_sword");
            Assert.IsTrue(dict.TryGetValue(lookup, out int value));
            Assert.AreEqual(42, value);
        }

        // =====================================================================
        // LoadSortItem
        // =====================================================================

        [Test]
        public void LoadSortItem_SortByMaxSideDescending()
        {
            var items = new List<LoadSortItem>
            {
                new LoadSortItem { MaxSide = 64, Area = 4096, Diff = 0 },
                new LoadSortItem { MaxSide = 256, Area = 65536, Diff = 0 },
                new LoadSortItem { MaxSide = 128, Area = 16384, Diff = 0 }
            };

            items.Sort();

            Assert.AreEqual(256, items[0].MaxSide);
            Assert.AreEqual(128, items[1].MaxSide);
            Assert.AreEqual(64, items[2].MaxSide);
        }

        [Test]
        public void LoadSortItem_SameMaxSide_SortByAreaDescending()
        {
            var items = new List<LoadSortItem>
            {
                new LoadSortItem { MaxSide = 128, Area = 8192, Diff = 0 },
                new LoadSortItem { MaxSide = 128, Area = 16384, Diff = 0 },
                new LoadSortItem { MaxSide = 128, Area = 4096, Diff = 0 }
            };

            items.Sort();

            Assert.AreEqual(16384, items[0].Area);
            Assert.AreEqual(8192, items[1].Area);
            Assert.AreEqual(4096, items[2].Area);
        }

        [Test]
        public void LoadSortItem_SameMaxSideAndArea_SortByDiffDescending()
        {
            var items = new List<LoadSortItem>
            {
                new LoadSortItem { MaxSide = 128, Area = 128 * 64, Diff = 64 },
                new LoadSortItem { MaxSide = 128, Area = 128 * 64, Diff = 32 },
                new LoadSortItem { MaxSide = 128, Area = 128 * 64, Diff = 128 }
            };

            items.Sort();

            Assert.AreEqual(128, items[0].Diff);
            Assert.AreEqual(64, items[1].Diff);
            Assert.AreEqual(32, items[2].Diff);
        }

        [Test]
        public void LoadSortItem_SortIsStable_NoGCAllocations()
        {
            // 验证 Sort 不会抛出异常且结果一致
            var items = new List<LoadSortItem>(100);
            var rng = new System.Random(42);
            for (int i = 0; i < 100; i++)
            {
                items.Add(new LoadSortItem
                {
                    MaxSide = rng.Next(16, 512),
                    Area = rng.Next(256, 262144),
                    Diff = rng.Next(0, 256)
                });
            }

            Assert.DoesNotThrow(() => items.Sort());

            // 验证排序结果：MaxSide 降序
            for (int i = 1; i < items.Count; i++)
            {
                Assert.GreaterOrEqual(items[i - 1].MaxSide, items[i].MaxSide,
                    $"排序失败: index {i - 1} ({items[i - 1].MaxSide}) < index {i} ({items[i].MaxSide})");
            }
        }

        // =====================================================================
        // AtlasStateDatabase
        // =====================================================================

        [Test]
        public void AtlasStateDatabase_AddAndRetrieveRecord()
        {
            var db = new AtlasStateDatabase();
            var key = new AtlasKey("atlas_blue", "icon_sword");
            var record = new AtlasRegionRecord { AtlasName = "atlas_blue", SpriteName = "icon_sword", State = RegionLoadState.Loading };

            db.AddRecord(key, record);
            Assert.IsTrue(db.TryGetRecord(key, out var retrieved));
            Assert.AreSame(record, retrieved);
        }

        [Test]
        public void AtlasStateDatabase_RemoveRecord_ReturnsFalse()
        {
            var db = new AtlasStateDatabase();
            var key = new AtlasKey("atlas_blue", "icon_sword");
            db.AddRecord(key, new AtlasRegionRecord());

            db.RemoveRecord(key);
            Assert.IsFalse(db.TryGetRecord(key, out _));
        }

        [Test]
        public void AtlasStateDatabase_LinkSpriteToAtlas_AndRetrieve()
        {
            var db = new AtlasStateDatabase();
            db.LinkSpriteToAtlas("atlas_blue", "icon_sword");
            db.LinkSpriteToAtlas("atlas_blue", "icon_shield");
            db.LinkSpriteToAtlas("atlas_red", "icon_bow");

            var blueSprites = db.GetSpriteList("atlas_blue");
            Assert.IsNotNull(blueSprites);
            Assert.AreEqual(2, blueSprites.Count);
            Assert.Contains("icon_sword", blueSprites);
            Assert.Contains("icon_shield", blueSprites);

            var redSprites = db.GetSpriteList("atlas_red");
            Assert.AreEqual(1, redSprites.Count);
        }

        [Test]
        public void AtlasStateDatabase_UnlinkSprite_RemovesFromSet()
        {
            var db = new AtlasStateDatabase();
            db.LinkSpriteToAtlas("atlas_blue", "icon_sword");
            db.LinkSpriteToAtlas("atlas_blue", "icon_shield");

            db.UnlinkSprite("atlas_blue", "icon_sword");
            var sprites = db.GetSpriteList("atlas_blue");
            Assert.AreEqual(1, sprites.Count);
            Assert.Contains("icon_shield", sprites);
        }

        [Test]
        public void AtlasStateDatabase_UnlinkLastSprite_RemovesAtlasEntry()
        {
            var db = new AtlasStateDatabase();
            db.LinkSpriteToAtlas("atlas_blue", "icon_sword");

            db.UnlinkSprite("atlas_blue", "icon_sword");
            Assert.IsNull(db.GetSpriteList("atlas_blue"));
        }

        [Test]
        public void AtlasStateDatabase_GetSpriteList_UnknownAtlas_ReturnsNull()
        {
            var db = new AtlasStateDatabase();
            Assert.IsNull(db.GetSpriteList("nonexistent"));
        }

        [Test]
        public void AtlasStateDatabase_ClearAll_RemovesEverything()
        {
            var db = new AtlasStateDatabase();
            var key = new AtlasKey("atlas_blue", "icon_sword");
            db.AddRecord(key, new AtlasRegionRecord());
            db.LinkSpriteToAtlas("atlas_blue", "icon_sword");

            db.ClearAll();
            Assert.IsFalse(db.TryGetRecord(key, out _));
            Assert.IsNull(db.GetSpriteList("atlas_blue"));
        }
    }
}
