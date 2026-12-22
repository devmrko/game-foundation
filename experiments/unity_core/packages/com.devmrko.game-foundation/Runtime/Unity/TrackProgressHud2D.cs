#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Reusable vertical track minimap, off-screen rival indicator, and slipstream charge meter
    /// rendered in 1280x720 virtual coordinates.
    /// </summary>
    public sealed class TrackProgressHud2D
    {
        private const float VirtualWidth = 1280f;
        private const float VirtualHeight = 720f;

        private readonly Font _font;
        private Texture2D _barBgTex;
        private Texture2D _whiteTex;
        private GUIStyle _labelStyle;
        private GUIStyle _arrowStyle;

        public TrackProgressHud2D(Font font)
        {
            _font = font;
        }

        public void Draw(
            Dictionary<string, object> state,
            Camera cam,
            Vector3 playerWorldPos,
            Vector3 botWorldPos)
        {
            EnsureResources();

            var racers = (Dictionary<string, object>)state["racers"];
            var me = (Dictionary<string, object>)racers["black"];
            var bot = (Dictionary<string, object>)racers["white"];
            double totalLen = Math.Max(1.0, Convert.ToDouble(state["length"]));
            double myX = Convert.ToDouble(me["x"]);
            double botX = Convert.ToDouble(bot["x"]);

            DrawMinimapBar(state, totalLen, myX, botX);
            if (cam != null)
            {
                DrawOffScreenRivalArrow(cam, myX, botX, botWorldPos);
                DrawSlipstreamGauge(cam, me, playerWorldPos);
            }
        }

        private void DrawMinimapBar(Dictionary<string, object> state, double totalLen, double myX, double botX)
        {
            const float x = VirtualWidth - 62f;
            const float topY = 148f;
            const float height = 390f;
            const float width = 20f;

            GUI.DrawTexture(new Rect(x - 10f, topY - 26f, width + 20f, height + 50f), _barBgTex);
            GUI.Label(new Rect(x - 24f, topY - 24f, 68f, 20f), "결승", _labelStyle);

            if (state.TryGetValue("seasons", out var sObj) && sObj is List<object> seasons)
            {
                for (int i = 0; i < seasons.Count; i++)
                {
                    var seg = (Dictionary<string, object>)seasons[i];
                    float f0 = Mathf.Clamp01((float)(Convert.ToDouble(seg["from"]) / totalLen));
                    float f1 = Mathf.Clamp01((float)(Convert.ToDouble(seg["to"]) / totalLen));
                    float segBottom = topY + height * (1f - f0);
                    float segTop = topY + height * (1f - f1);
                    DrawColoredRect(new Rect(x, segTop, width, Mathf.Max(2f, segBottom - segTop)), SeasonMiniColor((string)seg["id"]));
                }
            }
            else
            {
                DrawColoredRect(new Rect(x, topY, width, height), new Color(0.28f, 0.34f, 0.42f, 0.85f));
            }

            // Finish band
            DrawColoredRect(new Rect(x - 2f, topY - 2f, width + 4f, 5f), new Color(1f, 0.94f, 0.72f, 1f));

            // Rival blip (coral)
            float botFrac = Mathf.Clamp01((float)(botX / totalLen));
            float botY = topY + height * (1f - botFrac);
            DrawColoredRect(new Rect(x - 5f, botY - 5f, width + 10f, 10f), new Color(0.98f, 0.36f, 0.44f, 0.95f));

            // Player blip (gold with bright border)
            float myFrac = Mathf.Clamp01((float)(myX / totalLen));
            float myY = topY + height * (1f - myFrac);
            DrawColoredRect(new Rect(x - 7f, myY - 7f, width + 14f, 14f), new Color(1f, 0.98f, 0.88f, 1f));
            DrawColoredRect(new Rect(x - 5f, myY - 5f, width + 10f, 10f), new Color(0.98f, 0.78f, 0.22f, 1f));

            int gapMeters = Mathf.RoundToInt((float)((botX - myX) * 0.1));
            string gapText = gapMeters == 0 ? "동일" : (gapMeters > 0 ? $"+{gapMeters}m" : $"{gapMeters}m");
            GUI.Label(new Rect(x - 26f, topY + height + 4f, 72f, 20f), gapText, _labelStyle);
        }

        private void DrawOffScreenRivalArrow(Camera cam, double myX, double botX, Vector3 botWorldPos)
        {
            var vp = cam.WorldToViewportPoint(botWorldPos);
            if (vp.y >= 0.04f && vp.y <= 0.96f) return;

            float vx = Mathf.Clamp(vp.x * VirtualWidth, 240f, VirtualWidth - 280f);
            bool ahead = botX >= myX;
            float vy = ahead ? 22f : VirtualHeight - 178f;
            int distM = Mathf.Max(1, Mathf.RoundToInt((float)(Math.Abs(botX - myX) * 0.1)));
            string text = ahead ? $"▲ 상대 +{distM}m" : $"▼ 상대 -{distM}m";

            DrawColoredRect(new Rect(vx - 72f, vy, 144f, 30f), new Color(0.86f, 0.22f, 0.32f, 0.92f));
            GUI.Label(new Rect(vx - 72f, vy, 144f, 30f), text, _arrowStyle);
        }

        private void DrawSlipstreamGauge(Camera cam, Dictionary<string, object> me, Vector3 playerWorldPos)
        {
            double charge = me.TryGetValue("slipstream_charge", out var cObj) ? Convert.ToDouble(cObj) : 0.0;
            double active = me.TryGetValue("slipstream_active", out var aObj) ? Convert.ToDouble(aObj) : 0.0;
            if (charge <= 0.05 && active <= 0.0) return;

            var sp = cam.WorldToScreenPoint(playerWorldPos + new Vector3(0f, -0.85f, 0f));
            if (sp.z < 0f) return;
            float vx = (sp.x / Screen.width) * VirtualWidth;
            float vy = ((Screen.height - sp.y) / Screen.height) * VirtualHeight;

            float fill = active > 0.0 ? 1f : Mathf.Clamp01((float)charge);
            DrawColoredRect(new Rect(vx - 54f, vy, 108f, 10f), new Color(0.08f, 0.12f, 0.18f, 0.85f));
            Color barColor = active > 0.0 ? new Color(0.32f, 0.96f, 0.98f, 1f) : new Color(0.42f, 0.82f, 1f, 0.95f);
            DrawColoredRect(new Rect(vx - 52f, vy + 2f, 104f * fill, 6f), barColor);
            GUI.Label(new Rect(vx - 70f, vy + 11f, 140f, 18f), active > 0.0 ? "슬립스트림!" : "슬립스트림 충전", _labelStyle);
        }

        private void DrawColoredRect(Rect rect, Color color)
        {
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }

        private static Color SeasonMiniColor(string id)
        {
            switch (id)
            {
                case "summer": return new Color(0.86f, 0.58f, 0.24f, 0.9f);
                case "autumn": return new Color(0.76f, 0.36f, 0.20f, 0.9f);
                case "winter": return new Color(0.52f, 0.80f, 0.92f, 0.9f);
                case "finish": return new Color(0.95f, 0.82f, 0.34f, 0.92f);
                default: return new Color(0.42f, 0.74f, 0.40f, 0.9f);
            }
        }

        private void EnsureResources()
        {
            if (_whiteTex != null) return;
            _whiteTex = ProceduralSprites2D.CreateFlatTexture(Color.white);
            _barBgTex = ProceduralSprites2D.CreateFlatTexture(new Color(0.07f, 0.09f, 0.14f, 0.82f));
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                font = _font,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _labelStyle.normal.textColor = new Color(0.94f, 0.96f, 1f);

            _arrowStyle = new GUIStyle(_labelStyle) { fontSize = 14 };
            _arrowStyle.normal.textColor = Color.white;
        }
    }
}
#endif
