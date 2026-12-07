using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
    public sealed partial class HudCustomizationDemo
    {
        private static readonly Color Ink = new Color32(29, 35, 38, 255);
        private static readonly Color Brass = new Color32(246, 207, 132, 255);
        private static readonly Vector2 IdlePointerPosition = new Vector2(95, -14);
        private RectTransform stage, map;
        private Font font, ownedFont;
        private Text languageText;
        private const int MapWidth = 892, MapHeight = 580;
        private readonly Text[] categoryLabels = new Text[4];

        private void CreateCanvas()
        {
            var canvas = new GameObject("HUD Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (!EventSystem.current)
                new GameObject("HUD Input", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);

            ownedFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" }, 24);
            font = ownedFont ? ownedFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var background = ImageBox((RectTransform)canvas.transform, "Backdrop", 0, 0, 0, 0, Ink);
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            stage = Box(background.rectTransform, "Workbench", 0, 0, 1568, 846);
            Center(stage, 0, 0);
        }

        private static RectTransform Box(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        private static void Center(RectTransform rt, float x, float y)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one * .5f;
            rt.anchoredPosition = new Vector2(x, y);
        }

        private static Image ImageBox(RectTransform parent, string name, float x, float y, float w, float h, Color color)
        {
            var img = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Text Label(RectTransform parent, string name, string caption, float x, float y,
            float w, float h, int size, TextAnchor align = TextAnchor.MiddleLeft, string english = null)
        {
            var label = Box(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            label.text = english == null ? caption : Local(caption, english);
            if (english != null) captions.Add((label, caption, english));
            label.font = font;
            label.fontSize = size;
            label.alignment = align;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private Image Skin(RectTransform parent, string name, int role, float x, float y, float w, float h)
        {
            var img = ImageBox(parent, name, x, y, w, h, Color.white);
            img.type = role == 3 ? Image.Type.Simple : Image.Type.Sliced;
            skinParts.Add((img, role));
            return img;
        }

        private static Button Clickable(Image target, UnityEngine.Events.UnityAction action)
        {
            target.raycastTarget = true;
            var btn = target.gameObject.AddComponent<Button>();
            btn.targetGraphic = target;
            btn.onClick.AddListener(action);
            return btn;
        }

        private void BuildWorkbench()
        {
            Skin(stage, "Frame", 0, 0, 0, 1568, 846);
            var header = ImageBox(stage, "Title bar", 14, 14, 1540, 76, Ink).rectTransform;
            Label(header, "Title", "远征手册", 22, 0, 322, 76, 34, english: "Expedition Journal");
            Label(header, "Subtitle", "HUD 自定义", 352, 4, 300, 70, 20, english: "HUD Workbench").color = Brass;
            var toggle = Skin(header, "Theme", 2, 1100, 13, 264, 50);
            themeButton = Clickable(toggle, () => StartCoroutine(ChangeTheme((theme + 1) % Skins.Length)));
            themeText = Label(toggle.rectTransform, "Theme name", "加载皮肤…", 0, 0, 264, 50, 18, TextAnchor.MiddleCenter);
            themeText.color = Ink;

            var languageButton = Skin(header, "Language", 2, 1380, 13, 144, 50);
            Clickable(languageButton, ToggleLanguage);
            languageText = Label(languageButton.rectTransform, "Language name", "English", 0, 0, 144, 50, 19,
                TextAnchor.MiddleCenter, "中文");
            languageText.color = Ink;

            var nav = ImageBox(stage, "Loadout", 14, 104, MapWidth, 76, Ink).rectTransform;
            for (int i = 0; i < Titles.Length; i++)
            {
                int group = i;
                var btn = Skin(nav, "Category " + i, 2, 8 + 221 * i, 5, 212, 66);
                Clickable(btn, () => OpenCategory(group));
                var well = ImageBox(btn.rectTransform, "Icon well", 11, 11, 44, 44, Ink);
                thumbnails[i] = Icon(well.rectTransform, "Thumbnail", 5, 5, 34);
                categoryLabels[i] = Label(btn.rectTransform, "Name", Titles[i].zh, 65, 0, 142, 66, 20, english: Titles[i].en);
            }

            map = Skin(stage, "Field map", 1, 14, 192, MapWidth, MapHeight).rectTransform;
            var paper = map.GetComponent<Image>();
            paper.type = Image.Type.Tiled;
            paper.pixelsPerUnitMultiplier = .65f;
            paper.raycastTarget = true;
            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(data =>
            {
                var pointer = (PointerEventData)data;
                if (pointer.button == PointerEventData.InputButton.Left)
                    BurstAt(pointer.position, pointer.pressEventCamera);
            });
            map.gameObject.AddComponent<EventTrigger>().triggers.Add(click);
            map.gameObject.AddComponent<RectMask2D>();
            var player = ImageBox(map, "Player card", 12, 12, 189, 53, Ink).rectTransform;
            equipped[0] = Icon(player, "Equipped badge", 8, 5, 42);
            Label(player, "Player", "远征队长", 60, 0, 125, 53, 19, english: "Party leader");
            var mapCenter = Box(map, "Survey area", 0, 0, 440, 290);
            Center(mapCenter, 0, -12);
            Trail(mapCenter, new Vector2(73, 76), new Vector2(220, 130));
            Trail(mapCenter, new Vector2(220, 130), new Vector2(363, 70));
            MapIcon(mapCenter, "Watchtower", "structure_watchtower", 44, 45, 52);
            MapIcon(mapCenter, "Outpost", "flag_triangle", 345, 48, 40);
            MapIcon(mapCenter, "Camp", "campfire", 187, 98, 66);
            equipped[1] = Icon(mapCenter, "Equipped reticle", 184, 92, 72);
            var prompt = ImageBox(mapCenter, "Camp prompt", 123, 184, 194, 50, Ink);
            equipped[3] = Icon(prompt.rectTransform, "Equipped prompt", 8, 4, 42);
            Label(prompt.rectTransform, "Interaction", "释放图标", 60, 0, 132, 50, 19, english: "Launch icons");
            equipped[2] = Icon(map, "Equipped pointer", 0, 0, 36);
            Center(equipped[2].rectTransform, IdlePointerPosition.x, IdlePointerPosition.y);
            equipped[2].rectTransform.pivot = new Vector2(0, 1);

            var footer = ImageBox(stage, "Footer", 14, 786, 1540, 46, Ink).rectTransform;
            status = Label(footer, "Status", "", 18, 0, 860, 46, 19);
            burstStats = Label(footer, "Burst stats", "", 902, 0, 618, 46, 19, TextAnchor.MiddleRight);
            BuildDrawer();
            RefreshCaptions();
        }

        private Image Icon(RectTransform parent, string name, float x, float y, float size)
        {
            var image = ImageBox(parent, name, x, y, size, size, Color.white);
            image.preserveAspect = true;
            return image;
        }

        private Image MapIcon(RectTransform parent, string name, string key, float x, float y, float size)
        {
            var image = Icon(parent, name, x, y, size);
            image.color = new Color32(84, 67, 52, 255);
            Bind(image, MapAtlas, key);
            return image;
        }

        private static void Trail(RectTransform parent, Vector2 start, Vector2 end)
        {
            for (int step = 1; step < 10; step++)
            {
                Vector2 point = Vector2.Lerp(start, end, step / 10f);
                ImageBox(parent, "Trail", point.x, point.y, 5, 4, new Color32(99, 94, 78, 190));
            }
        }

    }
}
