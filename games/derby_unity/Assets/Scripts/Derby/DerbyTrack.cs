using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Course geometry shared with the race core: a 1600 m oval, 1 unit = 1 m. The race starts and ends at the
/// end of the home straight; from the start a horse runs the 1·2 corner, back straight, 3·4 corner, home straight.
/// </summary>
public static class DerbyTrackMath
{
    public const float Lap = 1600f;
    public const float LaneWidth = 1.2f;
    public static readonly float R = 400f / Mathf.PI;
    public const float InnerEdge = -1.2f;
    public const float OuterEdge = 14.5f;

    public static float RadiusOfLane(float lane) => R + 1.0f + lane * LaneWidth;

    public static Vector3 Point(float s, float radius)
    {
        s = Mathf.Repeat(s, Lap);
        if (s < 400f)
        {
            var a = s / 400f * Mathf.PI;
            return new Vector3(400f + radius * Mathf.Sin(a), 0f, -radius * Mathf.Cos(a));
        }
        if (s < 800f) return new Vector3(400f - (s - 400f), 0f, radius);
        if (s < 1200f)
        {
            var a = (s - 800f) / 400f * Mathf.PI;
            return new Vector3(-radius * Mathf.Sin(a), 0f, radius * Mathf.Cos(a));
        }
        return new Vector3(s - 1200f, 0f, -radius);
    }

    public static Vector3 Horse(float distance, float lane) => Point(distance, RadiusOfLane(lane));

    public static Vector3 Forward(float s)
    {
        return (Point(s + 0.5f, R) - Point(s - 0.5f, R)).normalized;
    }

    public static Vector3 Outward(float s)
    {
        return (Point(s, R + 1f) - Point(s, R)).normalized;
    }
}

/// <summary>Builds the racecourse from simple meshes: turf, infield, rails, finish post, gate, stand, trees.</summary>
public sealed class DerbyTrack
{
    public Transform Root { get; private set; }
    public GameObject Gate { get; private set; }

