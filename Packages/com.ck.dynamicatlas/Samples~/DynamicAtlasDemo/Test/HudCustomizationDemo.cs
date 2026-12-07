using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CK.DynamicAtlas.Runtime;
using CK.Helper;
using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
    public sealed partial class HudCustomizationDemo : MonoBehaviour
    {
        private const string SkinAtlas = "kenney_ui-pack-adventure-PNG-Default";
        private const string RpgAtlas = "kenney_ui-pack-rpg-expansion-PNG";
        private const string MapAtlas = "kenney_board-game-icons-PNG-Default_64px";
        private static readonly string[] Series =
        {
            "kenney_ranks-pack-PNG-Default_size-Gold", "kenney_crosshair-pack-PNG-Outline",
            "kenney_cursor-pack-PNG-Basic-Default", "kenney_input-prompts_141-Keyboard__Mouse-Default"
        };
        private static readonly (string zh, string en)[] Titles =
        {
            ("玩家徽章", "Badge"), ("瞄准准星", "Reticle"), ("交互指针", "Pointer"), ("操作提示", "Input prompt")
        };
        [SerializeField] private Language language = Language.Chinese;
        private readonly List<(Text label, string zh, string en)> captions = new List<(Text, string, string)>();
        private bool skinLoadFailed;
        private static readonly string[] Defaults = { "rank012_2", "crosshair003_2", "hand_point", "keyboard_e" };
        private sealed class SkinSet
        {
            public readonly string Name, EnglishName, Atlas;
            public readonly string[] Keys;
            public readonly Color TextColor;

            public SkinSet(string name, string englishName, string atlas, Color textColor, params string[] keys)
            {
                Name = name;
                EnglishName = englishName;
                Atlas = atlas;
                Keys = keys;
                TextColor = textColor;
            }
        }

        private static readonly SkinSet[] Skins =
        {
            new SkinSet("冒险木纹", "Woodland", SkinAtlas, Color.black, "panel_brown_corners_a", "panel_grid_paper", "button_brown", "button_brown_close", "scrollbar_brown"),
            new SkinSet("科幻终端", "Orbital", SkinAtlas, Color.white, "panel_grey_bolts_blue", "panel_grid_blueprint", "button_grey", "button_grey_close", "scrollbar_future_grey"),
            new SkinSet("赤钢要塞", "Iron Keep", SkinAtlas, Color.white, "panel_grey_bolts_red", "panel_grey_dark", "button_red", "button_red_close", "scrollbar_future_red"),
            new SkinSet("羊皮卷宗", "Parchment", RpgAtlas, Color.black, "panel_brown_2", "panelInset_beigeLight", "buttonLong_beige", "iconCross_brown", "barBack_verticalMid"),
            new SkinSet("苍蓝行会", "Azure Guild", RpgAtlas, Color.white, "panel_blue", "panelInset_blue", "buttonLong_blue", "iconCross_blue", "barBlue_verticalMid")
        };

        private readonly string[][] catalog = new string[4][];
        private readonly int[] selected = new int[4];
        private readonly float[] offsets = new float[4];
        private readonly Image[] thumbnails = new Image[4], equipped = new Image[4];
        private readonly Dictionary<Image, (string atlas, string key)> bindings = new Dictionary<Image, (string, string)>();
        private readonly List<(Image image, int role)> skinParts = new List<(Image, int)>();
        private SpriteAssetCache cache;
        private int theme = -1, category = -1;
        private bool switching, ownsCursor;
        private Text status, themeText;
        private Button themeButton;
        private AtlasManager manager;

        private void Start()
        {
            CreateCanvas();
            var cfg = Instantiate(DynamicAtlasConfig.Default);
            cfg.enableDebugCanvas = false;
            cfg.atlasBaseDirectory = "Atlas";
            cfg.atlasSize = Mathf.Max(2048, cfg.minContainerSize);
            try
            {
                for (int i = 0; i < Series.Length; i++)
                {
                    catalog[i] = ReadCatalog(Series[i]);
                    selected[i] = Mathf.Max(0, Array.IndexOf(catalog[i], Defaults[i]));
                }
                manager = gameObject.AddComponent<AtlasManager>();
                manager.Init(cfg);
                cache = new SpriteAssetCache(manager, Border);
                manager.Handler = cache;
                cache.OnSpriteUpdated += RefreshSprite;
                BuildWorkbench();
                BuildBurstPool();
                BuildAtlasPreview();
                for (int i = 0; i < Series.Length; i++) Equip(i, selected[i]);
                StartCoroutine(ChangeTheme(0));
            }
            catch (Exception error)
            {
                Label(stage, "SetupError", "请先执行 / Run Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)\n" + error.Message,
                    40, 160, 1040, 180, 22);
                Debug.LogError("[HUD] " + error);
            }
            finally { Destroy(cfg); }
        }

        private static string[] ReadCatalog(string atlas)
        {
            string path = "Atlas/" + atlas + ".txt";
            if (!StreamingAssetFile.Exists(path)) throw new InvalidOperationException(path);
            var names = StreamingAssetFile.ReadAllLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith("#"))
                .Select(line => line.Split(',')[0].Trim()).OrderBy(key => key, StringComparer.Ordinal).ToArray();
            if (names.Length == 0) throw new InvalidOperationException(path);
            return names;
        }

        private static Vector4 Border(string atlas, string key)
        {
            if (atlas == RpgAtlas)
            {
                if (key.StartsWith("panel") || key.StartsWith("buttonLong")) return Vector4.one * 12;
                return Vector4.zero;
            }
            if (atlas != SkinAtlas) return Vector4.zero;
            // A nonzero border makes uGUI tile the sprite's inner UVs inside the atlas.
            if (key.StartsWith("panel_grid")) return Vector4.one * 16;
            if (key.StartsWith("panel_")) return Vector4.one * 12;
            if (key.StartsWith("button_") && !key.EndsWith("_close")) return Vector4.one * 8;
            if (key.StartsWith("scrollbar_")) return new Vector4(4, 8, 4, 8);
            return Vector4.zero;
        }

        private void RefreshSprite(string atlas, string key, Sprite sprite)
        {
            foreach (var pair in bindings)
                if (pair.Value == (atlas, key)) pair.Key.sprite = sprite;
        }

        private void Bind(Image image, string atlas, string key)
        {
            if (bindings.TryGetValue(image, out var old) && old == (atlas, key)) return;
            Unbind(image);
            image.enabled = false;
            bindings[image] = (atlas, key);
            cache.Retain(atlas, key, ok =>
            {
                if (ok && image && bindings.TryGetValue(image, out var current) && current == (atlas, key))
                {
                    image.sprite = cache.GetSprite(atlas, key);
                    image.enabled = image.sprite != null;
                }
            });
        }

        private void Unbind(Image image)
        {
            if (!bindings.TryGetValue(image, out var old)) return;
            bindings.Remove(image);
            image.sprite = null;
            cache.Release(old.atlas, old.key);
        }

        private IEnumerator ChangeTheme(int next)
        {
            if (switching) yield break;
            switching = true;
            themeButton.interactable = false;
            var skin = Skins[next];
            var keys = skin.Keys;
            int pending = keys.Length;
            bool loaded = true;
            foreach (string key in keys)
                cache.Retain(skin.Atlas, key, ok => { loaded &= ok; pending--; });
            while (pending > 0) yield return null;
            if (loaded)
            {
                foreach (var part in skinParts) Bind(part.image, skin.Atlas, keys[part.role]);
                map.GetComponent<Image>().type = keys[1].StartsWith("panel_grid") ? Image.Type.Tiled : Image.Type.Sliced;
                theme = next;
                languageText.color = skin.TextColor;
                themeText.color = skin.TextColor;
                foreach (var label in categoryLabels) label.color = skin.TextColor;
            }
            skinLoadFailed = !loaded;
            RefreshCaptions();
            foreach (string key in keys) cache.Release(skin.Atlas, key);
            switching = false;
            themeButton.interactable = true;
        }

        private string Local(string zh, string en) => language == Language.Chinese ? zh : en;

        private void ToggleLanguage()
        {
            language = language == Language.Chinese ? Language.English : Language.Chinese;
            RefreshCaptions();
        }

        private void RefreshCaptions()
        {
            foreach (var caption in captions) caption.label.text = Local(caption.zh, caption.en);
            themeText.text = theme < 0 ? Local("加载皮肤…", "Loading…")
                : Local("主题  /  " + Skins[theme].Name, "Theme  /  " + Skins[theme].EnglishName);
            status.text = skinLoadFailed
                ? Local("皮肤加载失败，请检查 Full Demo 图集数据后重试。", "Skin failed to load. Check the Full Demo atlas data and retry.")
                : Local("点击地图释放图标，连续点击可叠加。", "Click the map to launch icons. Click again to overlap bursts.");
            if (category >= 0) RefreshDrawerTitle();
            if (particles != null) RefreshBurstStats();
        }

        private void Equip(int group, int index)
        {
            selected[group] = index;
            string key = catalog[group][index];
            Bind(equipped[group], Series[group], key);
            Bind(thumbnails[group], Series[group], key);
            if (category == group) RefreshGrid();
        }

        private void Update()
        {
            if (!map) return;
            if (drawer && drawer.gameObject.activeSelf)
                drawer.anchoredPosition = Vector2.MoveTowards(drawer.anchoredPosition, DrawerPosition, 650 * Time.unscaledDeltaTime);
            if (Input.GetKeyDown(KeyCode.Escape)) OpenCategory(-1);
            Vector2 pointer = Input.mousePosition;
            bool inside = Application.isFocused && RectTransformUtility.RectangleContainsScreenPoint(map, pointer);
            var cursor = equipped[2].rectTransform;
            if (inside && RectTransformUtility.ScreenPointToWorldPointInRectangle(map, pointer, null, out var world))
            {
                cursor.position = world;
                if (!ownsCursor && Cursor.visible && equipped[2].sprite)
                {
                    ownsCursor = true;
                    Cursor.visible = false;
                }
                if (Input.GetKeyDown(KeyCode.E)) BurstAt(pointer, null);
            }
            else
            {
                cursor.anchoredPosition = IdlePointerPosition;
                RestoreCursor();
            }
        }

        private void RestoreCursor()
        {
            if (ownsCursor) Cursor.visible = true;
            ownsCursor = false;
        }

        private void OnDisable() => RestoreCursor();

        private void OnDestroy()
        {
            if (cache != null)
            {
                cache.OnSpriteUpdated -= RefreshSprite;
                cache.FreeAll();
            }
            if (ownedFont) Destroy(ownedFont);
        }
    }
}
