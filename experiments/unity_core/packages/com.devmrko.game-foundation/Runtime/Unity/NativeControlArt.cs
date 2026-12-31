#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Unity
{
    // Shared smooth control artwork, independent of pixel-art world sprites.
    public static class NativeControlArt
    {
        private static Sprite _disc,
            _ring,
            _rounded;

        /// <summary>Soft-cornered plate for sliced panels.</summary>
        public static Sprite Rounded =>
            _rounded != null
                ? _rounded
                : _rounded = Sprite.Create(
                    Circle(false).texture,
                    new UnityEngine.Rect(0, 0, 128, 128),
                    new Vector2(.5f, .5f),
                    400,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(62, 62, 62, 62)
                );

        public static Sprite Circle(bool ring)
        {
            if (ring && _ring != null)
                return _ring;
            if (!ring && _disc != null)
                return _disc;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(64, 64));
                float alpha = Mathf.Clamp01(63 - d);
                if (ring)
                    alpha *= Mathf.Clamp01(d - 60);
                pixels[y * size + x] = new Color(1, 1, 1, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture, new UnityEngine.Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
            if (ring)
                _ring = sprite;
            else
                _disc = sprite;
            return sprite;
        }
    }

    public sealed class NativeStick
        : MonoBehaviour,
            IPointerDownHandler,
            IDragHandler,
            IPointerUpHandler,
            IInitializePotentialDragHandler
    {
        private const float Reach = 46f,
            Dead = .12f,
            Margin = 62f;
        private static readonly Vector2 Rest = new Vector2(82, 84);
        public RectTransform Base,
            Knob;
        public Image Plate,
            Handle;
        public Vector2 Value { get; private set; }
        private int? _owner;
        private Vector2 _origin;

        // No drag threshold: the first pixel already steers.
        public void OnInitializePotentialDrag(PointerEventData e)
        {
            e.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_owner.HasValue || !Local(e, out var p))
                return;
            // Steer from where the thumb landed, even when the drawing has to stay inside the screen edge.
            _owner = e.pointerId;
            _origin = p;
            var size = ((RectTransform)transform).rect.size;
            Base.anchoredPosition = new Vector2(
                Mathf.Clamp(p.x, Margin, Mathf.Max(Margin, size.x - Margin)),
                Mathf.Clamp(p.y, Margin, Mathf.Max(Margin, size.y - Margin))
            );
            Look(true);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_owner != e.pointerId || !Local(e, out var p))
                return;
            var v = Vector2.ClampMagnitude((p - _origin) / Reach, 1f);
            Knob.anchoredPosition = v * 34f;
            float m = v.magnitude;
            Value = m <= Dead ? Vector2.zero : v / m * ((m - Dead) / (1f - Dead));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_owner == e.pointerId)
                Release();
        }

        private void OnDisable()
        {
            Release();
        }

        public void Release()
        {
            _owner = null;
            Value = Vector2.zero;
            Look(false);
            if (Knob != null)
                Knob.anchoredPosition = Vector2.zero;
            if (Base != null)
                Base.anchoredPosition = Rest;
        }

        private bool Local(PointerEventData e, out Vector2 p)
        {
            var r = (RectTransform)transform;
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p);
            p -= r.rect.min;
            return ok;
        }

        private void Look(bool held)
        {
            if (Plate != null)
                Plate.color = new Color(.035f, .10f, .085f, held ? .62f : .38f);
            if (Handle != null)
                Handle.color = held ? new Color(1, .88f, .62f, 1) : new Color(.95f, .83f, .56f, .8f);
        }
    }
}
#endif
