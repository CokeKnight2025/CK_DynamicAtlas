using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
    public sealed partial class HudCustomizationDemo
    {
        private const int Columns = 4, RowHeight = 70, PoolRows = 10;
        private const float ViewHeight = MapHeight - 96;
        private static readonly Vector2 DrawerPosition = new Vector2(571, -192);
        private sealed class Tile
        {
            public Image Background, Icon;
            public int Index = -1;
        }

        private readonly Tile[] tiles = new Tile[Columns * PoolRows];
        private RectTransform drawer, content;
        private ScrollRect scroll;
        private Text drawerTitle;
        private int firstRow = -1;

        private void BuildDrawer()
        {
            drawer = Skin(stage, "Library", 0, DrawerPosition.x, -DrawerPosition.y, 335, MapHeight).rectTransform;
            var titleBar = ImageBox(drawer, "Library header", 10, 10, 315, 52, Ink).rectTransform;
            drawerTitle = Label(titleBar, "Series", "", 12, 0, 228, 52, 18);
            var close = Skin(titleBar, "Close", 3, 247, 9, 58, 32);
            Clickable(close, () => OpenCategory(-1));

            var viewport = ImageBox(drawer, "Icon viewport", 13, 76, 284, ViewHeight, Ink);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Box(viewport.rectTransform, "Content", 0, 0, 284, ViewHeight);
            scroll = drawer.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35;

            var track = ImageBox(drawer, "Scroll track", 302, 76, 19, ViewHeight, Ink);
            track.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            var handle = Skin(track.rectTransform, "Scroll handle", 4, 0, 0, 0, 0);
            handle.raycastTarget = true;
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.onValueChanged.AddListener(_ =>
            {
                if (category >= 0 && FirstVisibleRow() != firstRow) RefreshGrid();
            });

            for (int i = 0; i < tiles.Length; i++)
            {
                var bg = ImageBox(content, "Tile " + i, 0, 0, 63, 63, Ink);
                var tile = new Tile { Background = bg, Icon = Icon(bg.rectTransform, "Icon", 9, 9, 45) };
                tiles[i] = tile;
                Clickable(bg, () =>
                {
                    if (tile.Index >= 0 && category >= 0) Equip(category, tile.Index);
                });
            }
            drawer.gameObject.SetActive(false);
        }

        private void OpenCategory(int next)
        {
            if (next == category) return;
            bool opening = category < 0;
            if (!opening) offsets[category] = content.anchoredPosition.y;
            scroll.StopMovement();
            category = next;
            firstRow = -1;
            foreach (var tile in tiles)
            {
                Unbind(tile.Icon);
                tile.Index = -1;
            }
            bool open = next >= 0;
            drawer.gameObject.SetActive(open);
            map.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, open ? 545 : MapWidth);
            if (!open) return;
            if (opening) drawer.anchoredPosition = DrawerPosition + Vector2.right * 10;
            int count = catalog[next].Length;
            RefreshDrawerTitle();
            float height = Mathf.CeilToInt(count / (float)Columns) * RowHeight;
            content.sizeDelta = new Vector2(content.sizeDelta.x, height);
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(offsets[next], 0, Mathf.Max(0, height - ViewHeight)));
            RefreshGrid();
        }

        private void RefreshDrawerTitle()
        {
            var title = Titles[category];
            drawerTitle.text = Local(title.zh, title.en) + "   /   " + catalog[category].Length;
        }

        private int FirstVisibleRow() => Mathf.Max(0, Mathf.FloorToInt(content.anchoredPosition.y / RowHeight) - 1);

        private void RefreshGrid()
        {
            firstRow = FirstVisibleRow();
            int start = firstRow * Columns;
            for (int index = start; index < start + tiles.Length; index++)
            {
                var tile = tiles[index % tiles.Length];
                if (index >= catalog[category].Length)
                {
                    Unbind(tile.Icon);
                    tile.Index = -1;
                    tile.Background.gameObject.SetActive(false);
                    continue;
                }
                if (tile.Index != index)
                {
                    tile.Index = index;
                    tile.Background.gameObject.SetActive(true);
                    tile.Background.rectTransform.anchoredPosition = new Vector2(5 + index % Columns * 70, -4 - index / Columns * RowHeight);
                    Bind(tile.Icon, Series[category], catalog[category][index]);
                }
                tile.Background.color = selected[category] == index ? new Color32(158, 114, 53, 255) : new Color32(65, 73, 77, 255);
            }
        }
    }
}
