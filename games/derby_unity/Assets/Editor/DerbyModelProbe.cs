#if UNITY_EDITOR
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class DerbyModelProbe
{
    public static void Weights()
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Derby/Models/Horse.glb");
        var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
        var w = new float[smr.bones.Length];
        foreach (var bw in smr.sharedMesh.GetAllBoneWeights()) w[bw.boneIndex] += bw.weight;
        Debug.Log($"[Probe] rootBone={smr.rootBone?.name} bones={smr.bones.Length}");
        for (var i = 0; i < w.Length; i++) if (w[i] > 0) Debug.Log($"[Probe] w {smr.bones[i].name} {w[i]:0.0}");
    }

    public static void Probe()
    {
        foreach (var path in new[] { "Assets/Resources/Derby/Models/Horse.glb", "Assets/Resources/Derby/Models/Jockey.glb" })
        {
            var importer = AssetImporter.GetAtPath(path);
            Debug.Log($"[Probe] {path} importer={importer?.GetType().FullName}");
            if (importer != null)
                foreach (var f in importer.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var v = f.GetValue(importer);
                    Debug.Log($"[Probe]   field {f.Name}: {v}");
                    if (v != null && f.Name.ToLower().Contains("setting"))
                        foreach (var g in v.GetType().GetFields()) Debug.Log($"[Probe]     {g.Name} = {g.GetValue(v)}");
                }
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var a in assets) Debug.Log($"[Probe]   asset {a.GetType().Name} '{a.name}'" + (a is AnimationClip c ? $" len={c.length} legacy={c.legacy}" : ""));
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) continue;
            var inst = Object.Instantiate(go);
            var rs = inst.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Debug.Log($"[Probe]   bounds center={b.center} size={b.size} renderers={rs.Length} comps={string.Join(",", inst.GetComponentsInChildren<Component>().Select(x => x.GetType().Name).Distinct())}");
            foreach (var t in inst.GetComponentsInChildren<Transform>()) Debug.Log($"[Probe]   node {t.name} pos={t.position} rot={t.rotation.eulerAngles} scale={t.lossyScale}");
            Object.DestroyImmediate(inst);
        }
    }
}
#endif
