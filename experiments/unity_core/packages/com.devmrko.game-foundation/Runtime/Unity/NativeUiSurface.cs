#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
namespace GameFoundation.Unity
{
    // Native engine layout, one uniform scale, logical-pixel typography, safe-area anchors.
    public sealed class NativeUiSurface
    {
        public static float TextScale = 1f;
        public static readonly Color Ink = new Color(.94f, .96f, .91f);
        public static readonly Color Muted = new Color(.72f, .80f, .76f);
        public static readonly Color Gold = new Color(.94f, .73f, .34f);
        public static readonly Color Pine = new Color(.055f, .12f, .105f);
        public static readonly Color CardColor = new Color(.09f, .19f, .16f, .98f);
        public readonly GameObject Root;
        public readonly RectTransform Safe;
        public readonly Font Font;
        public readonly Canvas Canvas;
        public bool Portrait => LogicalSize.y > LogicalSize.x;
        public static Vector2 LogicalSize => new Vector2(Screen.width, Screen.height) / Density;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern float GFUiPixelRatio();
#endif

        public static float Density
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return Mathf.Clamp(GFUiPixelRatio(), .25f, 4f);
#else
                return 1f;
#endif
            }
        }
        private readonly CanvasScaler _scaler;
        private float _fit = 1f;

        // Below 1 the whole surface is drawn smaller, so a screen made for a normal phone still fits a small or short window.
        public float Fit
        {
            get => _fit;
            set
            {
                _fit = Mathf.Clamp(value, .4f, 1f);
                Resize();
            }
        }

        // Safe area in logical pixels before Fit is applied.
        public static Vector2 SafeLogicalSize => Screen.safeArea.size / Density;

        // Height the column inside a panel asks for at the panel's present width.
        public static float NeededHeight(RectTransform panel)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            return LayoutUtility.GetPreferredHeight(panel);
        }

        private static Sprite _rounded;

        public NativeUiSurface(string name, Font font, bool opaque, int order)
        {
            Font = font;
            Root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas = Root.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = order;
            _scaler = Root.GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            if (opaque)
                Image(Root.transform, Pine, false);
            Safe = Rect("SafeArea", Root.transform);
            Stretch(Safe);
            if (EventSystem.current == null)
                new GameObject("GameUiEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Resize();
        }

        public void Resize()
        {
            _scaler.scaleFactor = Canvas.scaleFactor = Density * _fit;
            // In screen pixels; the default 10 makes an ordinary tap on a dense phone screen count as a drag.
            if (EventSystem.current != null)
                EventSystem.current.pixelDragThreshold = Mathf.RoundToInt(10 * Density);
            var area = Screen.safeArea;
            Safe.anchorMin = new Vector2(area.xMin / Mathf.Max(1, Screen.width), area.yMin / Mathf.Max(1, Screen.height));
            Safe.anchorMax = new Vector2(area.xMax / Mathf.Max(1, Screen.width), area.yMax / Mathf.Max(1, Screen.height));
            Safe.offsetMin = Safe.offsetMax = Vector2.zero;
        }

        public void Visible(bool yes)
        {
            if (!yes && Root.activeSelf && EventSystem.current != null)
            {
                var current = EventSystem.current.currentSelectedGameObject;
                if (current != null && current.transform.IsChildOf(Root.transform))
                    EventSystem.current.SetSelectedGameObject(null);
            }
            Root.SetActive(yes);
            if (yes)
                Resize();
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var c = parent.GetChild(i);
                c.gameObject.SetActive(false);
                c.SetParent(null, false);
                UnityEngine.Object.Destroy(c.gameObject);
            }
        }

        public static Image Image(Transform parent, Color color, bool rounded = true)
        {
            var r = Rect("Panel", parent);
            Stretch(r);
            var im = r.gameObject.AddComponent<Image>();
            im.color = color;
            im.raycastTarget = false;
            if (rounded)
            {
                im.sprite = Rounded();
                im.type = UnityEngine.UI.Image.Type.Sliced;
            }
            return im;
        }

        private static Sprite Rounded()
        {
            if (_rounded != null)
                return _rounded;
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[1024];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x - 15.5f) - 7.5f),
                    dy = Mathf.Max(0, Mathf.Abs(y - 15.5f) - 7.5f);
                px[y * 32 + x] = new Color(1, 1, 1, Mathf.Clamp01(8.5f - Mathf.Sqrt(dx * dx + dy * dy)));
            }
            t.SetPixels(px);
            t.Apply();
            _rounded = Sprite.Create(
                t,
                new UnityEngine.Rect(0, 0, 32, 32),
                new Vector2(.5f, .5f),
                100,
                0,
                SpriteMeshType.FullRect,
                new Vector4(10, 10, 10, 10)
            );
            return _rounded;
        }

        public static VerticalLayoutGroup Column(Transform parent, int padding = 0, int spacing = 12)
        {
            var g = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            g.padding = new RectOffset(padding, padding, padding, padding);
            g.spacing = spacing;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            return g;
        }

        public static RectTransform Row(Transform parent, int height = 0)
        {
            var r = Rect("Row", parent);
            var g = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = 10;
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            g.childAlignment = TextAnchor.MiddleCenter;
            if (height > 0)
                Size(r, height);
            return r;
        }

        public static LayoutElement Size(Transform t, float height, float width = -1)
        {
            var e = t.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
            e.minHeight = height;
            e.preferredHeight = height;
            if (width >= 0)
            {
                e.minWidth = width;
                e.preferredWidth = width;
                e.flexibleWidth = 0;
            }
            return e;
        }

        public Text Label(Transform parent, string text, int size = 18, Color? color = null, bool bold = false)
        {
            var r = Rect("Text", parent);
            var v = r.gameObject.AddComponent<Text>();
            v.font = Font;
            v.text = text ?? "";
            v.supportRichText = false;
            v.fontSize = Mathf.RoundToInt(size * TextScale);
            v.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            v.color = color ?? Ink;
            v.horizontalOverflow = HorizontalWrapMode.Wrap;
            v.verticalOverflow = VerticalWrapMode.Overflow;
            v.lineSpacing = 1.25f;
            v.raycastTarget = false;
            return v;
        }

        public Button Button(Transform parent, string text, Action action, bool primary = false)
        {
            var r = Rect("Button_" + text, parent);
            var image = r.gameObject.AddComponent<Image>();
            image.sprite = Rounded();
            image.type = UnityEngine.UI.Image.Type.Sliced;
            var col = primary ? Gold : new Color(.12f, .28f, .22f);
            image.color = col;
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.10f, 1.10f, 1.10f);
            colors.pressedColor = new Color(.70f, .70f, .70f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = .05f;
            colors.disabledColor = new Color(.3f, .3f, .3f, 1f);
            button.colors = colors;
            var group = Column(r, 12, 0);
            group.childAlignment = TextAnchor.MiddleCenter;
            var label = Label(r, text, 18, primary ? Pine : Ink, true);
            label.alignment = TextAnchor.MiddleCenter;
            var e = r.gameObject.AddComponent<LayoutElement>();
            e.minHeight = 52;
            e.flexibleWidth = 1;
            var outline = r.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(3, 3);
            outline.enabled = false;
            r.gameObject.AddComponent<NativePressScale>();
            r.gameObject.AddComponent<NativeFocusCue>().EnabledTextColor = primary ? Pine : Ink;
            button.onClick.AddListener(() => action?.Invoke());
            return button;
        }

        public Vector2 AnchorOf(Transform target)
        {
            if (target == null || Safe.rect.width <= 0 || Safe.rect.height <= 0)
                return new Vector2(.8f, .1f);
            var rect = target as RectTransform;
            var world = rect != null ? rect.TransformPoint(rect.rect.center) : target.position;
            var point = Safe.InverseTransformPoint(world);
            return new Vector2((point.x - Safe.rect.xMin) / Safe.rect.width, (point.y - Safe.rect.yMin) / Safe.rect.height);
        }

        public static UnityEngine.UI.Image ButtonIcon(Button button, Sprite sprite)
        {
            var label = button.GetComponentInChildren<Text>();
            var row = Row(button.transform);
            var group = row.GetComponent<HorizontalLayoutGroup>();
            group.spacing = 6;
            label.transform.SetParent(row, false);
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var icon = Rect("ItemIcon", row);
            icon.SetAsFirstSibling();
            Size(icon, 32, 32);
            var image = icon.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        public InputField Input(Transform parent, string placeholder, int limit)
        {
            var r = Rect("TextInput", parent);
            Size(r, Mathf.Max(52, 42 * TextScale));
            var background = Image(r, CardColor, true);
            background.raycastTarget = true;
            background.sprite = Rounded();
            background.type = UnityEngine.UI.Image.Type.Sliced;
            var field = r.gameObject.AddComponent<InputField>();
            field.targetGraphic = background;
            field.characterLimit = limit;
            var text = Label(r, "", 18);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(14, 6);
            text.rectTransform.offsetMax = new Vector2(-14, -6);
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            var hint = Label(r, placeholder, 18, Muted);
            Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(14, 6);
            hint.rectTransform.offsetMax = new Vector2(-14, -6);
            hint.alignment = TextAnchor.MiddleLeft;
            field.textComponent = text;
            field.placeholder = hint;
            field.caretColor = Gold;
            field.selectionColor = new Color(.5f, .65f, .3f, .6f);
            return field;
        }

        public RectTransform Card(Transform parent)
        {
            var r = Rect("Card", parent);
            var im = r.gameObject.AddComponent<Image>();
            im.color = CardColor;
            im.sprite = Rounded();
            im.type = UnityEngine.UI.Image.Type.Sliced;
            Column(r, 18);
            return r;
        }

        public RectTransform Page(string title, Action back, string primary, Action start)
        {
            Clear(Safe);
            float inset = Mathf.Max(16f, (Screen.safeArea.width / Density - 960f) * .5f);
            float footerInset = Mathf.Max(20f, (Screen.safeArea.width / Density - 520f) * .5f);
            float headerH = Mathf.Max(64, 52 * TextScale),
                footerH = primary == null ? 16 : Mathf.Max(88, 64 * TextScale);
            var header = Rect("Header", Safe);
            header.anchorMin = new Vector2(0, 1);
            header.anchorMax = Vector2.one;
            header.pivot = new Vector2(.5f, 1);
            header.sizeDelta = new Vector2(-inset * 2, headerH);
            header.anchoredPosition = new Vector2(0, 0);
            var row = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 12;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleLeft;
            if (back != null)
                Size(Button(header, "‹ 뒤로", back).transform, 52, 92);
            var name = Label(header, title, 22, Ink, true);
            name.alignment = TextAnchor.MiddleLeft;
            name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var viewport = Rect("ScrollViewport", Safe);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(inset, footerH);
            viewport.offsetMax = new Vector2(-inset, -headerH);
            var transparent = viewport.gameObject.AddComponent<Image>();
            transparent.color = new Color(0, 0, 0, .001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = Vector2.zero;
            Column(content, 4, 14).padding.bottom = 20;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            NativeScroll.Add(viewport, content, Safe, footerH, headerH);
            if (primary != null)
            {
                var footer = Rect("PrimaryAction", Safe);
                footer.anchorMin = Vector2.zero;
                footer.anchorMax = new Vector2(1, 0);
                footer.pivot = new Vector2(.5f, 0);
                footer.sizeDelta = new Vector2(-footerInset * 2, footerH - 24);
                footer.anchoredPosition = new Vector2(0, 12);
                var g = Column(footer, 0, 0);
                g.childAlignment = TextAnchor.MiddleCenter;
                var b = Button(footer, primary, start, true);
                var el = b.gameObject.GetComponent<LayoutElement>();
                el.preferredWidth = 600;
            }
            return content;
        }

        /// <summary>A button with a picture above its text; the whole card can be pressed.</summary>
        public Button PictureButton(Transform parent, Texture2D sheet, string text, float height, Action action, bool chosen)
        {
            var b = Button(parent, text, action, chosen);
            b.GetComponent<LayoutElement>().preferredWidth = 0;
            PortraitImage(b.transform, sheet, height);
            var picture = b.transform.Find("Portrait");
            if (picture != null)
                picture.SetAsFirstSibling();
            return b;
        }

        public void PortraitImage(Transform parent, Texture2D sheet, float height, int frames = 4)
        {
            if (sheet == null)
                return;
            var slot = Rect("Portrait", parent);
            Size(slot, height);
            var image = slot.gameObject.AddComponent<Image>();
            image.sprite = Sprite.Create(
                sheet,
                new UnityEngine.Rect(0, 0, sheet.width / (float)frames, sheet.height),
                new Vector2(.5f, .5f),
                100
            );
            image.preserveAspect = true;
            image.raycastTarget = false;
            slot.gameObject.AddComponent<NativeOwnedSprite>();
        }
    }

    public sealed class NativeOwnedSprite : MonoBehaviour
    {
        private void OnDestroy()
        {
            var image = GetComponent<Image>();
            if (image != null && image.sprite != null)
                Destroy(image.sprite);
        }
    }

    public sealed class NativeFocusCue : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public Color EnabledTextColor;

        // The frame helps people who move with keys; after a touch or click it would only look like a stuck selection.
        private static bool _keys;
        private bool _selected,
            _shown;
        private Text _text;
        private Button _button;
        private Outline _outline;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _outline = GetComponent<Outline>();
        }

        private void LateUpdate()
        {
            if (Input.GetMouseButtonDown(0) || Input.touchCount > 0)
                _keys = false;
            else if (
                Input.GetKeyDown(KeyCode.Tab)
                || Input.GetKeyDown(KeyCode.UpArrow)
                || Input.GetKeyDown(KeyCode.DownArrow)
                || Input.GetKeyDown(KeyCode.LeftArrow)
                || Input.GetKeyDown(KeyCode.RightArrow)
            )
                _keys = true;
            if (_text == null)
                _text = GetComponentInChildren<Text>();
            if (_text != null)
                _text.color = _button.IsInteractable() ? EnabledTextColor : NativeUiSurface.Ink;
            if (_shown != (_selected && _keys))
            {
                _shown = _selected && _keys;
                _outline.enabled = _shown;
            }
        }

        public void OnSelect(BaseEventData e)
        {
            _selected = true;
        }

        public void OnDeselect(BaseEventData e)
        {
            _selected = false;
        }
    }
}
#endif
