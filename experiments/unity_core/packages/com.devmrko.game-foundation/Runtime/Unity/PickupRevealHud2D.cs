#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Unity
{
    // Presentation input only. No random choice, pickup authority, pause or input capture.
    public sealed class PickupRevealHud2D
    {
        private readonly NativeUiSurface _ui;
        private readonly RectTransform _card,
            _iconRect;
        private readonly Image _icon,
            _progress;
        private readonly Text _heading,
            _name,
            _caption;
        private readonly CanvasGroup _group;
        private readonly Sprite _box;
        private int _phase;
        private float _age,
            _openingSeconds,
            _pulse;
        public float InventoryPulse => Mathf.Clamp01(_pulse / .85f);

        public PickupRevealHud2D(Font font, Sprite box)
        {
            _box = box;
            _ui = new NativeUiSurface("PickupRevealCanvas", font, false, 120);
            _card = NativeUiSurface.Rect("PickupCard", _ui.Safe);
            _card.anchorMin = _card.anchorMax = new Vector2(.5f, .74f);
            _card.sizeDelta = new Vector2(224, 96);
            var panel = NativeUiSurface.Image(_card, NativeUiSurface.Pine);
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = NativeUiSurface.Gold;
            outline.effectDistance = new Vector2(2, 2);
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _iconRect = NativeUiSurface.Rect("ItemIcon", _card);
            _iconRect.anchorMin = _iconRect.anchorMax = new Vector2(0, .5f);
            _iconRect.anchoredPosition = new Vector2(44, 0);
            _iconRect.sizeDelta = new Vector2(62, 62);
            _icon = _iconRect.gameObject.AddComponent<Image>();
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
            var labels = NativeUiSurface.Rect("ItemDescription", _card);
            labels.anchorMin = new Vector2(.37f, 0);
            labels.anchorMax = Vector2.one;
            labels.offsetMin = new Vector2(4, 8);
            labels.offsetMax = new Vector2(-8, -8);
            NativeUiSurface.Column(labels, 0, 1);
            _heading = _ui.Label(labels, "", 13, NativeUiSurface.Gold);
            _name = _ui.Label(labels, "", 19, NativeUiSurface.Ink, true);
            _caption = _ui.Label(labels, "", 12, NativeUiSurface.Muted);
            var bar = NativeUiSurface.Rect("OpeningProgress", _card);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(1, 0);
            bar.pivot = new Vector2(.5f, 0);
            bar.sizeDelta = new Vector2(0, 4);
            _progress = bar.gameObject.AddComponent<Image>();
            _progress.color = NativeUiSurface.Gold;
            _progress.raycastTarget = false;
            Reset();
        }

        public void BeginOpening(float seconds)
        {
            _phase = 1;
            _age = 0;
            _openingSeconds = Mathf.Max(.05f, seconds);
            _icon.sprite = _box;
            _heading.color = NativeUiSurface.Gold;
            _heading.text = "상자 획득";
            _name.text = "개봉 중…";
            _caption.text = "";
        }

        public void Reveal(string name, Sprite sprite, string category, Color color)
        {
            _phase = 2;
            _age = 0;
            _pulse = .85f;
            _icon.sprite = sprite;
            _heading.text = category;
            _heading.color = color;
            _name.text = name;
            _caption.text = "아이템 버튼으로 사용";
        }

        public void Consume()
        {
            Reset();
        }

        public void Reset()
        {
            _phase = 0;
            _age = 0;
            _pulse = 0;
            _ui.Visible(false);
        }

        public void Tick(float dt)
        {
            if (_phase != 0)
                _age += dt;
            _pulse = Mathf.Max(0, _pulse - dt);
            if (_phase == 2 && _age >= 1.0f)
                _phase = 0;
        }

        public void Draw(bool visible, Vector2 inventoryAnchor, bool reducedMotion)
        {
            _ui.Visible(visible && _phase != 0);
            if (!visible || _phase == 0)
                return;
            float scale = Mathf.Min(NativeUiSurface.TextScale, Mathf.Max(.7f, (_ui.Safe.rect.width - 24) / 224f));
            _card.sizeDelta = new Vector2(224, 96) * scale;
            _iconRect.sizeDelta = new Vector2(62, 62) * scale;
            _iconRect.anchoredPosition = new Vector2(44, 0) * scale;
            _heading.fontSize = Mathf.RoundToInt(13 * scale);
            _name.fontSize = Mathf.RoundToInt(19 * scale);
            _caption.fontSize = Mathf.RoundToInt(12 * scale);
            float travel = _phase == 2 ? Mathf.Clamp01((_age - .70f) / .30f) : 0;
            float eased = travel * travel * (3 - 2 * travel);
            _card.anchoredPosition = reducedMotion
                ? Vector2.zero
                : Vector2.Scale(inventoryAnchor - _card.anchorMin, _ui.Safe.rect.size) * eased;
            _card.localScale = Vector3.one * (reducedMotion ? 1 : Mathf.Lerp(1, .32f, eased));
            _group.alpha = 1 - travel;
            _iconRect.localRotation = Quaternion.Euler(0, 0, !reducedMotion && _phase == 1 ? Mathf.Sin(_age * 26) * 6 : 0);
            _iconRect.localScale =
                Vector3.one * (_phase == 2 && !reducedMotion ? Mathf.Lerp(1.22f, 1, Mathf.Clamp01(_age / .18f)) : 1);
            _progress.gameObject.SetActive(_phase == 1);
            ((RectTransform)_progress.transform).anchorMax = new Vector2(Mathf.Clamp01(_age / _openingSeconds) * .97f, 0);
        }
    }
}
#endif
