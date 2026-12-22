#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Reusable sprite/texture factory for 2D starter components (shadows, rings, trails, icons).
    /// </summary>
    public static class ProceduralSprites2D
    {
        public static Texture2D CreateFlatTexture(Color color)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        public static Sprite CreateSolid(Color color)
        {
            return Sprite.Create(CreateFlatTexture(color), new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        public static Sprite CreateDisc(int size, bool filled)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.46f;
            float inner = r * 0.76f;
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    bool inside = filled ? (d <= r) : (d <= r && d >= inner);
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public static Sprite CreateStreak()
        {
            const int w = 48;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            int[] cols = { 8, 17, 24, 31, 40 };
            for (int y = 0; y < h; y++)
            {
                float alpha = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    bool onLine = false;
                    for (int c = 0; c < cols.Length; c++)
                    {
                        if (Mathf.Abs(x - cols[c]) <= 1) { onLine = true; break; }
                    }
                    tex.SetPixel(x, y, onLine ? new Color(1f, 1f, 1f, alpha * alpha) : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), h);
        }

        public static Sprite CreateTreasureBox()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var bg = new Color(0.16f, 0.12f, 0.25f, 0.85f);
            var wood = new Color(0.68f, 0.42f, 0.16f, 1f);
            var gold = new Color(0.99f, 0.84f, 0.40f, 1f);
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d > 30f) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d > 27.5f) { tex.SetPixel(x, y, gold); continue; }
                    if (x >= 16 && x <= 48 && y >= 18 && y <= 46)
                    {
                        bool border = x <= 19 || x >= 45 || y <= 21 || y >= 43 || (y >= 31 && y <= 34);
                        bool clasp = x >= 29 && x <= 35 && y >= 28 && y <= 37;
                        tex.SetPixel(x, y, (border || clasp) ? gold : wood);
                    }
                    else tex.SetPixel(x, y, bg);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }

        public static Sprite CreateWaterPuddle()
        {
            const int w = 64;
            const int h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var outer = new Color(0.24f, 0.62f, 0.78f, 0.92f);
            var inner = new Color(0.56f, 0.87f, 0.94f, 0.95f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - w * 0.5f) / (w * 0.46f);
                    float ny = (y - h * 0.5f) / (h * 0.44f);
                    float d = nx * nx + ny * ny;
                    if (d > 1f) tex.SetPixel(x, y, Color.clear);
                    else if (d < 0.55f && y > h * 0.42f) tex.SetPixel(x, y, inner);
                    else tex.SetPixel(x, y, outer);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);
        }

        public static Sprite CreateTrap()
        {
            const int s = 48;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var rim = new Color(0.95f, 0.32f, 0.48f, 0.95f);
            var core = new Color(0.45f, 0.14f, 0.34f, 0.95f);
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d > 21f) tex.SetPixel(x, y, Color.clear);
                    else if (d > 16f || Mathf.Abs(x - y) <= 2 || Mathf.Abs(x + y - (s - 1)) <= 2) tex.SetPixel(x, y, rim);
                    else tex.SetPixel(x, y, core);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }

        public static Sprite CreateChecker(int cols, int rows)
        {
            const int cell = 8;
            var tex = new Texture2D(cols * cell, rows * cell, TextureFormat.RGBA32, false);
            var light = new Color(1f, 0.96f, 0.85f, 1f);
            var dark = new Color(0.16f, 0.29f, 0.24f, 1f);
            for (int y = 0; y < rows * cell; y++)
            {
                for (int x = 0; x < cols * cell; x++)
                {
                    bool even = ((x / cell) + (y / cell)) % 2 == 0;
                    tex.SetPixel(x, y, even ? light : dark);
                }
            }
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, cols * cell, rows * cell), new Vector2(0.5f, 0.5f), rows * cell);
        }

        public static Sprite CreateBoostPad()
        {
            const int w = 48;
            const int h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var bg = new Color(0.10f, 0.24f, 0.34f, 0.88f);
            var border = new Color(0.32f, 0.94f, 0.98f, 0.96f);
            var chevron = new Color(1f, 0.88f, 0.32f, 1f);
            float cx = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3)
                    {
                        tex.SetPixel(x, y, border);
                        continue;
                    }
                    float dx = Mathf.Abs(x - cx);
                    bool isArrow = false;
                    for (int k = 0; k < 3; k++)
                    {
                        float peakY = 20f + k * 19f;
                        float bandY = peakY - dx * 0.65f;
                        if (Mathf.Abs(y - bandY) <= 3.2f && dx <= 16f) { isArrow = true; break; }
                    }
                    tex.SetPixel(x, y, isArrow ? chevron : bg);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }

        public static Sprite CreateSlowZone()
        {
            const int w = 56;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var outer = new Color(0.38f, 0.24f, 0.16f, 0.88f);
            var inner = new Color(0.24f, 0.14f, 0.10f, 0.94f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - w * 0.5f) / (w * 0.44f);
                    float ny = (y - h * 0.5f) / (h * 0.44f);
                    float wobble = Mathf.Sin(x * 0.28f) * 0.10f + Mathf.Cos(y * 0.25f) * 0.10f;
                    float d = nx * nx + ny * ny + wobble;
                    if (d > 1f) tex.SetPixel(x, y, Color.clear);
                    else if (d < 0.52f) tex.SetPixel(x, y, inner);
                    else tex.SetPixel(x, y, outer);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }
    }
}
#endif
