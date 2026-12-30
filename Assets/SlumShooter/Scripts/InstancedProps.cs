using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Draws many copies of one small mesh (pebbles, litter, bricks, roof tyres, fairy-light
// bulbs, rail sleepers...) with GPU instancing. The copies are sorted into 24 m cells at
// start; each frame only the cells that are near the camera and inside its view are drawn,
// for the main camera only (not the puddle-reflection camera).
public class InstancedProps : MonoBehaviour
{
    public Mesh mesh;
    public Material material;
    public Matrix4x4[] matrices;
    public Bounds bounds;
    public bool castShadows = true;
    public float drawDistance = 140f;

    const float CellSize = 24f;
    const int Batch = 511;

    class Cell { public Bounds bounds; public Matrix4x4[] m; }
    Cell[] cells;
    RenderParams rp;
    bool shadowsOn;

    void Start()
    {
        if (mesh == null || material == null || matrices == null || matrices.Length == 0) { enabled = false; return; }
        if (!material.enableInstancing) material.enableInstancing = true;

        var map = new Dictionary<Vector2Int, List<Matrix4x4>>();
        foreach (var m in matrices)
        {
            Vector3 p = m.GetColumn(3);
            var key = new Vector2Int(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
            if (!map.TryGetValue(key, out var list)) map[key] = list = new List<Matrix4x4>();
            list.Add(m);
        }
        var result = new List<Cell>();
        foreach (var list in map.Values)
            for (int start = 0; start < list.Count; start += Batch)
            {
                int n = Mathf.Min(Batch, list.Count - start);
                var arr = list.GetRange(start, n).ToArray();
                var b = new Bounds(arr[0].GetColumn(3), Vector3.one * 2f);
                foreach (var m in arr) b.Encapsulate(new Bounds(m.GetColumn(3), Vector3.one * 2f));
                result.Add(new Cell { bounds = b, m = arr });
            }
        cells = result.ToArray();
        rp = new RenderParams(material) { receiveShadows = true, lightProbeUsage = LightProbeUsage.BlendProbes };
        SetShadows();
    }

    void SetShadows()
    {
        shadowsOn = castShadows && GraphicsQuality.PropShadows;
        rp.shadowCastingMode = shadowsOn ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }

    // One shared loop draws every InstancedProps in the scene. (Each one running its own
    // Update cost ~9 ms a frame with 650 of them, mostly recomputing the same camera planes.)
    static readonly List<InstancedProps> all = new List<InstancedProps>();
    void OnEnable() { all.Add(this); Driver.Ensure(); }
    void OnDisable() => all.Remove(this);

    static readonly Plane[] sharedPlanes = new Plane[6];

    static void DrawAll()
    {
        var cam = Camera.main;
        if (cam == null) return;
        GeometryUtility.CalculateFrustumPlanes(cam, sharedPlanes);
        Vector3 cp = cam.transform.position;
        float scale = GraphicsQuality.DrawDistanceScale;
        bool propShadows = GraphicsQuality.PropShadows;
        for (int i = 0; i < all.Count; i++) all[i].Draw(cam, cp, scale, propShadows);
    }

    void Draw(Camera c, Vector3 cp, float scale, bool propShadows)
    {
        if (cells == null) return;
        float maxD = drawDistance * scale;
        float maxD2 = maxD * maxD;
        if (bounds.SqrDistance(cp) > maxD2) return;
        if (shadowsOn != (castShadows && propShadows)) SetShadows();
        rp.camera = c;
        for (int k = 0; k < cells.Length; k++)
        {
            var cell = cells[k];
            if (cell.bounds.SqrDistance(cp) > maxD2) continue;
            var test = cell.bounds;
            if (shadowsOn) test.Expand(12f);
            if (!GeometryUtility.TestPlanesAABB(sharedPlanes, test)) continue;
            rp.worldBounds = cell.bounds;
            Graphics.RenderMeshInstanced(rp, mesh, 0, cell.m);
        }
    }

    class Driver : MonoBehaviour
    {
        static Driver instance;
        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("InstancedPropsDriver") { hideFlags = HideFlags.HideAndDontSave };
            instance = go.AddComponent<Driver>();
        }
        void Update() => DrawAll();
    }
}
