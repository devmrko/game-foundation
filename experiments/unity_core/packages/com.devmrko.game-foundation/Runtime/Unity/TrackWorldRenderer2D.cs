#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using GameFoundation.Core;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Reusable 2D track object pool & sync renderer for pickup boxes, polarity rings,
    /// water sources, boost/slow floor zones, and active traps.
    /// </summary>
    public sealed class TrackWorldRenderer2D
    {
        private readonly Transform _parent;
        private readonly Func<double, double, Vector3> _toWorld;
        private readonly Sprite _ringSprite;
        private readonly Sprite _signSprite=ProceduralSprites2D.CreateSolid(Color.white);
        private readonly Sprite _boxSprite;
        private readonly Sprite _waterSprite;
        private readonly Sprite _trapSprite;
        private readonly Sprite _boostPadSprite;
        private readonly Sprite _slowZoneSprite;

        private readonly Dictionary<string, GameObject> _boxVisuals = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, SpriteRenderer> _boxBadges = new Dictionary<string, SpriteRenderer>();
        private readonly Dictionary<string, GameObject> _boxColliders = new Dictionary<string, GameObject>();
        private readonly Dictionary<int, GameObject> _trapVisuals = new Dictionary<int, GameObject>();
        private readonly Dictionary<string, GameObject> _waterVisuals = new Dictionary<string, GameObject>();
        private readonly List<GameObject> _zoneVisuals = new List<GameObject>();

        public TrackWorldRenderer2D(
            Transform parent,
            Func<double, double, Vector3> toWorld,
            Sprite ringSprite,
            Sprite boxSprite,
            Sprite waterSprite,
            Sprite trapSprite,
            Sprite boostPadSprite,
            Sprite slowZoneSprite)
        {
            _parent = parent;
            _toWorld = toWorld;
            _ringSprite = ringSprite;
            _boxSprite = boxSprite;
            _waterSprite = waterSprite;
            _trapSprite = trapSprite;
            _boostPadSprite = boostPadSprite;
            _slowZoneSprite = slowZoneSprite;
        }

        public void Rebuild(
            IReadOnlyList<PickupTrackBox> boxes,
            IReadOnlyList<WaterSourceState> waters,
            IReadOnlyList<TrackZoneDef> zones)
        {
            Clear();

            for (int i = 0; i < boxes.Count; i++)
            {
                var tb = boxes[i];
                var anchor = new GameObject("PickupAnchor_" + tb.Id);
                anchor.transform.SetParent(_parent, false);
                anchor.transform.position = _toWorld(tb.X, tb.Y);
                var col = anchor.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(1.76f, 1.76f);
                _boxColliders[tb.Id] = anchor;

                var vis = new GameObject("PickupVisual_" + tb.Id);
                vis.transform.SetParent(_parent, false);
                vis.transform.position = anchor.transform.position;
                vis.transform.localScale = new Vector3(1.05f, 1.05f, 1f);
                var sr = vis.AddComponent<SpriteRenderer>();
                sr.sprite = _boxSprite;
                sr.sortingOrder = 6;
                _boxVisuals[tb.Id] = vis;

                var badge = new GameObject("PolarityRing");
                badge.transform.SetParent(vis.transform, false);
                badge.transform.localScale = new Vector3(1.38f, 1.38f, 1f);
                var badgeSr = badge.AddComponent<SpriteRenderer>();
                badgeSr.sprite = _ringSprite;
                badgeSr.sortingOrder = 7;
                // Shape repeats polarity information so recognition never relies on hue alone.
                var sign=new GameObject("PolaritySign");sign.transform.SetParent(badge.transform,false);
                sign.transform.localPosition=new Vector3(.45f,.45f,-.01f);
                var barSprite=_signSprite;
                for(int axis=0;axis<2;axis++) {
                    var bar=new GameObject(axis==0?"Horizontal":"Vertical");bar.transform.SetParent(sign.transform,false);
                    bar.transform.localScale=axis==0?new Vector3(.42f,.11f,1):new Vector3(.11f,.42f,1);
                    var renderer=bar.AddComponent<SpriteRenderer>();renderer.sprite=barSprite;renderer.sortingOrder=9;
                }
                badge.SetActive(false);
                _boxBadges[tb.Id] = badgeSr;
            }

            for (int i = 0; i < waters.Count; i++)
            {
                var w = waters[i];
                var wObj = new GameObject("Water_" + w.Id);
                wObj.transform.SetParent(_parent, false);
                wObj.transform.position = _toWorld(w.X, w.Y);
                wObj.transform.localScale = new Vector3(1.85f, 0.85f, 1f);
                var sr = wObj.AddComponent<SpriteRenderer>();
                sr.sprite = _waterSprite;
                sr.sortingOrder = 3;
                _waterVisuals[w.Id] = wObj;
            }

            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                var zObj = new GameObject("Zone_" + z.Id);
                zObj.transform.SetParent(_parent, false);
                zObj.transform.position = _toWorld(z.X, z.Y);
                zObj.transform.localScale = z.Kind == TrackZoneKind.BoostPad
                    ? new Vector3(1.15f, 1.45f, 1f)
                    : new Vector3(1.30f, 1.25f, 1f);
                var sr = zObj.AddComponent<SpriteRenderer>();
                sr.sprite = z.Kind == TrackZoneKind.BoostPad ? _boostPadSprite : _slowZoneSprite;
                sr.sortingOrder = 2;
                _zoneVisuals.Add(zObj);
            }
        }

        public void Sync(List<object> pickups, List<object> waters, List<object> traps, float animClock)
        {
            for (int i = 0; i < pickups.Count; i++)
            {
                var p = (Dictionary<string, object>)pickups[i];
                var id = (string)p["id"];
                if (!_boxVisuals.TryGetValue(id, out var vis)) continue;
                vis.SetActive(Convert.ToDouble(p["ready_in"]) <= 0.0);
                if (!vis.activeSelf) continue;

                var anchor = _boxColliders[id].transform.position;
                vis.transform.position = anchor + new Vector3(0f, Mathf.Sin(animClock * 3.2f + anchor.y) * 0.08f, 0f);
                if (_boxBadges.TryGetValue(id, out var badgeSr))
                {
                    if (p.TryGetValue("preview_polarity", out var pol))
                    {
                        badgeSr.gameObject.SetActive(true);
                        badgeSr.transform.Find("PolaritySign/Vertical").gameObject.SetActive(Equals(pol,"buff"));
                        badgeSr.color = Equals(pol, "buff") ? new Color(0.22f, 0.90f, 0.65f, 0.95f) : new Color(0.98f, 0.36f, 0.45f, 0.95f);
                    }
                    else badgeSr.gameObject.SetActive(false);
                }
            }

            for (int i = 0; i < waters.Count; i++)
            {
                var w = (Dictionary<string, object>)waters[i];
                if (_waterVisuals.TryGetValue((string)w["id"], out var wObj)) wObj.SetActive((bool)w["available"]);
            }

            var activeIds = new HashSet<int>();
            for (int i = 0; i < traps.Count; i++)
            {
                var t = (Dictionary<string, object>)traps[i];
                int tid = Convert.ToInt32(t["id"]);
                activeIds.Add(tid);
                if (!_trapVisuals.TryGetValue(tid, out var tObj))
                {
                    tObj = new GameObject("Trap_" + tid);
                    tObj.transform.SetParent(_parent, false);
                    tObj.AddComponent<SpriteRenderer>().sortingOrder = 5;
                    var mark=new GameObject("ItemMark");mark.transform.SetParent(tObj.transform,false);mark.transform.localScale=Vector3.one*.55f;
                    mark.AddComponent<SpriteRenderer>().sortingOrder=6;
                    _trapVisuals[tid] = tObj;
                }
                tObj.transform.position = _toWorld(Convert.ToDouble(t["x"]), Convert.ToDouble(t["y"]));
                var tSr = tObj.GetComponent<SpriteRenderer>();
                bool isWater = Equals(t["item"], "water");
                bool isLanding = (bool)t["landing"] && Convert.ToDouble(t["armed"]) > 0.0;
                tSr.sprite = isWater ? _waterSprite : (isLanding ? _ringSprite : ServantsItemArt.Get(t["item"]?.ToString()));
                var itemMark=tObj.transform.Find("ItemMark");itemMark.gameObject.SetActive(isLanding);
                itemMark.GetComponent<SpriteRenderer>().sprite=ServantsItemArt.Get(t["item"]?.ToString());
                tSr.color = isWater ? new Color(0.32f, 0.72f, 0.92f, 0.9f) : (isLanding ? new Color(1f, 0.30f, 0.38f, 0.95f) : Color.white);
                tObj.transform.localScale = isWater ? new Vector3(1.6f, 0.75f, 1f) : (isLanding ? new Vector3(1.5f, 1.5f, 1f) : Vector3.one);
            }

            var toRemove = new List<int>();
            foreach (var kv in _trapVisuals) if (!activeIds.Contains(kv.Key)) { UnityEngine.Object.Destroy(kv.Value); toRemove.Add(kv.Key); }
            for (int i = 0; i < toRemove.Count; i++) _trapVisuals.Remove(toRemove[i]);
        }

        public void Clear()
        {
            foreach (var go in _boxVisuals.Values) UnityEngine.Object.Destroy(go);
            foreach (var go in _boxColliders.Values) UnityEngine.Object.Destroy(go);
            foreach (var go in _trapVisuals.Values) UnityEngine.Object.Destroy(go);
            foreach (var go in _waterVisuals.Values) UnityEngine.Object.Destroy(go);
            for (int i = 0; i < _zoneVisuals.Count; i++) UnityEngine.Object.Destroy(_zoneVisuals[i]);
            _boxVisuals.Clear();
            _boxBadges.Clear();
            _boxColliders.Clear();
            _trapVisuals.Clear();
            _waterVisuals.Clear();
            _zoneVisuals.Clear();
        }
    }
}
#endif
