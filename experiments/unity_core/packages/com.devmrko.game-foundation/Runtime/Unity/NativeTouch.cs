#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Unity
{
    /// <summary>Shrinks a little while held, so a finger that covers the button still sees the press.</summary>
    public sealed class NativePressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float Pressed = .96f;
        private bool _down;
        private float _scale = 1f;

        public void OnPointerDown(PointerEventData e)
        {
            var b = GetComponent<Button>();
            _down = b == null || b.IsInteractable();
        }

        public void OnPointerUp(PointerEventData e)
        {
            _down = false;
        }

        public void OnPointerExit(PointerEventData e)
        {
            _down = false;
        }

        private void OnDisable()
        {
            _down = false;
            _scale = 1f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float target = _down ? Pressed : 1f;
            if (_scale == target)
                return;
            _scale = Mathf.MoveTowards(_scale, target, Time.unscaledDeltaTime * (_down ? 1.6f : .6f));
            transform.localScale = new Vector3(_scale, _scale, 1f);
        }
    }

    /// <summary>
    /// Round action button. It acts when touched, not when released, and shows the wait as a closing dial.
    /// A press while not ready is still reported, so the game may remember it for a moment.
    /// </summary>
    public sealed class NativeRoundButton : MonoBehaviour, IPointerDownHandler
    {
        public Action Pressed;
        public Image Face,
            Dial,
            Rim,
            Icon;
        public Text Label;
        private Color _face;
        private double _longest;

        public static NativeRoundButton Create(
            NativeUiSurface ui,
            string name,
            float size,
            Vector2 centre,
            Color face,
            Color ink,
            bool icon,
            Action pressed
        )
        {
            var r = NativeUiSurface.Rect(name, ui.Safe);
            r.anchorMin = r.anchorMax = new Vector2(1, 0);
            r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = centre;
            var b = r.gameObject.AddComponent<NativeRoundButton>();
            b.Pressed = pressed;
            b._face = face;
            b.Face = Circle(r, false, face);
            b.Face.raycastTarget = true;
            if (icon)
            {
                var i = NativeUiSurface.Rect("Icon", r);
                i.anchorMin = i.anchorMax = new Vector2(.5f, .60f);
                i.sizeDelta = Vector2.one * (size * .46f);
                b.Icon = i.gameObject.AddComponent<Image>();
                b.Icon.preserveAspect = true;
                b.Icon.raycastTarget = false;
            }
            b.Label = ui.Label(r, "", 20, ink, true);
            b.Label.alignment = TextAnchor.MiddleCenter;
            b.Label.lineSpacing = 1f;
            b.Label.verticalOverflow = VerticalWrapMode.Truncate;
            b.Label.resizeTextForBestFit = true;
            b.Label.resizeTextMinSize = 10;
            b.Label.rectTransform.anchorMin = icon ? new Vector2(.12f, .12f) : new Vector2(.12f, .2f);
            b.Label.rectTransform.anchorMax = icon ? new Vector2(.88f, .38f) : new Vector2(.88f, .8f);
            b.Label.rectTransform.offsetMin = b.Label.rectTransform.offsetMax = Vector2.zero;
            b.Dial = Circle(r, false, new Color(0, 0, 0, .45f));
            b.Dial.type = Image.Type.Filled;
            b.Dial.fillMethod = Image.FillMethod.Radial360;
            b.Dial.fillOrigin = (int)Image.Origin360.Top;
            b.Dial.fillClockwise = false;
            b.Dial.fillAmount = 0;
            b.Label.transform.SetAsLastSibling();
            b.Rim = Circle(r, true, Color.clear);
            r.gameObject.AddComponent<NativePressScale>().Pressed = .90f;
            return b;
        }

        private static Image Circle(RectTransform parent, bool ring, Color color)
        {
            var r = NativeUiSurface.Rect(ring ? "Rim" : "Disc", parent);
            NativeUiSurface.Stretch(r);
            var image = r.gameObject.AddComponent<Image>();
            image.sprite = NativeControlArt.Circle(ring);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public void Show(bool ready, double waitSeconds, string text, int size, float pulse)
        {
            if (waitSeconds <= 0)
                _longest = 0;
            else
                _longest = Math.Max(_longest, waitSeconds);
            Dial.fillAmount = _longest > 0 ? (float)(waitSeconds / _longest) : 0f;
            Face.color = ready || waitSeconds > 0 ? _face : new Color(_face.r * .45f, _face.g * .45f, _face.b * .45f, .75f);
            if (Label.text != text)
                Label.text = text;
            Label.resizeTextMaxSize = Label.fontSize = size;
            var ink = Label.color;
            ink.a = 1f;
            Label.color = ready ? ink : NativeUiSurface.Ink;
            Rim.color =
                pulse > 0 ? new Color(1f, .85f, .45f, .5f + .5f * pulse)
                : ready ? new Color(1f, .96f, .82f, .85f)
                : new Color(1f, 1f, 1f, .18f);
        }

        public void OnPointerDown(PointerEventData e) => Pressed?.Invoke();
    }

    /// <summary>Menu scrolling: soft ends, a thin position bar and a wheel that glides instead of jumping.</summary>
    public sealed class NativeScroll : ScrollRect
    {
        private const float WheelSpeed = 230f;

        public static NativeScroll Add(
            RectTransform viewport,
            RectTransform content,
            Transform barParent,
            float footer,
            float header
        )
        {
            var scroll = viewport.gameObject.AddComponent<NativeScroll>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.elasticity = .08f;
            var bar = NativeUiSurface.Rect("ScrollBar", barParent);
            bar.anchorMin = new Vector2(1, 0);
            bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(1, .5f);
            bar.offsetMin = new Vector2(-9, footer + 4);
            bar.offsetMax = new Vector2(-4, -header - 4);
            NativeUiSurface.Image(bar, new Color(1, 1, 1, .08f));
            var handle = NativeUiSurface.Image(bar, new Color(.94f, .73f, .34f, .75f));
            var b = bar.gameObject.AddComponent<Scrollbar>();
            b.direction = Scrollbar.Direction.BottomToTop;
            b.handleRect = handle.rectTransform;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = b;
            scroll.verticalScrollbarVisibility = ScrollbarVisibility.AutoHide;
            return scroll;
        }

        public override void OnScroll(PointerEventData data)
        {
            if (!IsActive() || content.rect.height <= viewport.rect.height)
                return;
            velocity = new Vector2(
                0f,
                Mathf.Clamp(velocity.y - Mathf.Clamp(data.scrollDelta.y, -3f, 3f) * WheelSpeed, -2400f, 2400f)
            );
        }

        protected override void LateUpdate()
        {
            // A page that fits must not wobble under a finger.
            if (content != null && viewport != null)
                movementType = content.rect.height > viewport.rect.height + .5f ? MovementType.Elastic : MovementType.Clamped;
            base.LateUpdate();
        }
    }
}
#endif
