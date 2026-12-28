#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Reusable two-layer vertical scrolling backdrop with SmoothStep crossfade
    /// and ping-pong tile mirroring to eliminate horizontal seams.
    /// </summary>
    public sealed class ScrollingBackdrop2D
    {
        private readonly Dictionary<string, Sprite> _slices = new Dictionary<string, Sprite>();
        private readonly List<SpriteRenderer> _prevTiles = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _currTiles = new List<SpriteRenderer>();
        private readonly Sprite _fallbackSprite;
        private readonly GameObject _root;

        public void SetVisible(bool yes) => _root.SetActive(yes);

        public ScrollingBackdrop2D(Transform parent, Sprite fallbackSprite, int tileCount = 4)
        {
            _fallbackSprite = fallbackSprite;
            var root = new GameObject("ScrollingBackdrop").transform;
            root.SetParent(parent, false);
            _root = root.gameObject;
            for (int i = 0; i < tileCount; i++)
            {
                _prevTiles.Add(CreateTile("BackdropPrev_" + i, root, -22));
                _currTiles.Add(CreateTile("BackdropCurr_" + i, root, -20));
            }
        }

        public void RegisterRegion(Texture2D atlas, string id, float topYNorm, float heightNorm)
        {
            if (atlas == null) return;
            float bottomYNorm = Mathf.Clamp01(1f - (topYNorm + heightNorm));
            int py = Mathf.RoundToInt(bottomYNorm * atlas.height);
            int ph = Mathf.Max(16, Mathf.RoundToInt(heightNorm * atlas.height));
            if (py + ph > atlas.height) ph = atlas.height - py;
            _slices[id] = Sprite.Create(atlas, new Rect(0, py, atlas.width, ph), new Vector2(0.5f, 0.5f), 100f);
        }

        public void UpdateScroll(string prevId, string currId, float blend, float camY, float targetWidth)
        {
            bool hasCurr = _slices.TryGetValue(currId, out var currSprite);
            bool hasPrev = _slices.TryGetValue(prevId, out var prevSprite);

            if (!hasCurr)
            {
                for (int i = 0; i < _currTiles.Count; i++)
                {
                    _prevTiles[i].gameObject.SetActive(false);
                    _currTiles[i].gameObject.SetActive(true);
                    _currTiles[i].sprite = _fallbackSprite;
                    _currTiles[i].color = new Color(0.86f, 0.82f, 0.68f);
                    _currTiles[i].transform.localScale = new Vector3(targetWidth, 20f, 1f);
                    _currTiles[i].transform.position = new Vector3(0f, camY, 2f);
                }
                return;
            }

            ApplyLayer(_currTiles, currSprite, camY, targetWidth, blend, zPos: 2f, visible: true);
            ApplyLayer(_prevTiles, hasPrev ? prevSprite : currSprite, camY, targetWidth, 1f, zPos: 2.2f, visible: blend < 0.999f);
        }

        private static SpriteRenderer CreateTile(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private static void ApplyLayer(
            List<SpriteRenderer> tiles, Sprite sprite, float camY, float targetWidth, float alpha, float zPos, bool visible)
        {
            if (!visible || sprite == null)
            {
                for (int i = 0; i < tiles.Count; i++) tiles[i].gameObject.SetActive(false);
                return;
            }
            float scale = targetWidth / sprite.bounds.size.x;
            float tileHeight = sprite.bounds.size.y * scale;
            int baseIndex = Mathf.FloorToInt(camY / tileHeight) - 1;
            for (int i = 0; i < tiles.Count; i++)
            {
                int tileIndex = baseIndex + i;
                var sr = tiles[i];
                sr.gameObject.SetActive(true);
                sr.sprite = sprite;
                sr.color = new Color(1f, 1f, 1f, alpha);
                float sy = (tileIndex & 1) == 0 ? scale : -scale;
                sr.transform.localScale = new Vector3(scale, sy, 1f);
                sr.transform.position = new Vector3(0f, tileIndex * tileHeight, zPos);
            }
        }
    }
}
#endif
