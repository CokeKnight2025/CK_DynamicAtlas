using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Demo
{
    internal sealed class PackedAtlasImage : RawImage
    {
        internal SpriteAssetCache Cache { get; set; }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (texture == null || Cache == null) return;

            // Keep the full atlas coordinate space and sample only live sprite rectangles.
            // Unallocated and released pixels in the GPU texture may contain old data.
            Rect bounds = GetPixelAdjustedRect();
            float inverseWidth = 1f / texture.width;
            float inverseHeight = 1f / texture.height;
            foreach (var sprite in Cache.GetPackedSprites())
            {
                if (sprite.texture != texture) continue;
                Rect region = sprite.textureRect;
                float left = region.xMin * inverseWidth;
                float right = region.xMax * inverseWidth;
                float bottom = region.yMin * inverseHeight;
                float top = region.yMax * inverseHeight;
                int first = vertices.currentVertCount;
                AddCorner(vertices, bounds, left, bottom);
                AddCorner(vertices, bounds, left, top);
                AddCorner(vertices, bounds, right, top);
                AddCorner(vertices, bounds, right, bottom);
                vertices.AddTriangle(first, first + 1, first + 2);
                vertices.AddTriangle(first + 2, first + 3, first);
            }
        }

        private void AddCorner(VertexHelper vertices, Rect bounds, float u, float v)
        {
            var position = new Vector3(bounds.xMin + u * bounds.width, bounds.yMin + v * bounds.height);
            vertices.AddVert(position, color, new Vector2(u, v));
        }
    }
}
