using UnityEngine;

/// <summary>
/// Parody stable: each horse number gets a name that hints at a well-known AI-industry figure (never the real name)
/// and a matching prop built from primitives. Props are placed in the horse frame (metres, y up, z forward) relative
/// to the head, neck or torso bone at bind pose, then parented to that bone so they move with the animation or physics.
/// Names are shown by the game only; the race core keeps its own horse ids, so rooms and seeds are unaffected.
/// </summary>
public static class HorseCostume
{
    public static readonly string[] Names =
    {
        "", "일론 머스탱", "사티아 나달라", "잰슨 황소", "마크 주커버거", "샘 알트말", "데미스 하사빗", "순다르 피짜이", "리사 수퍼칩"
    };

    /// <summary>One-line description of the prop, shown in the paddock.</summary>
    public static readonly string[] Props =
    {
        "", "등에 로켓", "안경과 넥타이", "검은 가죽 재킷", "VR 고글", "회색 후드", "금메달", "4색 프로펠러 모자", "빨간 스카프와 칩"
    };

    /// <summary>
    /// Coat and mane in the brand colour of the company the parody points at (colour only, no logos).
    /// Pairs that would look alike are told apart by the mane: red Tesla vs black-and-red AMD, cyan Microsoft vs blue Meta.
    /// </summary>
    private static readonly Color[] CoatColors =
    {
        Color.gray,
        new Color(0.86f, 0.10f, 0.15f), // 1 Tesla red
        new Color(0.00f, 0.62f, 0.92f), // 2 Microsoft cyan
        new Color(0.46f, 0.72f, 0.00f), // 3 NVIDIA green
        new Color(0.03f, 0.38f, 0.86f), // 4 Meta blue
        new Color(0.93f, 0.93f, 0.92f), // 5 OpenAI white
        new Color(0.47f, 0.40f, 0.93f), // 6 Gemini violet
        new Color(0.98f, 0.74f, 0.05f), // 7 Google yellow
        new Color(0.11f, 0.11f, 0.12f), // 8 AMD black
    };

    private static readonly Color[] ManeColors =
    {
        Color.gray,
        new Color(0.12f, 0.12f, 0.13f), // black
        new Color(0.95f, 0.32f, 0.13f), // Microsoft orange
        new Color(0.08f, 0.08f, 0.08f), // black
        new Color(0.92f, 0.94f, 0.98f), // white
        new Color(0.06f, 0.06f, 0.06f), // black
        new Color(0.30f, 0.62f, 0.98f), // light blue
        new Color(0.26f, 0.52f, 0.96f), // Google blue
        new Color(0.93f, 0.11f, 0.14f), // AMD red
    };

    public static Color Coat(int number) => CoatColors[number > 0 && number < CoatColors.Length ? number : 0];

    public static Color Mane(int number) => ManeColors[number > 0 && number < ManeColors.Length ? number : 0];

    public static string NameOf(int number) => number > 0 && number < Names.Length ? Names[number] : number.ToString();

