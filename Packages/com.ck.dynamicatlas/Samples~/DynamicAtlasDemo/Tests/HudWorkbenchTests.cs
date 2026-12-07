#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo.Tests
{
    public class HudWorkbenchTests
    {
        private Transform root;

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
            string path = AssetDatabase.GUIDToAssetPath("2ddcadc7a2b94b93afc93eeb883beee2");
            Assert.That(path, Is.Not.Empty, "Import the Dynamic Atlas Demo sample.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            root = UnityEngine.Object.FindObjectOfType<HudCustomizationDemo>().transform;
            yield return null; // The scene load can complete before the workbench's Start.
            yield return Ready(() => SpriteName("Frame") == "panel_brown_corners_a");
        }

        [UnityTest]
        public IEnumerator ScrollEquipSwapSkinAndReopen()
        {
            Assert.That(Image("Frame").sprite.border.x, Is.Positive);
            Assert.That(Image("Field map").type, Is.EqualTo(UnityEngine.UI.Image.Type.Tiled));
            Assert.That(Image("Field map").sprite.border.x, Is.Positive);
            string badge = SpriteName("Equipped badge");
            Click("Category 1");
            var scroll = root.GetComponentInChildren<ScrollRect>();
            Assert.That(scroll, Is.Not.Null);
            Assert.That(scroll.GetComponentsInChildren<Button>(true).Length, Is.LessThanOrEqualTo(41));
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            yield return null;
            var bottom = scroll.content.GetComponentsInChildren<Button>()
                .OrderBy(b => b.GetComponent<RectTransform>().anchoredPosition.y)
                .ThenByDescending(b => b.GetComponent<RectTransform>().anchoredPosition.x).First();
            var icon = bottom.GetComponentsInChildren<Image>()[1];
            yield return Ready(() => icon.sprite != null);
            string last = icon.sprite.name;
            Assert.That(last, Does.StartWith("crosshair200"));
            bottom.onClick.Invoke();
            yield return Ready(() => SpriteName("Equipped reticle") == last);

            float offset = scroll.content.anchoredPosition.y;
            Click("Theme");
            yield return Ready(() => SpriteName("Frame") == "panel_grey_bolts_blue");
            Assert.That(SpriteName("Scroll handle"), Is.EqualTo("scrollbar_future_grey"));
            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(offset).Within(1));
            Click("Close");
            Assert.That(SpriteName("Equipped reticle"), Is.EqualTo(last));
            Click("Category 0");
            Click("Category 2");
            Click("Category 3");
            Click("Category 1");
            yield return Ready(() => icon.sprite && icon.sprite.name == last);
            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(offset).Within(1));
            Assert.That(SpriteName("Equipped badge"), Is.EqualTo(badge));
            foreach (string frame in new[] { "panel_grey_bolts_red", "panel_brown_2", "panel_blue", "panel_brown_corners_a" })
            {
                Click("Theme");
                yield return Ready(() => SpriteName("Frame") == frame);
                Assert.That(SpriteName("Equipped reticle"), Is.EqualTo(last));
                Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(offset).Within(1));
            }
            var manager = root.GetComponent<Runtime.AtlasManager>();
            manager.RepackImmediate();
            yield return null;
            Assert.That(Image("Equipped reticle").sprite.name, Is.EqualTo(last));
        }

        [UnityTest]
        public IEnumerator RepeatedBurstsReusePoolAndReleaseAtlasRegions()
        {
            var manager = root.GetComponent<Runtime.AtlasManager>();
            var board = Image("Runtime Atlas Preview");
            Assert.That(board.canvas.rootCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            var preview = board.GetComponentInChildren<RawImage>();
            yield return Ready(() => SpriteName("Equipped prompt") != "" && SpriteName("Outpost") != "");
            var layer = root.GetComponentsInChildren<RectTransform>().Single(r => r.name == "Icon bursts");
            var pool = layer.GetComponentsInChildren<Image>(true);
            Assert.That(pool.Length, Is.EqualTo(384));
            var map = Image("Field map");
            var point = map.rectTransform.TransformPoint(map.rectTransform.rect.center + new Vector2(43, -18));
            var screenPoint = RectTransformUtility.WorldToScreenPoint(null, point);
            ClickAt(map, screenPoint);
            Assert.That(pool.Count(img => Vector3.Distance(img.rectTransform.position, point) < .1f), Is.EqualTo(64));
            yield return Ready(() => pool.Count(img => img.enabled && img.sprite) >= 48);
            var flying = pool.First(img => img.enabled);
            var previous = flying.rectTransform.anchoredPosition;
            yield return null;
            Assert.That(flying.rectTransform.anchoredPosition, Is.Not.EqualTo(previous));

            for (int i = 0; i < 8; i++) ClickAt(map, screenPoint);
            yield return Ready(() => pool.Count(img => img.enabled && img.sprite) > 128);
            Assert.That(layer.childCount, Is.EqualTo(pool.Length));
            Canvas.ForceUpdateCanvases();
            int busyVertices = preview.canvasRenderer.GetMesh().vertexCount;
            Assert.That(busyVertices, Is.GreaterThan(4 * 48));
            yield return Ready(() => pool.All(img => !img.enabled && !img.sprite));
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(preview.canvasRenderer.GetMesh().vertexCount, Is.LessThan(busyVertices));
            Assert.That(SpriteName("Equipped prompt"), Is.Not.Empty);
            var before = manager.runtimeAtlas;
            manager.RepackImmediate();
            yield return Ready(() => manager.runtimeAtlas != before && preview.texture == manager.runtimeAtlas);
        }

        [UnityTest]
        public IEnumerator SwitchLanguageWithDrawerAndBurstActive()
        {
            ClickAt(Image("Category 1"));
            ClickAt(Image("Theme"));
            yield return Ready(() => SpriteName("Frame") == "panel_grey_bolts_blue");
            var scroll = root.GetComponentInChildren<ScrollRect>();
            scroll.verticalNormalizedPosition = .4f;
            yield return null;
            float y = scroll.content.anchoredPosition.y;
            var map = Image("Field map");
            var preview = Image("Runtime Atlas Preview");
            var square = Image("Atlas bounds").rectTransform;
            Assert.That(square.rect.width, Is.EqualTo(square.rect.height));
            RectTransform stage = (RectTransform)preview.transform.parent;
            var reserved = RectTransformUtility.CalculateRelativeRectTransformBounds(stage, preview.transform);
            var drawerBox = Image("Library").rectTransform;
            var corners = new Vector3[4];
            drawerBox.GetWorldCorners(corners);
            Assert.That(stage.InverseTransformPoint(corners[2]).x, Is.LessThan(reserved.min.x));
            var reticle = Image("Equipped reticle").sprite;
            ClickAt(map);
            yield return Ready(() => root.GetComponentsInChildren<Image>().Any(i => i.name.StartsWith("Burst icon") && i.enabled));
            ClickAt(Image("Language"));
            Assert.That(Caption("Language name"), Is.EqualTo("中文"));
            Assert.That(Caption("Atlas title"), Is.EqualTo("Runtime atlas"));
            Assert.That(Caption("Theme name"), Does.Contain("Orbital"));
            Assert.That(Caption("Series"), Does.StartWith("Reticle"));
            Assert.That(Caption("Burst stats"), Does.Contain("per burst"));
            Assert.That(Image("Equipped reticle").sprite, Is.SameAs(reticle));
            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(y).Within(1));
            ClickAt(Image("Language"));
            Assert.That(Caption("Series"), Does.StartWith("瞄准准星"));
            Assert.That(Caption("Atlas title"), Is.EqualTo("运行时图集"));
            Assert.That(Caption("Burst stats"), Does.Contain("使用中"));
        }

        private string Caption(string name) => root.GetComponentsInChildren<Text>().Single(t => t.name == name).text;

        [UnityTest]
        public IEnumerator PointerCanEquipFromEverySeries()
        {
            string[] slots = { "Equipped badge", "Equipped reticle", "Equipped pointer", "Equipped prompt" };
            for (int i = 0; i < slots.Length; i++)
            {
                ClickAt(Image("Category " + i));
                yield return null;
                var tile = Image("Tile 2");
                var icon = tile.transform.Find("Icon").GetComponent<Image>();
                yield return Ready(() => icon.enabled && icon.sprite);
                string expected = icon.sprite.name;
                ClickAt(tile);
                yield return Ready(() => SpriteName(slots[i]) == expected);
                var wheel = new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down * 4 };
                ExecuteEvents.ExecuteHierarchy(tile.gameObject, wheel, ExecuteEvents.scrollHandler);
                yield return null;
                Assert.That(root.GetComponentInChildren<ScrollRect>().content.anchoredPosition.y, Is.Positive);
                ClickAt(Image("Close"));
                Assert.That(SpriteName(slots[i]), Is.EqualTo(expected));
            }
        }

        private static void ClickAt(Image target, Vector2? screenPoint = null)
        {
            Canvas.ForceUpdateCanvases();
            var center = target.rectTransform.TransformPoint(target.rectTransform.rect.center);
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = screenPoint ?? RectTransformUtility.WorldToScreenPoint(null, center)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.Positive, target.name);
            Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler),
                Is.EqualTo(target.gameObject), target.name);
        }

        private static IEnumerator Ready(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "Timed out waiting for HUD atlas or UI.");
        }

        private Image Image(string name) => root.GetComponentsInChildren<Image>(true).Single(i => i.name == name);
        private string SpriteName(string name) => Image(name).sprite ? Image(name).sprite.name : "";
        private void Click(string name) => root.GetComponentsInChildren<Button>().Single(b => b.name == name).onClick.Invoke();
    }
}
#endif
