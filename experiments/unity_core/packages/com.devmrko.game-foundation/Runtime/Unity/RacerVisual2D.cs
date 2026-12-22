#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Single-racer 2D presentation component composing DeformableCharacterMesh2D, shadow, shield, aura, and speed trails.
    /// </summary>
    public sealed class RacerVisual2D
    {
        public GameObject Root { get; }
        private readonly DeformableCharacterMesh2D _bodyMesh;
        private readonly GameObject _shieldObj;
        private readonly GameObject _auraObj;
        private readonly SpriteRenderer _auraSr;
        private readonly GameObject _trailObj;
        private readonly SpriteRenderer _trailSr;
        private readonly bool _isPlayer;

        public RacerVisual2D(
            string name,
            Transform parent,
            bool isPlayer,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite streakSprite)
        {
            _isPlayer = isPlayer;
            Root = new GameObject(name);
            Root.transform.SetParent(parent, false);

            var shadow = CreateChild("Shadow", Root.transform, new Vector3(0f, -0.05f, 0f), new Vector3(1.15f, 0.34f, 1f), circleSprite, new Color(0f, 0f, 0f, 0.28f), 1);
            _bodyMesh = new DeformableCharacterMesh2D("DeformableBody", Root.transform, sortingOrder: isPlayer ? 12 : 10);

            _trailObj = CreateChild("SpeedTrail", Root.transform, new Vector3(0f, -0.85f, 0f), new Vector3(1.35f, 1.9f, 1f), streakSprite, Color.white, 8, out _trailSr);
            _trailObj.SetActive(false);

            _auraObj = CreateChild("AbilityAura", Root.transform, new Vector3(0f, 0.95f, 0f), new Vector3(2.3f, 2.3f, 1f), ringSprite, Color.white, 13, out _auraSr);
            _auraObj.SetActive(false);

            _shieldObj = CreateChild("ShieldAura", Root.transform, new Vector3(0f, 0.95f, 0f), new Vector3(2.6f, 2.6f, 1f), ringSprite, new Color(0.45f, 0.96f, 0.84f, 0.85f), 14);
            _shieldObj.SetActive(false);

            if (isPlayer)
            {
                CreateChild("PlayerMarker", Root.transform, new Vector3(0f, -0.45f, 0f), new Vector3(0.42f, 0.28f, 1f), circleSprite, new Color(0.98f, 0.78f, 0.28f, 0.95f), 15);
            }
            _ = shadow;
        }

        public void Sync(
            Dictionary<string, object> racerState,
            Vector3 worldPos,
            Dictionary<string, Texture2D> sheets,
            string seasonId,
            float animClock,
            float deltaTime)
        {
            Root.transform.position = worldPos;
            var kind = (string)racerState["kind"];
            var vx = (float)Convert.ToDouble(racerState["vx"]);
            var active = Convert.ToDouble(racerState["active"]) > 0.0;
            var water = (bool)racerState["water"];
            var invuln = racerState.TryGetValue("invuln", out var invObj) ? Convert.ToDouble(invObj) : 0.0;
            var slipActive = racerState.TryGetValue("slipstream_active", out var saObj) && Convert.ToDouble(saObj) > 0.0;
            var drafting = racerState.TryGetValue("drafting", out var dObj) && (bool)dObj;
            var effects = (List<object>)racerState["effects"];

            if (sheets.TryGetValue(kind, out var tex))
            {
                _bodyMesh.SetSheet(tex, frames: 4, bodyHeight: 2.35f);
            }

            float targetScale = 1f, targetLegs = 1f, targetArms = 1f, targetBelly = 1f;
            Color tint = Color.white;
            bool hasShield = false, hasBoost = false, hasWaterDebuff = false;

            if (kind == "stretch" && active) { targetLegs = 2.0f; targetArms = 1.55f; }
            if (kind == "stout" && water) { targetBelly = 1.7f; targetScale *= 1.18f; }
            if (kind == "stout" && active) { targetScale *= 1.08f; tint *= new Color(0.84f, 0.96f, 1f); }
            if (kind == "frost" && seasonId == "summer")
            {
                Root.transform.position += new Vector3(Mathf.Sin(animClock * 35f) * 0.045f, 0f, 0f);
            }

            for (int i = 0; i < effects.Count; i++)
            {
                var eff = (Dictionary<string, object>)effects[i];
                var id = (string)eff["id"];
                if (id == "shrink") { targetScale *= 0.44f; tint *= new Color(0.96f, 0.72f, 0.88f); }
                else if (id == "boost" || id == "pad_boost") { targetScale *= 1.12f; tint *= new Color(1f, 0.93f, 0.65f); hasBoost = true; }
                else if (id == "sleep") tint *= new Color(0.74f, 0.66f, 0.95f);
                else if (id == "water") { tint *= new Color(0.60f, 0.84f, 0.98f); hasWaterDebuff = true; }
                else if (id == "mud_slow") tint *= new Color(0.76f, 0.62f, 0.50f);
                else if (id == "shield") hasShield = true;
            }

            if (invuln > 0.0)
            {
                float blink = Mathf.Repeat(animClock * 16f, 1f) < 0.5f ? 0.42f : 1f;
                tint = new Color(tint.r, tint.g, tint.b, blink);
            }

            _bodyMesh.UpdateMesh(vx, deltaTime, targetScale, targetLegs, targetArms, targetBelly, tint);
            UpdateShield(hasShield, animClock);
            UpdateAura(kind, active, hasWaterDebuff, animClock);
            UpdateTrail(kind, active, hasBoost, slipActive || drafting, animClock);
        }

        // Presentation only: keep each racer's authoritative root and shadow in place.
        public void SetFinishPose(bool finished, bool won, bool draw, float seconds)
        {
            var body = _bodyMesh.GameObject.transform;
            var t = finished ? Mathf.Clamp01(seconds * 4f) : 0f;
            body.localPosition = won && finished
                ? new Vector3(0f, Mathf.Abs(Mathf.Sin(seconds * 8f)) * 0.45f, 0f)
                : Vector3.zero;
            body.localScale = finished && !won && !draw
                ? new Vector3(1f + 0.05f * t, 1f - 0.28f * t, 1f)
                : Vector3.one;
            if (finished) { _trailObj.SetActive(false); _auraObj.SetActive(false); }
        }

        private void UpdateShield(bool hasShield, float animClock)
        {
            _shieldObj.SetActive(hasShield);
            if (!hasShield) return;
            float pulse = 2.5f + Mathf.Sin(animClock * 5f) * 0.16f;
            _shieldObj.transform.localScale = new Vector3(pulse, pulse, 1f);
        }

        private void UpdateAura(string kind, bool active, bool hasWaterDebuff, float animClock)
        {
            if (kind == "frost" && active)
            {
                _auraObj.SetActive(true);
                float s = 2.3f + Mathf.Sin(animClock * 8f) * 0.14f;
                _auraObj.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                _auraObj.transform.localScale = new Vector3(s, s, 1f);
                _auraSr.color = new Color(0.68f, 0.92f, 1f, 0.82f);
            }
            else if (kind == "listener" && _isPlayer)
            {
                _auraObj.SetActive(true);
                float s = 2.55f + Mathf.Sin(animClock * 4f) * 0.12f;
                _auraObj.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                _auraObj.transform.localScale = new Vector3(s, s, 1f);
                _auraSr.color = new Color(0.62f, 0.46f, 0.86f, 0.45f);
            }
            else if (hasWaterDebuff)
            {
                _auraObj.SetActive(true);
                float s = 1.5f + Mathf.Repeat(animClock * 2.2f, 1f);
                _auraObj.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                _auraObj.transform.localScale = new Vector3(s, s * 0.45f, 1f);
                _auraSr.color = new Color(0.35f, 0.78f, 1f, 0.65f);
            }
            else
            {
                _auraObj.SetActive(false);
            }
        }

        private void UpdateTrail(string kind, bool active, bool hasBoost, bool hasSlipstream, float animClock)
        {
            if (kind == "stout" && active)
            {
                _trailObj.SetActive(true);
                _trailSr.color = new Color(0.32f, 0.82f, 1f, 0.88f);
                _trailObj.transform.localScale = new Vector3(1.5f, 2.2f + Mathf.Sin(animClock * 28f) * 0.35f, 1f);
            }
            else if (hasBoost)
            {
                _trailObj.SetActive(true);
                _trailSr.color = new Color(1f, 0.86f, 0.38f, 0.85f);
                _trailObj.transform.localScale = new Vector3(1.4f, 2.1f + Mathf.Sin(animClock * 24f) * 0.30f, 1f);
            }
            else if (hasSlipstream)
            {
                _trailObj.SetActive(true);
                _trailSr.color = new Color(0.45f, 0.95f, 1f, 0.72f);
                _trailObj.transform.localScale = new Vector3(1.3f, 2.0f + Mathf.Sin(animClock * 26f) * 0.28f, 1f);
            }
            else if (kind == "stretch" && active)
            {
                _trailObj.SetActive(true);
                _trailSr.color = new Color(0.28f, 0.88f, 0.84f, 0.68f);
                _trailObj.transform.localScale = new Vector3(1.25f, 1.9f + Mathf.Sin(animClock * 22f) * 0.25f, 1f);
            }
            else
            {
                _trailObj.SetActive(false);
            }
        }

        private static GameObject CreateChild(string name, Transform parent, Vector3 pos, Vector3 scale, Sprite sprite, Color color, int sortingOrder)
        {
            return CreateChild(name, parent, pos, scale, sprite, color, sortingOrder, out _);
        }

        private static GameObject CreateChild(string name, Transform parent, Vector3 pos, Vector3 scale, Sprite sprite, Color color, int sortingOrder, out SpriteRenderer sr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return go;
        }
    }
}
#endif