    public static void Build(int number, Transform frame, Transform head, Transform neck, Transform torso)
    {
        if (frame == null) return;
        head = head != null ? head : frame;
        neck = neck != null ? neck : frame;
        torso = torso != null ? torso : frame;
        var h = frame.InverseTransformPoint(head.position);
        var n = frame.InverseTransformPoint(neck.position);
        // Middle of the neck (the neck bone itself sits low, at the chest): ties, collars, scarves and medals go here.
        var m = Vector3.Lerp(n, h, 0.45f);
        var black = DerbyTrack.Mat(new Color(0.06f, 0.06f, 0.07f), 0.75f);
        var white = DerbyTrack.Mat(new Color(0.93f, 0.93f, 0.95f), 0.4f);
        var gold = DerbyTrack.Mat(new Color(0.98f, 0.78f, 0.22f), 0.8f);
        switch (number)
        {
            case 1: // rocket strapped behind the saddle, with a flame
            {
                // Standing upright behind the jockey, leaning back a little; nose up, flame down.
                var r = Root("Rocket", frame, torso, new Vector3(0, 1.95f, -0.62f));
                r.localRotation *= Quaternion.Euler(-15, 0, 0);
                Part(r, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.2f, 0.34f, 0.2f), Quaternion.identity, white);
                Part(r, PrimitiveType.Sphere, new Vector3(0, 0.32f, 0), new Vector3(0.14f, 0.16f, 0.14f), Quaternion.identity, DerbyTrack.Mat(new Color(0.85f, 0.15f, 0.12f), 0.4f));
                Part(r, PrimitiveType.Cube, new Vector3(0.13f, -0.24f, 0), new Vector3(0.1f, 0.16f, 0.02f), Quaternion.identity, black);
                Part(r, PrimitiveType.Cube, new Vector3(-0.13f, -0.24f, 0), new Vector3(0.1f, 0.16f, 0.02f), Quaternion.identity, black);
                Part(r, PrimitiveType.Sphere, new Vector3(0, -0.44f, 0), new Vector3(0.13f, 0.22f, 0.13f), Quaternion.identity, new Material(Shader.Find("Unlit/Color")) { color = new Color(1f, 0.55f, 0.1f) });
                break;
            }
            case 2: // round glasses and a blue tie
            {
                var g = Root("Glasses", frame, head, h + new Vector3(0, 0.02f, 0.28f));
                Glasses(g, 0.1f, black);
                var t = Root("Tie", frame, neck, m + new Vector3(0, -0.22f, 0.16f));
                Part(t, PrimitiveType.Cube, Vector3.zero, new Vector3(0.1f, 0.42f, 0.03f), Quaternion.Euler(-15, 0, 0), DerbyTrack.Mat(new Color(0.06f, 0.1f, 0.32f), 0.5f));
                Part(t, PrimitiveType.Cube, new Vector3(0, 0.22f, 0.02f), new Vector3(0.14f, 0.08f, 0.05f), Quaternion.identity, DerbyTrack.Mat(new Color(0.04f, 0.07f, 0.24f), 0.5f));
                break;
            }
            case 3: // black leather jacket over the chest and shoulders, with a collar
            {
                // A short jacket over the chest and front shoulders: rounded body, lapels and a zip.
                // A coat over the front half of the body (shoulders to the saddle cloth), with a collar and a zip.
                var j = Root("Jacket", frame, torso, new Vector3(0, 1.38f, 0.58f));
                Part(j, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.62f, 0.42f, 0.66f), Quaternion.Euler(90, 0, 0), black);
                Part(j, PrimitiveType.Cube, new Vector3(0.15f, 0.2f, 0.38f), new Vector3(0.2f, 0.26f, 0.05f), Quaternion.Euler(-30, 0, -25), black);
                Part(j, PrimitiveType.Cube, new Vector3(-0.15f, 0.2f, 0.38f), new Vector3(0.2f, 0.26f, 0.05f), Quaternion.Euler(-30, 0, 25), black);
                Part(j, PrimitiveType.Cube, new Vector3(0, -0.05f, 0.48f), new Vector3(0.025f, 0.36f, 0.02f), Quaternion.Euler(-25, 0, 0), DerbyTrack.Mat(new Color(0.75f, 0.75f, 0.78f), 0.9f));
                break;
            }
            case 4: // VR goggles with a strap
            {
                var v = Root("Goggles", frame, head, h + new Vector3(0, 0.03f, 0.3f));
                Part(v, PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.14f, 0.14f), Quaternion.identity, DerbyTrack.Mat(new Color(0.9f, 0.9f, 0.92f), 0.6f));
                Part(v, PrimitiveType.Cube, new Vector3(0, 0, 0.075f), new Vector3(0.32f, 0.1f, 0.01f), Quaternion.identity, black);
                Part(v, PrimitiveType.Cube, new Vector3(0, 0.02f, -0.12f), new Vector3(0.38f, 0.04f, 0.22f), Quaternion.identity, black);
                break;
            }
            case 5: // grey hood over the head and a hoodie collar
            {
                var grey = DerbyTrack.Mat(new Color(0.36f, 0.37f, 0.4f), 0.2f);
                var hd = Root("Hood", frame, head, h + new Vector3(0, 0.12f, 0.02f));
                Part(hd, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.34f, 0.26f, 0.34f), Quaternion.identity, grey);
                var c = Root("Collar", frame, neck, m + new Vector3(0, -0.02f, 0f));
                Part(c, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.3f, 0.2f, 0.3f), Quaternion.Euler(-35, 0, 0), grey);
                break;
            }
            case 6: // gold medal on a ribbon
            {
                var md = Root("Medal", frame, neck, m + new Vector3(0, -0.3f, 0.18f));
                Part(md, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.2f, 0.015f, 0.2f), Quaternion.Euler(80, 0, 0), gold);
                Part(md, PrimitiveType.Cube, new Vector3(0.09f, 0.2f, -0.06f), new Vector3(0.05f, 0.35f, 0.02f), Quaternion.Euler(-20, 0, 20), DerbyTrack.Mat(new Color(0.15f, 0.3f, 0.75f), 0.3f));
                Part(md, PrimitiveType.Cube, new Vector3(-0.09f, 0.2f, -0.06f), new Vector3(0.05f, 0.35f, 0.02f), Quaternion.Euler(-20, 0, -20), DerbyTrack.Mat(new Color(0.85f, 0.2f, 0.2f), 0.3f));
                break;
            }
            case 7: // four-colour cap with a spinning propeller
            {
                var cap = Root("Cap", frame, head, h + new Vector3(0, 0.17f, 0.02f));
                Color[] cols = { new Color(0.26f, 0.52f, 0.96f), new Color(0.92f, 0.26f, 0.21f), new Color(0.98f, 0.74f, 0.02f), new Color(0.2f, 0.66f, 0.33f) };
                for (var i = 0; i < 4; i++)
                    Part(cap, PrimitiveType.Sphere, new Vector3(i % 2 == 0 ? 0.04f : -0.04f, 0, i < 2 ? 0.04f : -0.04f), new Vector3(0.16f, 0.1f, 0.16f), Quaternion.identity, DerbyTrack.Mat(cols[i], 0.4f));
                Part(cap, PrimitiveType.Cylinder, new Vector3(0, 0.08f, 0), new Vector3(0.02f, 0.04f, 0.02f), Quaternion.identity, black);
                var prop = new GameObject("Propeller").transform;
                prop.SetParent(cap, false);
                prop.localPosition = new Vector3(0, 0.12f, 0);
                Part(prop, PrimitiveType.Cube, Vector3.zero, new Vector3(0.34f, 0.01f, 0.05f), Quaternion.identity, DerbyTrack.Mat(cols[1], 0.4f));
                prop.gameObject.AddComponent<Spin>();
                break;
            }
            case 8: // red scarf and a little chip on the forehead
            {
                var red = DerbyTrack.Mat(new Color(0.85f, 0.1f, 0.12f), 0.3f);
                var s = Root("Scarf", frame, neck, m + new Vector3(0, -0.02f, 0f));
                Part(s, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.32f, 0.18f, 0.32f), Quaternion.Euler(-35, 0, 0), red);
                Part(s, PrimitiveType.Cube, new Vector3(0.18f, -0.18f, -0.05f), new Vector3(0.06f, 0.3f, 0.12f), Quaternion.Euler(0, 0, 10), red);
                var c = Root("Chip", frame, head, h + new Vector3(0, 0.12f, 0.24f));
                Part(c, PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, 0.03f, 0.12f), Quaternion.Euler(-30, 0, 0), DerbyTrack.Mat(new Color(0.1f, 0.45f, 0.25f), 0.6f));
                Part(c, PrimitiveType.Cube, new Vector3(0, 0.02f, 0), new Vector3(0.06f, 0.02f, 0.06f), Quaternion.Euler(-30, 0, 0), gold);
                break;
            }
        }
    }

    /// <summary>A prop root at a point in the horse frame, parented to a bone and kept at world scale (metres).</summary>
    private static Transform Root(string name, Transform frame, Transform bone, Vector3 framePoint)
    {
        var r = new GameObject("Costume" + name).transform;
        r.SetPositionAndRotation(frame.TransformPoint(framePoint), frame.rotation);
        r.SetParent(bone, true);
        var s = bone.lossyScale.x;
        r.localScale = Vector3.one / Mathf.Max(1e-4f, s);
        return r;
    }

    private static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Quaternion rot, Material mat)
    {
        var p = DerbyTrack.Prim(type, parent, pos, size, mat);
        p.transform.localRotation = rot;
    }

    private static void Glasses(Transform g, float r, Material frameMat)
    {
        var lens = DerbyTrack.Mat(new Color(0.7f, 0.85f, 1f), 0.95f);
        foreach (var x in new[] { 0.12f, -0.12f })
        {
            Part(g, PrimitiveType.Cylinder, new Vector3(x, 0, 0), new Vector3(r * 1.25f, 0.01f, r * 1.25f), Quaternion.Euler(90, 0, 0), frameMat);
            Part(g, PrimitiveType.Cylinder, new Vector3(x, 0, 0.006f), new Vector3(r, 0.01f, r), Quaternion.Euler(90, 0, 0), lens);
        }
        Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, 0.015f, 0.015f), Quaternion.identity, frameMat);
    }

    /// <summary>Spins the propeller.</summary>
    private sealed class Spin : MonoBehaviour
    {
        private void Update() => transform.Rotate(0f, 900f * Time.deltaTime, 0f, Space.Self);
    }
}
