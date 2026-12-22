#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Foot-anchored 10x16 2D deformable sprite mesh mirroring Godot's GFDeformableCharacter2D:
    /// stretches legs (raising torso/head without distorting face), expands belly locally,
    /// extends arms, and smoothly interpolates between target deformations.
    /// </summary>
    public sealed class DeformableCharacterMesh2D
    {
        private const int Cols = 10;
        private const int Rows = 16;
        private const float Split = 0.49f;
        private const float FootAnchor = 0.94f;

        private readonly Mesh _mesh;
        private readonly MeshFilter _filter;
        private readonly MeshRenderer _renderer;
        private readonly Material _material;
        private readonly Vector3[] _vertices = new Vector3[(Cols + 1) * (Rows + 1)];
        private readonly Vector2[] _uvs = new Vector2[(Cols + 1) * (Rows + 1)];
        private readonly Color[] _colors = new Color[(Cols + 1) * (Rows + 1)];

        private Texture2D _sheet;
        private int _frameCount = 4;
        private float _bodyHeight = 2.25f;
        private float _travel;

        private float _scale = 1f;
        private float _legs = 1f;
        private float _arms = 1f;
        private float _belly = 1f;

        public GameObject GameObject { get; }

        public DeformableCharacterMesh2D(string name, Transform parent, int sortingOrder)
        {
            GameObject = new GameObject(name);
            GameObject.transform.SetParent(parent, false);
            _filter = GameObject.AddComponent<MeshFilter>();
            _renderer = GameObject.AddComponent<MeshRenderer>();

            var shader = Shader.Find("Sprites/Default");
            _material = new Material(shader);
            _renderer.sharedMaterial = _material;
            _renderer.sortingOrder = sortingOrder;

            _mesh = new Mesh { name = name + "_Mesh" };
            _mesh.MarkDynamic();

            var indices = new int[Cols * Rows * 6];
            int ptr = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    int a = r * (Cols + 1) + c;
                    indices[ptr++] = a;
                    indices[ptr++] = a + 1;
                    indices[ptr++] = a + Cols + 1;
                    indices[ptr++] = a + 1;
                    indices[ptr++] = a + Cols + 2;
                    indices[ptr++] = a + Cols + 1;
                }
            }

            _mesh.vertices = _vertices;
            _mesh.uv = _uvs;
            _mesh.colors = _colors;
            _mesh.triangles = indices;
            _filter.sharedMesh = _mesh;
        }

        public void SetSheet(Texture2D sheet, int frames = 4, float bodyHeight = 2.25f)
        {
            if (_sheet == sheet && _frameCount == frames) return;
            _sheet = sheet;
            _frameCount = Mathf.Max(1, frames);
            _bodyHeight = bodyHeight;
            _material.mainTexture = sheet;
            _travel = 0f;
        }

        public void UpdateMesh(
            float speed,
            float delta,
            float targetScale,
            float targetLegs,
            float targetArms,
            float targetBelly,
            Color tint)
        {
            if (_sheet == null) return;

            if (Mathf.Abs(speed) > 4f)
            {
                _travel += Mathf.Abs(speed) * delta;
            }
            int frame = Mathf.Abs(speed) > 4f
                ? (Mathf.FloorToInt(_travel / 19f) % _frameCount)
                : Mathf.Min(1, _frameCount - 1);

            float step = delta * 4.5f;
            _scale = Mathf.MoveTowards(_scale, targetScale, step);
            _legs = Mathf.MoveTowards(_legs, targetLegs, step);
            _arms = Mathf.MoveTowards(_arms, targetArms, step);
            _belly = Mathf.MoveTowards(_belly, targetBelly, step);

            float frameW = _sheet.width / (float)_frameCount;
            float frameH = _sheet.height;
            float worldWidth = _bodyHeight * (frameW / frameH);
            float uStart = frame / (float)_frameCount;
            float uSpan = 1f / _frameCount;

            int idx = 0;
            for (int row = 0; row <= Rows; row++)
            {
                // vTop = 0 at head (top of image), 1 at feet (bottom of image) — matches Godot formula directly.
                float vTop = row / (float)Rows;
                float uvY = 1f - vTop; // Unity UV y=1 is top of texture.

                // Base y upward from feet: feet (vTop = 0.94) sit at y = 0, head (vTop = 0) at y = +0.94 * bodyHeight.
                float baseY = (FootAnchor - vTop) * _bodyHeight;
                // Leg stretch: extends only the region between split (0.49) and feet (0.94), lifting torso/head cleanly!
                float legStretch = Mathf.Clamp(FootAnchor - vTop, 0f, FootAnchor - Split) * _bodyHeight * (_legs - 1f);
                float y = (baseY + legStretch) * _scale;

                float bellyWeight = Mathf.Exp(-Mathf.Pow((vTop - 0.52f) / 0.19f, 2f));
                float armVertWeight = Mathf.Exp(-Mathf.Pow((vTop - 0.38f) / 0.20f, 2f));

                for (int col = 0; col <= Cols; col++)
                {
                    float u = col / (float)Cols;
                    float x = (u - 0.5f) * worldWidth;
                    x *= 1f + (_belly - 1f) * bellyWeight;
                    float armHorizWeight = Mathf.SmoothStep(0.18f, 0.38f, Mathf.Abs(u - 0.5f));
                    x *= 1f + (_arms - 1f) * armHorizWeight * armVertWeight;
                    x *= _scale;

                    _vertices[idx] = new Vector3(x, y, 0f);
                    _uvs[idx] = new Vector2(uStart + u * uSpan, uvY);
                    _colors[idx] = tint;
                    idx++;
                }
            }

            _mesh.vertices = _vertices;
            _mesh.uv = _uvs;
            _mesh.colors = _colors;
            _mesh.RecalculateBounds();
        }
    }
}
#endif