    public static Material Mat(Color color, float smooth = 0.1f)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = color;
        m.SetFloat("_Glossiness", smooth);
        return m;
    }

    public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(type);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    public void Build()
    {
        Root = new GameObject("Racecourse").transform;
        var R = DerbyTrackMath.R;

        var ground = Prim(PrimitiveType.Plane, Root, new Vector3(200, -0.05f, 0), new Vector3(220, 1, 180), Mat(new Color(0.40f, 0.58f, 0.31f)));
        ground.name = "Ground";
        // One flat collider for the physics horses to run on (the visible meshes have none).
        var floor = new GameObject("GroundCollider").AddComponent<BoxCollider>();
        floor.transform.SetParent(Root, false);
        floor.center = new Vector3(200f, -0.5f, 0f);
        floor.size = new Vector3(2400f, 1f, 2000f);

        // Dirt course with harrow lines, so the running surface stands apart from the grass.
        var dirt = Mat(Color.white, 0.02f);
        dirt.mainTexture = DirtTexture();
        Strip("Dirt", R + DerbyTrackMath.InnerEdge, R + DerbyTrackMath.OuterEdge, 0.02f, dirt, 2f);
        // Grass verges either side of the dirt.
        var verge = Mat(new Color(0.30f, 0.55f, 0.27f), 0.05f);
        Strip("InnerVerge", R + DerbyTrackMath.InnerEdge - 5f, R + DerbyTrackMath.InnerEdge - 0.3f, 0.015f, verge, 4f);
        Strip("OuterVerge", R + DerbyTrackMath.OuterEdge + 0.3f, R + DerbyTrackMath.OuterEdge + 9f, 0.015f, verge, 4f);
        var infield = Mat(Color.white, 0.05f);
        infield.mainTexture = StripeTexture();
        Infield(R + DerbyTrackMath.InnerEdge - 5f, infield);

        // Rails are thin double-sided strips; unlit white keeps them bright from both sides.
        var rail = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.97f, 0.97f, 0.95f) };
        Rail("InnerRail", R + DerbyTrackMath.InnerEdge - 0.2f, rail);
        Rail("OuterRail", R + DerbyTrackMath.OuterEdge + 0.2f, rail);

        var white = Mat(new Color(0.96f, 0.96f, 0.93f), 0.4f);
        FinishPost(white);
        DistancePoles();
        Gate = StartingGate();
        Grandstand();
        BigScreen();
        Hedges();
        Boards();
        Trees();
        Pond();
        Skyline();
        Hills();
    }

    private static Texture2D StripeTexture()
    {
        var t = new Texture2D(2, 1, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        t.SetPixels(new[] { new Color(0.36f, 0.62f, 0.30f), new Color(0.30f, 0.54f, 0.26f) });
        t.Apply();
        return t;
    }

    private static Texture2D DirtTexture()
    {
        // Across the track (u): soft harrow lines; along it (v): faint hoof-print noise.
        const int w = 64, h = 64;
        var t = new Texture2D(w, h, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var rng = new System.Random(5);
        var px = new Color[w * h];
        var baseC = new Color(0.72f, 0.56f, 0.40f);
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var line = 0.05f * Mathf.Sin(x / (float)w * Mathf.PI * 2f * 14f);
            var noise = ((float)rng.NextDouble() - 0.5f) * 0.06f;
            var k = 1f + line + noise;
            px[y * w + x] = new Color(baseC.r * k, baseC.g * k, baseC.b * k);
        }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    private void Strip(string name, float inner, float outer, float y, Material mat, float step)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (float s = 0; s <= DerbyTrackMath.Lap + 0.01f; s += step)
        {
            var i = verts.Count;
            verts.Add(DerbyTrackMath.Point(s, inner) + Vector3.up * y);
            verts.Add(DerbyTrackMath.Point(s, outer) + Vector3.up * y);
            uvs.Add(new Vector2(0, s / 16f));
            uvs.Add(new Vector2(1, s / 16f));
            if (i >= 2)
            {
                tris.AddRange(new[] { i - 2, i, i - 1, i - 1, i, i + 1 });
            }
        }
        MeshObject(name, verts, uvs, tris, mat);
    }

    private void Infield(float radius, Material mat)
    {
        var verts = new List<Vector3> { new Vector3(200, 0.01f, 0) };
        var uvs = new List<Vector2> { new Vector2(200f / 24f, 0) };
        var tris = new List<int>();
        for (float s = 0; s <= DerbyTrackMath.Lap + 0.01f; s += 8f)
        {
            var q = DerbyTrackMath.Point(s, radius);
            verts.Add(q + Vector3.up * 0.01f);
            uvs.Add(new Vector2(q.x / 24f, q.z / 24f));
            var i = verts.Count - 1;
            if (i >= 2) tris.AddRange(new[] { 0, i, i - 1 });
        }
        MeshObject("Infield", verts, uvs, tris, mat);
    }

    private void Rail(string name, float radius, Material mat)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (float s = 0; s <= DerbyTrackMath.Lap + 0.01f; s += 2f)
        {
            var p = DerbyTrackMath.Point(s, radius);
            var n = DerbyTrackMath.Outward(s) * 0.05f;
            var i = verts.Count;
            verts.Add(p - n + Vector3.up * 1.05f);
            verts.Add(p + n + Vector3.up * 1.05f);
            verts.Add(p + n + Vector3.up * 0.9f);
            verts.Add(p - n + Vector3.up * 0.9f);
            for (var k = 0; k < 4; k++) uvs.Add(Vector2.zero);
            if (i >= 4)
            {
                for (var f = 0; f < 4; f++)
                {
                    int a = i - 4 + f, b = i - 4 + (f + 1) % 4, c = i + f, d = i + (f + 1) % 4;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            }
        }
        for (float s = 0; s < DerbyTrackMath.Lap; s += 6f)
        {
            AddBox(verts, uvs, tris, DerbyTrackMath.Point(s, radius) + Vector3.up * 0.5f, new Vector3(0.08f, 1.0f, 0.08f));
        }
        MeshObject(name, verts, uvs, tris, mat, true);
    }

    private static void AddBox(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 c, Vector3 size)
    {
        var h = size * 0.5f;
        Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var normal in n)
        {
            var u = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up);
            var w = Vector3.Cross(normal, u);
            var i = v.Count;
            var center = c + Vector3.Scale(normal, h);
            var du = Vector3.Scale(u, h);
            var dw = Vector3.Scale(w, h);
            v.Add(center - du - dw); v.Add(center + du - dw); v.Add(center + du + dw); v.Add(center - du + dw);
            for (var k = 0; k < 4; k++) uv.Add(Vector2.zero);
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
    }

    private GameObject MeshObject(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, Material mat, bool doubleSided = false)
    {
        if (doubleSided)
        {
            var count = tris.Count;
            for (var i = 0; i < count; i += 3) tris.AddRange(new[] { tris[i], tris[i + 2], tris[i + 1] });
        }
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(Root, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private void FinishPost(Material white)
    {
        var R = DerbyTrackMath.R;
        var line = Prim(PrimitiveType.Cube, Root, Vector3.zero, new Vector3(0.35f, 0.02f, DerbyTrackMath.OuterEdge - DerbyTrackMath.InnerEdge), white);
        line.transform.position = new Vector3(400f, 0.04f, -(R + (DerbyTrackMath.InnerEdge + DerbyTrackMath.OuterEdge) * 0.5f));
        var red = Mat(new Color(0.85f, 0.15f, 0.12f), 0.3f);
        var basePos = new Vector3(400f, 0, -(R - 3.5f));
        Prim(PrimitiveType.Cylinder, Root, basePos + Vector3.up * 2.5f, new Vector3(0.18f, 2.5f, 0.18f), white);
        Prim(PrimitiveType.Cylinder, Root, basePos + Vector3.up * 5.4f, new Vector3(1.4f, 0.06f, 1.4f), red, new Vector3(0, 0, 90));
        Prim(PrimitiveType.Cylinder, Root, basePos + Vector3.up * 5.4f, new Vector3(0.8f, 0.07f, 0.8f), white, new Vector3(0, 0, 90));
        var judge = Mat(new Color(0.93f, 0.90f, 0.82f), 0.2f);
        var outside = new Vector3(400f, 0, -(R + DerbyTrackMath.OuterEdge + 4f));
        Prim(PrimitiveType.Cube, Root, outside + Vector3.up * 3f, new Vector3(3f, 6f, 3f), judge);
        Prim(PrimitiveType.Cube, Root, outside + Vector3.up * 6.2f, new Vector3(3.6f, 0.4f, 3.6f), red);
    }

    private void DistancePoles()
    {
        var mat = Mat(new Color(0.95f, 0.75f, 0.15f), 0.3f);
        foreach (var toGo in new[] { 1200f, 800f, 600f, 400f, 200f })
        {
            var s = DerbyTrackMath.Lap - toGo;
            var p = DerbyTrackMath.Point(s, DerbyTrackMath.R + DerbyTrackMath.InnerEdge - 1.2f);
            Prim(PrimitiveType.Cylinder, Root, p + Vector3.up * 1.6f, new Vector3(0.14f, 1.6f, 0.14f), mat);
            Prim(PrimitiveType.Sphere, Root, p + Vector3.up * 3.3f, Vector3.one * 0.45f, mat);
        }
    }

    private GameObject StartingGate()
    {
        var gate = new GameObject("StartingGate");
        gate.transform.SetParent(Root, false);
        var frame = Mat(new Color(0.20f, 0.42f, 0.30f), 0.3f);
        var doors = Mat(new Color(0.92f, 0.92f, 0.88f), 0.2f);
        var s = DerbyTrackMath.Lap - 1.6f;
        var fwd = DerbyTrackMath.Forward(s);
        var rot = Quaternion.LookRotation(fwd).eulerAngles;
        for (var lane = -1; lane <= 8; lane++)
        {
            var p = DerbyTrackMath.Horse(s, lane + 0.5f);
            Prim(PrimitiveType.Cube, gate.transform, p + Vector3.up * 1.4f, new Vector3(0.12f, 2.8f, 3.2f), frame, rot);
        }
        var a = DerbyTrackMath.Horse(s, -0.5f);
        var b = DerbyTrackMath.Horse(s, 8.5f);
        var top = Prim(PrimitiveType.Cube, gate.transform, (a + b) * 0.5f + Vector3.up * 2.9f, new Vector3(Vector3.Distance(a, b) + 0.4f, 0.4f, 3.4f), frame, rot);
        top.name = "GateTop";
        for (var lane = 0; lane < 8; lane++)
        {
            var p = DerbyTrackMath.Horse(s, lane) + fwd * 1.6f;
            var d = Prim(PrimitiveType.Cube, gate.transform, p + Vector3.up * 1.3f, new Vector3(1.05f, 1.6f, 0.06f), doors, rot);
            d.name = "Door" + lane;
        }
        return gate;
    }

    private void Grandstand()
    {
        var R = DerbyTrackMath.R;
        var crowd = Mat(Color.white, 0.0f);
        crowd.mainTexture = CrowdTexture();
        crowd.mainTextureScale = new Vector2(30, 1);
        var concrete = Mat(new Color(0.84f, 0.83f, 0.79f), 0.1f);
        var glass = Mat(new Color(0.25f, 0.38f, 0.48f), 0.85f);
        var roof = Mat(new Color(0.93f, 0.93f, 0.90f), 0.4f);
        var accent = Mat(new Color(0.16f, 0.36f, 0.27f), 0.3f);
        float z0 = -(R + DerbyTrackMath.OuterEdge + 14f);
        const float cx = 230f, len = 300f;
        // Lawn apron with people in front of the stand.
        var apron = Prim(PrimitiveType.Quad, Root, new Vector3(cx, 0.6f, z0 + 3.2f), new Vector3(len, 1.0f, 1), crowd, new Vector3(0, 180, 0));
        apron.name = "Apron";
        for (var tier = 0; tier < 12; tier++)
        {
            var z = z0 - tier * 2.0f;
            Prim(PrimitiveType.Cube, Root, new Vector3(cx, 0.55f + tier * 0.55f, z), new Vector3(len, 1.1f + tier * 1.1f, 2.0f), concrete);
            var seats = Prim(PrimitiveType.Quad, Root, new Vector3(cx, 1.5f + tier * 1.1f, z + 1.02f), new Vector3(len - 2f, 0.95f, 1), crowd, new Vector3(0, 180, 0));
            seats.name = "Crowd" + tier;
        }
        // Glass hospitality floors above the seats, then the cantilever roof.
        var back = z0 - 24f;
        Prim(PrimitiveType.Cube, Root, new Vector3(cx, 9f, back), new Vector3(len, 18f, 4f), concrete);
        Prim(PrimitiveType.Cube, Root, new Vector3(cx, 17.5f, back + 1.6f), new Vector3(len - 6f, 5f, 1.2f), glass);
        Prim(PrimitiveType.Cube, Root, new Vector3(cx, 20.5f, back + 1.8f), new Vector3(len, 0.8f, 1.6f), accent);
        Prim(PrimitiveType.Cube, Root, new Vector3(cx, 24.5f, z0 - 10f), new Vector3(len + 10f, 0.6f, 32f), roof, new Vector3(-6, 0, 0));
        Prim(PrimitiveType.Cube, Root, new Vector3(cx, 23.0f, z0 + 5.8f), new Vector3(len + 10f, 1.6f, 0.4f), accent);
        for (var x = cx - len / 2 + 10; x <= cx + len / 2 - 10; x += 35)
            Prim(PrimitiveType.Cube, Root, new Vector3(x, 12f, back - 1.5f), new Vector3(0.9f, 24f, 0.9f), concrete);
        // Flags along the roof edge, in the racing colours.
        var pole = Mat(new Color(0.9f, 0.9f, 0.9f), 0.4f);
        for (var i = 0; i < 9; i++)
        {
            var x = cx - len / 2 + 20 + i * (len - 40) / 8f;
            var top = new Vector3(x, 26f, z0 - 20f);
            Prim(PrimitiveType.Cylinder, Root, top + Vector3.up * 3f, new Vector3(0.15f, 3f, 0.15f), pole);
            Prim(PrimitiveType.Cube, Root, top + new Vector3(1.3f, 5.1f, 0), new Vector3(2.6f, 1.6f, 0.05f), Mat(DerbyHorse.Silk[i % 8], 0.2f));
        }
    }

    /// <summary>Infield big screen and tote board facing the stand across the home straight.</summary>
    private void BigScreen()
    {
        var R = DerbyTrackMath.R;
        var frame = Mat(new Color(0.12f, 0.13f, 0.15f), 0.4f);
        var screen = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.10f, 0.32f, 0.22f) };
        var z = -(R - 22f);
        Prim(PrimitiveType.Cube, Root, new Vector3(250, 9f, z), new Vector3(34f, 12f, 1.2f), frame);
        Prim(PrimitiveType.Quad, Root, new Vector3(250, 9.2f, z - 0.62f), new Vector3(32f, 11f, 1), screen);
        var bars = new Material(Shader.Find("Unlit/Color")) { color = new Color(1f, 0.82f, 0.29f) };
        for (var i = 0; i < 8; i++)
        {
            var colour = new Material(Shader.Find("Unlit/Color")) { color = DerbyHorse.Silk[i] };
            Prim(PrimitiveType.Quad, Root, new Vector3(238f + (i % 4) * 8f, 12.4f - (i / 4) * 2.4f, z - 0.64f), new Vector3(1.6f, 1.6f, 1), colour);
            Prim(PrimitiveType.Quad, Root, new Vector3(241f + (i % 4) * 8f, 12.4f - (i / 4) * 2.4f, z - 0.64f), new Vector3(3.2f, 0.5f, 1), bars);
        }
        Prim(PrimitiveType.Cube, Root, new Vector3(238, 1.5f, z), new Vector3(1.2f, 3f, 1.2f), frame);
        Prim(PrimitiveType.Cube, Root, new Vector3(262, 1.5f, z), new Vector3(1.2f, 3f, 1.2f), frame);
        // Tote board further along.
        Prim(PrimitiveType.Cube, Root, new Vector3(120, 4f, z), new Vector3(20f, 6f, 1f), frame);
        var amber = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.95f, 0.55f, 0.15f) };
        for (var r = 0; r < 4; r++)
            Prim(PrimitiveType.Quad, Root, new Vector3(120, 5.6f - r * 1.1f, z - 0.52f), new Vector3(18f, 0.45f, 1), r % 2 == 0 ? amber : bars);
    }

    /// <summary>Clipped hedge and flower beds along the inside of the course.</summary>
    private void Hedges()
    {
        var R = DerbyTrackMath.R;
        var hedge = Mat(new Color(0.16f, 0.36f, 0.18f), 0.05f);
        var flowers = new[] { Mat(new Color(0.92f, 0.35f, 0.40f)), Mat(new Color(0.98f, 0.85f, 0.30f)), Mat(new Color(0.75f, 0.45f, 0.85f)) };
        for (float s = 0; s < DerbyTrackMath.Lap; s += 8f)
        {
            var p = DerbyTrackMath.Point(s + 4f, R + DerbyTrackMath.InnerEdge - 2.9f);
            var rot = Quaternion.LookRotation(DerbyTrackMath.Forward(s + 4f)).eulerAngles;
            Prim(PrimitiveType.Cube, Root, p + Vector3.up * 0.5f, new Vector3(1.0f, 1.0f, 8.1f), hedge, rot);
        }
        for (float s = 1240f; s < 1590f; s += 14f)
        {
            var p = DerbyTrackMath.Point(s, R + DerbyTrackMath.InnerEdge - 9f);
            Prim(PrimitiveType.Cube, Root, p + Vector3.up * 0.25f, new Vector3(9f, 0.5f, 3f), flowers[(int)(s / 14f) % flowers.Length]);
        }
    }

    /// <summary>Plain coloured boards along the outer rail of both straights.</summary>
    private void Boards()
    {
        var R = DerbyTrackMath.R;
        Color[] tones = { new Color(0.16f, 0.36f, 0.27f), new Color(0.95f, 0.95f, 0.92f), new Color(0.85f, 0.55f, 0.15f), new Color(0.20f, 0.35f, 0.60f) };
        var mats = new Material[tones.Length];
        for (var i = 0; i < tones.Length; i++) mats[i] = Mat(tones[i], 0.3f);
        var k = 0;
        foreach (var range in new[] { new Vector2(420f, 780f), new Vector2(1220f, 1590f) })
        {
            for (var s = range.x; s < range.y; s += 12f, k++)
            {
                var p = DerbyTrackMath.Point(s, R + DerbyTrackMath.OuterEdge + 1.4f);
                var rot = Quaternion.LookRotation(DerbyTrackMath.Forward(s)).eulerAngles;
                Prim(PrimitiveType.Cube, Root, p + Vector3.up * 0.7f, new Vector3(0.1f, 1.0f, 11.6f), mats[k % mats.Length], rot);
            }
        }
    }

    /// <summary>Town skyline behind the stand and the back straight, softened by fog.</summary>
    private void Skyline()
    {
        var rng = new System.Random(23);
        Color[] tones = { new Color(0.72f, 0.76f, 0.82f), new Color(0.80f, 0.80f, 0.78f), new Color(0.62f, 0.68f, 0.76f), new Color(0.86f, 0.84f, 0.80f) };
        var mats = new Material[tones.Length];
        for (var i = 0; i < tones.Length; i++) mats[i] = Mat(tones[i], 0.5f);
        for (var i = 0; i < 70; i++)
        {
            var a = (float)rng.NextDouble() * Mathf.PI * 2f;
            var d = 420f + (float)rng.NextDouble() * 220f;
            var p = new Vector3(200f + Mathf.Cos(a) * d * 1.3f, 0, Mathf.Sin(a) * d);
            var h = 18f + (float)rng.NextDouble() * (i % 5 == 0 ? 90f : 40f);
            var w = 18f + (float)rng.NextDouble() * 22f;
            Prim(PrimitiveType.Cube, Root, p + Vector3.up * h / 2, new Vector3(w, h, w * 0.8f), mats[rng.Next(mats.Length)], new Vector3(0, a * Mathf.Rad2Deg, 0));
        }
    }

    /// <summary>Ring of low hills on the horizon.</summary>
    private void Hills()
    {
        var rng = new System.Random(31);
        var near = Mat(new Color(0.36f, 0.52f, 0.36f), 0.0f);
        var far = Mat(new Color(0.48f, 0.60f, 0.58f), 0.0f);
        for (var i = 0; i < 36; i++)
        {
            var a = i / 36f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.1f;
            var d = 820f + (float)rng.NextDouble() * 260f;
            var p = new Vector3(200f + Mathf.Cos(a) * d * 1.2f, -20f, Mathf.Sin(a) * d);
            var size = 220f + (float)rng.NextDouble() * 220f;
            Prim(PrimitiveType.Sphere, Root, p, new Vector3(size, 70f + (float)rng.NextDouble() * 90f, size), d > 960f ? far : near);
        }
    }

    private static Texture2D CrowdTexture()
    {
        var t = new Texture2D(64, 8, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var rng = new System.Random(7);
        Color[] tones = { new Color(0.85f, 0.3f, 0.25f), new Color(0.95f, 0.85f, 0.5f), new Color(0.3f, 0.45f, 0.75f), new Color(0.95f, 0.95f, 0.92f), new Color(0.25f, 0.25f, 0.28f), new Color(0.55f, 0.75f, 0.45f), new Color(0.9f, 0.6f, 0.7f) };
        var px = new Color[64 * 8];
        for (var i = 0; i < px.Length; i++) px[i] = (i / 64) % 2 == 0 ? tones[rng.Next(tones.Length)] : new Color(0.35f, 0.33f, 0.30f);
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    private void Trees()
    {
        var trunk = Mat(new Color(0.42f, 0.30f, 0.20f));
        var leaves = new[] { Mat(new Color(0.20f, 0.42f, 0.22f)), Mat(new Color(0.27f, 0.50f, 0.24f)), Mat(new Color(0.55f, 0.62f, 0.25f)) };
        var rng = new System.Random(11);
        var R = DerbyTrackMath.R;
        for (float s = 20; s < DerbyTrackMath.Lap; s += 22f)
        {
            if (s > 1220 && s < 1590) continue;
            var radius = R + 40f + (float)rng.NextDouble() * 50f;
            Tree(DerbyTrackMath.Point(s, radius), trunk, leaves[rng.Next(leaves.Length)], 0.8f + (float)rng.NextDouble() * 0.7f);
        }
        for (var i = 0; i < 26; i++)
        {
            var s = (float)rng.NextDouble() * DerbyTrackMath.Lap;
            var radius = 20f + (float)rng.NextDouble() * (R - 45f);
            Tree(DerbyTrackMath.Point(s, radius), trunk, leaves[rng.Next(leaves.Length)], 0.7f + (float)rng.NextDouble() * 0.6f);
        }
    }

    private void Tree(Vector3 p, Material trunk, Material leaf, float size)
    {
        Prim(PrimitiveType.Cylinder, Root, p + Vector3.up * 2.5f * size, new Vector3(0.6f, 2.5f, 0.6f) * size, trunk);
        Prim(PrimitiveType.Sphere, Root, p + Vector3.up * 6.5f * size, new Vector3(6f, 5.5f, 6f) * size, leaf);
        Prim(PrimitiveType.Sphere, Root, p + new Vector3(1.2f, 8.2f, 0.6f) * size, new Vector3(4f, 3.8f, 4f) * size, leaf);
    }

    private void Pond()
    {
        var water = Mat(new Color(0.30f, 0.55f, 0.70f), 0.9f);
        var rim = Mat(new Color(0.80f, 0.78f, 0.70f), 0.1f);
        Prim(PrimitiveType.Cylinder, Root, new Vector3(260, 0.02f, 30), new Vector3(92, 0.03f, 44), rim);
        Prim(PrimitiveType.Cylinder, Root, new Vector3(260, 0.04f, 30), new Vector3(88, 0.03f, 40), water);
        var spray = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.92f, 0.96f, 1f) };
        Prim(PrimitiveType.Cylinder, Root, new Vector3(260, 3f, 30), new Vector3(0.8f, 3f, 0.8f), spray);
        Prim(PrimitiveType.Sphere, Root, new Vector3(260, 6.2f, 30), new Vector3(4f, 1.6f, 4f), spray);
    }
}
