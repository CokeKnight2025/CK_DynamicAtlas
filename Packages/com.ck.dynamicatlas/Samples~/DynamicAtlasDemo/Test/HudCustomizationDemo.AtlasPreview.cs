using UnityEngine;

namespace CK.DynamicAtlas.Demo
{
    public sealed partial class HudCustomizationDemo
    {
        private PackedAtlasImage atlasPreview;
        private int boardVersion = -1;

        private void BuildAtlasPreview()
        {
            var board = ImageBox(stage, "Runtime Atlas Preview", 920, 104, 634, 668, Ink).rectTransform;
            Label(board, "Atlas title", "运行时图集", 16, 0, 380, 52, 24, english: "Runtime atlas");
            var texture = manager.runtimeAtlas;
            Label(board, "Atlas size", $"{texture.width} × {texture.height}", 404, 0, 214, 52, 18,
                TextAnchor.MiddleRight).color = Brass;
            var square = ImageBox(board, "Atlas bounds", 13, 52, 608, 608, new Color32(48, 58, 65, 255));
            var rect = Box(square.rectTransform, "Live regions", 0, 0, 608, 608);
            atlasPreview = rect.gameObject.AddComponent<PackedAtlasImage>();
            atlasPreview.raycastTarget = false;
            atlasPreview.Cache = cache;
            RefreshAtlasPreview();
        }

        private void RefreshAtlasPreview()
        {
            if (!atlasPreview) return;
            if (atlasPreview.texture != manager.runtimeAtlas) atlasPreview.texture = manager.runtimeAtlas;
            if (boardVersion == cache.PreviewVersion) return;
            boardVersion = cache.PreviewVersion;
            atlasPreview.SetVerticesDirty();
        }
    }
}
