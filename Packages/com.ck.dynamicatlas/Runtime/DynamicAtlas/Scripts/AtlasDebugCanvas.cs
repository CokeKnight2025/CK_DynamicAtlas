#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// Editor-only debug utility that creates a WorldSpace Canvas
    /// displaying the runtime atlas texture for visual inspection.
    /// </summary>
    public static class AtlasDebugCanvas
    {
        private static GameObject _canvasGO;
        private static RawImage _rawImage;

        public static void Create(Texture2D atlasTexture, int atlasSize)
        {
            if (_canvasGO != null) return;

            _canvasGO = new GameObject("AtlasDebugCanvas");
            //_canvasGO.hideFlags = HideFlags.DontSave;
            var canvas = _canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.localPosition = DynamicAtlasConfig.Default.debugCanvasPosition;

            var rawImageGO = new GameObject("RuntimeAtlasImage");
            //rawImageGO.hideFlags = HideFlags.DontSave;
            rawImageGO.transform.SetParent(_canvasGO.transform, false);
            _rawImage = rawImageGO.AddComponent<RawImage>();
            _rawImage.rectTransform.sizeDelta = new Vector2(atlasSize, atlasSize);
            _rawImage.texture = atlasTexture;
        }

        public static void UpdateTexture(Texture2D newTexture)
        {
            if (_rawImage != null)
            {
                _rawImage.texture = newTexture;
            }
        }

        public static void Destroy()
        {
            if (_canvasGO != null)
            {
                Object.Destroy(_canvasGO);
                _canvasGO = null;
                _rawImage = null;
            }
        }
    }
}
#endif
