#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Unity
{
    // Uniform cover crop: UV changes, never independent X/Y stretching.
    public sealed class NativeCoverArt : MonoBehaviour
    {
        public UnityEngine.Rect Region = new UnityEngine.Rect(0, 0, 1, 1);
        public Vector2 Focus = new Vector2(.5f, .5f);
        private RawImage _image;
        private Vector2 _last;

        public static NativeCoverArt Add(Transform parent, Texture2D texture, UnityEngine.Rect region)
        {
            var rect = NativeUiSurface.Rect("CoverArt", parent);
            NativeUiSurface.Stretch(rect);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var cover = rect.gameObject.AddComponent<NativeCoverArt>();
            cover.Region = region;
            cover._image = image;
            cover.Refresh();
            return cover;
        }

        private void LateUpdate()
        {
            if (_image != null && ((RectTransform)transform).rect.size != _last)
                Refresh();
        }

        private void Refresh()
        {
            if (_image == null || _image.texture == null)
                return;
            _last = ((RectTransform)transform).rect.size;
            if (_last.x <= 0 || _last.y <= 0)
                return;
            float source = _image.texture.width * Region.width / (_image.texture.height * Region.height),
                target = _last.x / _last.y;
            var uv = Region;
            if (source > target)
            {
                uv.width = Region.width * target / source;
                uv.x = Region.x + (Region.width - uv.width) * Focus.x;
            }
            else
            {
                uv.height = Region.height * source / target;
                uv.y = Region.y + (Region.height - uv.height) * Focus.y;
            }
            _image.uvRect = uv;
        }

        private static Texture2D _shade;

        public static void Shade(Transform parent, int sibling)
        {
            if (_shade == null)
            {
                _shade = new Texture2D(1, 64, TextureFormat.RGBA32, false);
                _shade.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < 64; y++)
                {
                    float t = y / 63f;
                    _shade.SetPixel(0, y, new Color(.025f, .07f, .055f, Mathf.Lerp(.97f, .12f, Mathf.SmoothStep(0, 1, t))));
                }
                _shade.Apply();
            }
            var rect = NativeUiSurface.Rect("LegibilityShade", parent);
            NativeUiSurface.Stretch(rect);
            rect.SetSiblingIndex(sibling);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = _shade;
            image.raycastTarget = false;
        }
    }
}
#endif
