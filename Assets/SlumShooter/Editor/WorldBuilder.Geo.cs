using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Static geometry is merged per material into 40 m chunks (few draw calls, lightmap UVs
// generated per chunk), with colliders kept as separate collider-only objects. Moving things
// (autos, the train, the gate) stay real objects. Small props are collected for GPU instancing.
public static partial class WorldBuilder
{
    const float Chunk = 40f;
    const string MeshAsset = GenFolder + "/WorldMeshes.asset";

    static Dictionary<(Material, int, int), MeshBuilder> geo;
    static Dictionary<(Mesh, Material, int, int, bool), List<Matrix4x4>> instances;
    static readonly Dictionary<Material, float> lightmapScale = new Dictionary<Material, float>();
    static Transform colliderRoot;
    static Mesh meshContainer, unitBox, unitCylinder, unitSphere, lowSphere;

    static void GeoBegin()
    {
        geo = new Dictionary<(Material, int, int), MeshBuilder>();
        instances = new Dictionary<(Mesh, Material, int, int, bool), List<Matrix4x4>>();
        lightmapScale.Clear();
        propMeshes.Clear();
        colliderRoot = Group("Colliders", world);
        AssetDatabase.DeleteAsset(MeshAsset);
        meshContainer = new Mesh { name = "WorldMeshes" };
        AssetDatabase.CreateAsset(meshContainer, MeshAsset);

        var b = new MeshBuilder();
        b.Box(Vector3.zero, Vector3.one);
        unitBox = SaveMesh(b.ToMesh("UnitBox"));
        b = new MeshBuilder();
        b.Cylinder(new Vector3(0, -1f, 0), 0.5f, 2f, 16);
        unitCylinder = SaveMesh(b.ToMesh("UnitCylinder"));
        b = new MeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one * 0.5f, 16, 10);
        unitSphere = SaveMesh(b.ToMesh("UnitSphere"));
        b = new MeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one * 0.5f, 10, 6);
        lowSphere = SaveMesh(b.ToMesh("LowSphere", false));
    }

    static Mesh SaveMesh(Mesh m)
    {
        AssetDatabase.AddObjectToAsset(m, meshContainer);
        return m;
    }

    static bool IsStaticParent(Transform p) => p != null && world != null && p.IsChildOf(world);

    // The merged builder for a material at a world position.
    static MeshBuilder Geo(Material m, Vector3 at)
    {
        var key = (m, Mathf.FloorToInt(at.x / Chunk), Mathf.FloorToInt(at.z / Chunk));
        if (!geo.TryGetValue(key, out var b)) { b = new MeshBuilder(); geo[key] = b; }
        b.Matrix = Matrix4x4.identity;
        b.uvOffset = Vector2.zero;
        return b;
    }

    static MeshBuilder GeoAt(Material m, Matrix4x4 matrix, bool randomUv = true)
    {
        var b = Geo(m, matrix.GetColumn(3));
        b.Matrix = matrix;
        if (randomUv) b.uvOffset = new Vector2(R(0f, 4f), R(0f, 4f));
        return b;
    }

    static GameObject ColliderBox(string name, Matrix4x4 m, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(colliderRoot, false);
        go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
        go.AddComponent<BoxCollider>().size = Vector3.Scale(size, m.lossyScale);
        go.isStatic = true;
        return go;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
        bool collider = true, Quaternion? localRot = null)
    {
        if (type == PrimitiveType.Cube) return Box(name, parent, localPos, scale, mat, collider, localRot);
        Quaternion r = localRot ?? Quaternion.identity;
        if (IsStaticParent(parent))
        {
            Matrix4x4 m = parent.localToWorldMatrix * Matrix4x4.TRS(localPos, r, Vector3.one);
            var b = GeoAt(mat, m);
            if (type == PrimitiveType.Cylinder)
                b.Cylinder(new Vector3(0, -scale.y, 0), scale.x / 2f, scale.y * 2f, 16, -1f, true, scale.z / 2f);
            else
                b.Sphere(Vector3.zero, scale / 2f, 18, 12, null, null, new Vector2(Mathf.PI * (scale.x + scale.z) * 0.5f, Mathf.PI * scale.y * 0.5f));
            if (!collider) return null;
            if (type == PrimitiveType.Cylinder) return ColliderBox(name, m, new Vector3(scale.x, scale.y * 2f, scale.z));
            var go = new GameObject(name);
            go.transform.SetParent(colliderRoot, false);
            go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshCollider>().sharedMesh = lowSphere;
            go.isStatic = true;
            return go;
        }
        var obj = DynamicPiece(name, parent, localPos, r, scale, type == PrimitiveType.Cylinder ? unitCylinder : unitSphere, mat);
        if (collider)
        {
            if (type == PrimitiveType.Cylinder) obj.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            else obj.AddComponent<SphereCollider>().radius = 0.5f;
        }
        return obj;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true, Quaternion? rot = null)
    {
        Quaternion r = rot ?? Quaternion.identity;
        if (IsStaticParent(parent))
        {
            Matrix4x4 m = parent.localToWorldMatrix * Matrix4x4.TRS(pos, r, Vector3.one);
            var b = GeoAt(mat, m);
            Vector3 wpos = m.GetColumn(3);
            b.Box(Vector3.zero, size, 1f, wpos.y - size.y * 0.5f < 0.05f && size.y > 0.3f);
            return collider ? ColliderBox(name, m, size) : null;
        }
        var obj = DynamicPiece(name, parent, pos, r, size, unitBox, mat);
        if (collider) obj.AddComponent<BoxCollider>();
        return obj;
    }

    // Box with geometry only (no collider), always static.
    static void Visual(Vector3 worldPos, Vector3 size, Material mat, Quaternion? rot = null)
    {
        var b = GeoAt(mat, Matrix4x4.TRS(worldPos, rot ?? Quaternion.identity, Vector3.one));
        b.Box(Vector3.zero, size, 1f, true);
    }

    static GameObject DynamicPiece(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // A real object built from a procedural mesh (used for vehicles and train cars).
    static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material[] mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return go;
    }

    // ---------------- GPU instancing ----------------

    static readonly Dictionary<string, Mesh> propMeshes = new Dictionary<string, Mesh>();

    static Mesh PropMesh(string name, System.Action<MeshBuilder> build)
    {
        if (propMeshes.TryGetValue(name, out var m) && m != null) return m;
        var b = new MeshBuilder();
        build(b);
        m = SaveMesh(b.ToMesh("Prop_" + name));
        propMeshes[name] = m;
        return m;
    }

    static void Inst(Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool shadows = true)
    {
        var key = (mesh, mat, Mathf.FloorToInt(pos.x / Chunk), Mathf.FloorToInt(pos.z / Chunk), shadows);
        if (!instances.TryGetValue(key, out var list)) { list = new List<Matrix4x4>(); instances[key] = list; }
        list.Add(Matrix4x4.TRS(pos, rot, scale));
    }

    // ---------------- finishing ----------------

    static void GeoFinish(bool lightmapUVs)
    {
        var renderRoot = Group("Render", world);
        int count = 0, total = geo.Count;
        UnwrapParam.SetDefaults(out var unwrap);
        unwrap.packMargin = 0.01f;
        foreach (var kv in geo)
        {
            var (mat, cx, cz) = kv.Key;
            var b = kv.Value;
            count++;
            if (b.IsEmpty) continue;
            var mesh = b.ToMesh("W_" + mat.name + "_" + cx + "_" + cz);
            if (lightmapUVs)
            {
                EditorUtility.DisplayProgressBar("SlumShooter", "Lightmap UVs " + count + "/" + total, count / (float)total);
                Unwrapping.GenerateSecondaryUVSet(mesh, unwrap);
            }
            SaveMesh(mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(renderRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic);
            mr.receiveGI = ReceiveGI.Lightmaps;
            mr.scaleInLightmap = lightmapScale.TryGetValue(mat, out var s) ? s : 1f;
        }
        EditorUtility.ClearProgressBar();

        var instRoot = Group("Instanced", world);
        foreach (var kv in instances)
        {
            var (mesh, mat, cx, cz, shadows) = kv.Key;
            var list = kv.Value;
            var go = new GameObject("Inst_" + mesh.name + "_" + mat.name);
            go.transform.SetParent(instRoot, false);
            var ip = go.AddComponent<InstancedProps>();
            ip.mesh = mesh;
            ip.material = mat;
            ip.matrices = list.ToArray();
            ip.castShadows = shadows;
            var bounds = new Bounds(list[0].GetColumn(3), Vector3.one);
            foreach (var m in list) bounds.Encapsulate(new Bounds(m.GetColumn(3), Vector3.one * 2f));
            ip.bounds = bounds;
        }
        AssetDatabase.SaveAssets();
    }
}
