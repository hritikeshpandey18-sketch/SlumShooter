using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the whole playable slum from the Dharavi mood board: six zones around a central
// main road, procedurally modelled and textured, with the player, gang, civilians, pickups,
// train, menus, HUD, baked lighting and post-processing.
// Menu: SlumShooter > Rebuild World. Every rebuild replaces the scene (hand edits are lost).
public static partial class WorldBuilder
{
    public const string MaterialFolder = "Assets/SlumShooter/Materials";
    public const string ScenePath = "Assets/Scenes/SlumWorld.unity";
    const string OldScenePath = "Assets/Scenes/MainRoad.unity";

    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    static System.Random rng;
    static Transform world, dynamicRoot;

    [MenuItem("SlumShooter/Rebuild World (quick, no light bake)", priority = 0)]
    public static void BuildQuick() => Build(false);

    [MenuItem("SlumShooter/Rebuild World + Bake Lighting", priority = 1)]
    public static void BuildAndBake() => Build(true);

    public static void Build() => Build(true);

    public static void Build(bool bake)
    {
        var t0 = System.DateTime.Now;
        rng = new System.Random(7);
        materials.Clear();
        waterRenderers.Clear();
        Directory.CreateDirectory(MaterialFolder);
        Directory.CreateDirectory(GenFolder);
        Directory.CreateDirectory("Assets/Scenes");

        GenerateTextures();
        ConfigurePipelineAssets();
        if (MixamoSetup.HasDownloads) MixamoSetup.Run();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupLighting();
        CreateGameAssets();

        world = Group("World", null);
        dynamicRoot = Group("Dynamic", null);
        GeoBegin();

        BuildGround();
        BuildBoundary();
        BuildMainRoad();
        BuildZoneDividers();
        BuildPottersQuarter();
        BuildRecyclingYards();
        BuildWorkshopLanes();
        BuildRailwayEdge();
        BuildTowerSite();
        BuildBackdropTowers();
        BuildWires();
        BuildFairyLights();
        Physics.SyncTransforms();
        BuildWater();
        BuildScatter();

        var zones = CreateZones();
        var cam = BuildPlayer();
        BuildGang(zones);
        BuildPickups(zones);
        BuildCivilians();

        GeoFinish(bake);
        BuildProbes();
        BuildPostProcessing(cam);
        var refl = new GameObject("PlanarReflections").AddComponent<PlanarReflection>();
        refl.surfaces = waterRenderers.ToArray();

        new GameObject("GameFlow").AddComponent<GameFlow>();
        new GameObject("HUD").AddComponent<GameHUD>();
        new GameObject("MobileControls").AddComponent<MobileControls>();
        new GameObject("AmbientAudio").AddComponent<AmbientAudio>();

        ConfigureLightmapping(bake);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        if (File.Exists(OldScenePath)) AssetDatabase.DeleteAsset(OldScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[SlumShooter] World built: " + ScenePath + " in " + (System.DateTime.Now - t0).TotalSeconds.ToString("F0") + " s");

        if (bake)
        {
            BakeLighting();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();
        }
    }

    public static void BuildFromCommandLine() => Build(true);

    // ---------------- helpers ----------------

    static float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
    static bool Chance(double p) => rng.NextDouble() < p;
    static T Pick<T>(T[] items) => items[rng.Next(items.Length)];

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }

    // A general material in a flat colour with fine surface grain (or painted metal when metallic).
    static Material Mat(string hex, float smoothness = 0.12f, float metallic = 0f) =>
        metallic > 0.3f
            ? WMat("M_" + hex + "_" + Mathf.RoundToInt(smoothness * 100), "Metal", Hex(hex), 1.5f, smoothness, metallic * 0.5f)
            : WMat("C_" + hex + "_" + Mathf.RoundToInt(smoothness * 100), "Plaster", Hex(hex), 2f, smoothness, 0f, true, default, null, null, 0.5f);

    static Material LineMaterial()
    {
        string path = MaterialFolder + "/Line.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, path); }
        return m;
    }

    static Material SmokeMaterial()
    {
        string texPath = MaterialFolder + "/SmokePuff.asset";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            const int size = 64;
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
            tex.Apply();
            AssetDatabase.CreateAsset(tex, texPath);
        }
        string path = MaterialFolder + "/Smoke.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, path); }
        m.mainTexture = tex;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        if (parent != null) t.SetParent(parent, false);
        return t;
    }

    // A random spot inside an area where a person fits.
    static bool FreeSpot(Rect area, out Vector3 pos, int tries = 60)
    {
        for (int i = 0; i < tries; i++)
        {
            pos = new Vector3(R(area.xMin, area.xMax), 0.05f, R(area.yMin, area.yMax));
            if (!Physics.CheckCapsule(pos + Vector3.up * 0.75f, pos + Vector3.up * 1.6f, 0.5f, ~0, QueryTriggerInteraction.Ignore))
                return true;
        }
        pos = default;
        return false;
    }

    static Rect Area(float xMin, float zMin, float xMax, float zMax) => Rect.MinMaxRect(xMin, zMin, xMax, zMax);

    // ---------------- shacks (procedural) ----------------

    static readonly string[] WallColors = { "#C08F6C", "#CBA581", "#ABA08E", "#C2BDB2", "#958A7E", "#DCD1BC", "#86A6BE", "#C97F5A", "#E2D6B8", "#A2B59F", "#D8B962", "#B6CBC2", "#B07A9A" };
    static readonly string[] TarpColors = { "#2F7FC1", "#2F7FC1", "#2F7FC1", "#3A6FA8", "#C9673A", "#5E7A4A", "#8A8F96" };
    static readonly string[] DoorColors = { "#2E5C5A", "#6A3A2A", "#3A4A6A", "#7A2E2E", "#4A5A3A" };

    static Material RandomWall()
    {
        double r = rng.NextDouble();
        if (r < 0.5) return Plaster(Pick(WallColors));
        if (r < 0.72) return BrickM;
        if (r < 0.85) return BrickDarkM;
        return TinRustM;
    }

    // One home or shop. 'face' points out of the front wall (where the door is).
    static void Shack(Transform parent, Vector3 center, float sizeX, float sizeZ, int floors, Vector3 face, bool details = true, float shopChance = 0.18f)
    {
        const float fh = 2.8f;
        float height = floors * fh;
        face = face.normalized;
        bool alongX = Mathf.Abs(face.x) > 0.5f;
        float width = alongX ? sizeZ : sizeX, depth = alongX ? sizeX : sizeZ;
        Quaternion faceRot = Quaternion.LookRotation(face);
        Vector3 side = Vector3.Cross(face, Vector3.up);
        center.y = 0f;

        ColliderBox("Shack", Matrix4x4.TRS(center + Vector3.up * height / 2f, Quaternion.identity, Vector3.one), new Vector3(sizeX, height, sizeZ));

        // Floors, the upper ones sometimes jutting out over the lane.
        var over = new float[floors];
        Material groundMat = Chance(0.25) ? BrickM : Plaster(Pick(WallColors));
        for (int f = 0; f < floors; f++)
        {
            over[f] = f > 0 && Chance(0.35) ? R(0.25f, 0.55f) : (f > 0 ? over[f - 1] * 0.5f : 0f);
            Material m = f == 0 ? groundMat : (Chance(0.35) ? groundMat : RandomWall());
            Vector3 size = new Vector3(sizeX + Mathf.Abs(face.x) * over[f], fh, sizeZ + Mathf.Abs(face.z) * over[f]);
            Vector3 c = center + face * (over[f] / 2f);
            Visual(c + Vector3.up * (f * fh + fh / 2f), size, m);
            if (f > 0) Visual(c + Vector3.up * (f * fh), new Vector3(size.x + 0.14f, 0.14f, size.z + 0.14f), ConcreteM);
        }

        // Roof.
        float top = over[floors - 1];
        Vector3 roofC = center + face * (top / 2f) + Vector3.up * height;
        float rw = width + 0.5f, rd = depth + top + 0.5f;
        double roofKind = rng.NextDouble();
        if (roofKind < 0.42)
        {
            float slope = R(4f, 8f);
            var m = Matrix4x4.TRS(roofC + Vector3.up * 0.16f, faceRot * Quaternion.Euler(slope, 0, 0), Vector3.one);
            GeoAt(Chance(0.5) ? TinM : TinRustM, m, false).Corrugated(Vector3.zero, rw, rd, 0.025f, 0.15f);
            RoofClutter(m, rw, rd, 0.06f);
        }
        else if (roofKind < 0.75)
        {
            var m = Matrix4x4.TRS(roofC + Vector3.up * 0.34f, faceRot, Vector3.one);
            GeoAt(Tarp(Pick(TarpColors)), m, false).Sag(Vector3.zero, rw + 0.2f, rd + 0.2f, 0.22f, rng.Next(), 0.07f, 10);
            RoofClutter(m, rw, rd, -0.1f);
        }
        else
        {
            Vector3 slab = new Vector3(sizeX + Mathf.Abs(face.x) * top + 0.2f, 0.16f, sizeZ + Mathf.Abs(face.z) * top + 0.2f);
            Visual(roofC + Vector3.up * 0.08f, slab, ConcreteM);
            var parapet = Chance(0.5) ? groundMat : ConcreteM;
            Visual(roofC + Vector3.up * 0.45f + Vector3.forward * (slab.z / 2f - 0.08f), new Vector3(slab.x, 0.6f, 0.16f), parapet);
            Visual(roofC + Vector3.up * 0.45f - Vector3.forward * (slab.z / 2f - 0.08f), new Vector3(slab.x, 0.6f, 0.16f), parapet);
            Visual(roofC + Vector3.up * 0.45f + Vector3.right * (slab.x / 2f - 0.08f), new Vector3(0.16f, 0.6f, slab.z), parapet);
            Visual(roofC + Vector3.up * 0.45f - Vector3.right * (slab.x / 2f - 0.08f), new Vector3(0.16f, 0.6f, slab.z), parapet);
            if (Chance(0.65)) WaterTank(roofC + new Vector3(R(-0.6f, 0.6f), 0.16f, R(-0.6f, 0.6f)) - face * (depth * 0.2f));
            if (Chance(0.35)) SatelliteDish(roofC + Vector3.up * 0.16f + side * (width * 0.3f) + face * (depth * 0.25f));
        }

        if (!details) return;

        Vector3 front = center + face * (depth / 2f);
        Vector3 P(float along, float y, float outward) => front + side * along + Vector3.up * y + face * outward;
        float half = width / 2f;
        bool shop = Chance(shopChance) && width > 3.2f;

        if (shop)
        {
            float w = Mathf.Min(width - 0.8f, R(2.2f, 3.4f));
            float a = R(-half + w / 2f + 0.3f, half - w / 2f - 0.3f);
            float shutter = R(0.25f, 0.9f);
            Visual(P(a, 1.25f, 0.012f), new Vector3(w, 2.4f, 0.03f), InteriorM, faceRot);
            Visual(P(a, 2.45f - shutter / 2f, 0.035f), new Vector3(w, shutter, 0.04f), ShutterM, faceRot);
            Visual(P(a, 2.56f, 0.11f), new Vector3(w + 0.12f, 0.22f, 0.22f), Metal("#6E6E68"), faceRot);
            Visual(P(a, 2.45f - shutter - 0.08f, 0.06f), new Vector3(w * 0.55f, 0.045f, 0.045f), Glow("#F2F6FF", 3.2f), faceRot);
            Visual(P(a, 0.45f, 0.38f), new Vector3(w * 0.9f, 0.9f, 0.6f), WoodM, faceRot);
            for (int k = 0; k < 7; k++)
                Visual(P(a + R(-w * 0.4f, w * 0.4f), 0.97f, R(0.2f, 0.55f)), Vector3.one * R(0.12f, 0.26f),
                    Mat(Pick(new[] { "#C94F2E", "#E3B630", "#6CA04A", "#D9D2C0", "#2F7FC1", "#B23A6A" })), Quaternion.Euler(0, R(0, 90), 0));
            SignQuad(P(a, 3.02f, 0.08f), face, Mathf.Min(w + 0.4f, width - 0.2f), 0.55f, rng.Next(ProcTex.SignTexts.Length), Chance(0.45));
            if (Chance(0.6))
            {
                var am = Matrix4x4.TRS(P(a, 2.78f, 0.62f), faceRot * Quaternion.Euler(14f, 0, 0), Vector3.one);
                if (Chance(0.5)) GeoAt(TinM, am, false).Corrugated(Vector3.zero, w + 0.6f, 1.3f, 0.02f, 0.15f);
                else GeoAt(Tarp(Pick(TarpColors)), am, false).Sag(Vector3.zero, w + 0.6f, 1.4f, 0.12f, rng.Next(), 0.04f, 6);
            }
        }
        else
        {
            float a = R(-half + 0.8f, half - 0.8f);
            var frame = ConcreteM;
            Visual(P(a - 0.56f, 1.05f, 0.03f), new Vector3(0.1f, 2.2f, 0.08f), frame, faceRot);
            Visual(P(a + 0.56f, 1.05f, 0.03f), new Vector3(0.1f, 2.2f, 0.08f), frame, faceRot);
            Visual(P(a, 2.18f, 0.03f), new Vector3(1.22f, 0.12f, 0.08f), frame, faceRot);
            Visual(P(a, 1.03f, 0.025f), new Vector3(1.0f, 2.05f, 0.05f), Chance(0.5) ? WoodM : Metal(Pick(DoorColors)), faceRot);
            Visual(P(a, 0.07f, 0.35f), new Vector3(1.3f, 0.14f, 0.6f), ConcreteM, faceRot);
            if (Chance(0.4))
            {
                var am = Matrix4x4.TRS(P(a, 2.5f, 0.55f), faceRot * Quaternion.Euler(16f, 0, 0), Vector3.one);
                if (Chance(0.5)) GeoAt(Tarp(Pick(TarpColors)), am, false).Sag(Vector3.zero, 1.8f, 1.2f, 0.1f, rng.Next(), 0.04f, 6);
                else GeoAt(TinRustM, am, false).Corrugated(Vector3.zero, 1.8f, 1.1f, 0.02f, 0.15f);
            }
            if (width > 4.2f) Window(P(a > 0 ? a - 2f : a + 2f, 1.5f, 0f), face, faceRot, 0.8f, 0.8f);
        }

        // Upper-floor windows, sometimes an AC box.
        for (int f = 1; f < floors; f++)
        {
            int n = width > 4.8f ? 2 : 1;
            for (int k = 0; k < n; k++)
            {
                float al = n == 1 ? R(-half * 0.3f, half * 0.3f) : (k == 0 ? -half / 2f : half / 2f);
                Vector3 wp = P(al, f * fh + 1.45f, over[f]);
                Window(wp, face, faceRot, 1f, 1.05f);
                if (Chance(0.08)) Visual(wp - Vector3.up * 0.85f + face * 0.3f, new Vector3(0.75f, 0.45f, 0.55f), Metal("#D9D9D2"), faceRot);
            }
        }

        // Outside stairs up to the first floor.
        if (floors > 1 && width > 4f && Chance(0.3))
        {
            float start = -half + 0.2f;
            var sm = Matrix4x4.TRS(P(start, 0f, 0.6f), Quaternion.LookRotation(side), Vector3.one);
            GeoAt(ConcreteM, sm).Stairs(Vector3.zero, 0.9f, fh, 3.3f, 14);
            float angle = Mathf.Atan2(fh, 3.3f) * Mathf.Rad2Deg;
            ColliderBox("Stairs", sm * Matrix4x4.TRS(new Vector3(0, fh / 2f - 0.1f, 1.65f), Quaternion.Euler(-angle, 0, 0), Vector3.one),
                new Vector3(0.9f, 0.2f, Mathf.Sqrt(fh * fh + 3.3f * 3.3f)));
            Vector3 landing = P(start + 3.3f + 0.5f, fh - 0.06f, 0.6f);
            Visual(landing, new Vector3(1f, 0.12f, 1f), ConcreteM);
            ColliderBox("Landing", Matrix4x4.TRS(landing, Quaternion.identity, Vector3.one), new Vector3(1f, 0.12f, 1f));
            var rail = Metal("#2E5C5A");
            var rm = sm * Matrix4x4.TRS(new Vector3(0.45f, fh / 2f + 0.9f, 1.65f), Quaternion.Euler(-angle, 0, 0), Vector3.one);
            GeoAt(rail, rm).Box(Vector3.zero, new Vector3(0.04f, 0.04f, Mathf.Sqrt(fh * fh + 3.3f * 3.3f)));
        }

        // Small things by the door.
        if (Chance(0.3)) Drum(P(R(-half + 0.4f, half - 0.4f), 0f, 0.45f), Chance(0.7) ? "#2F6FB8" : "#2E2E2E", 0.3f, 0.9f);
        if (Chance(0.1)) Drum(P(R(-half + 0.4f, half - 0.4f), 0f, 0.35f), "#B8231E", 0.15f, 0.6f);
        Visual(P(half - 0.35f, 2.1f, 0.06f), new Vector3(0.3f, 0.4f, 0.14f), Metal("#8E8E88"), faceRot);
        if (Chance(0.2))
        {
            var line = LineMaterial();
            Vector3 a1 = P(-half + 0.3f, 2.45f, 0.6f), b1 = P(half - 0.3f, 2.45f, 0.6f);
            Wire(parent, line, a1, b1, 0.12f, new Color(0.15f, 0.15f, 0.15f), 0.012f);
            int count = Mathf.Max(2, (int)(width / 0.9f));
            for (int k = 0; k < count; k++)
            {
                Vector3 p = Vector3.Lerp(a1, b1, (k + 0.5f) / count) - Vector3.up * (0.4f + 0.12f * Mathf.Sin((k + 0.5f) / count * Mathf.PI));
                Visual(p, new Vector3(R(0.4f, 0.7f), R(0.5f, 0.8f), 0.02f), Tarp(Pick(new[] { "#C94F2E", "#E3B630", "#2F7FC1", "#D9D2C0", "#B23A6A", "#3E8E3A" })), faceRot);
            }
        }
    }

    static void Window(Vector3 wp, Vector3 face, Quaternion faceRot, float w, float h)
    {
        Vector3 side = Vector3.Cross(face, Vector3.up);
        Visual(wp + face * 0.03f, new Vector3(w + 0.14f, h + 0.14f, 0.06f), Chance(0.5) ? Plaster("#E8E2D6") : Metal("#2E5C5A"), faceRot);
        Visual(wp + face * 0.065f, new Vector3(w, h, 0.02f), GlassM, faceRot);
        var bars = Metal("#2B3A3A");
        for (int k = -2; k <= 2; k++) Visual(wp + face * 0.09f + side * (k * w / 5f), new Vector3(0.022f, h, 0.022f), bars);
        if (Chance(0.3))
        {
            var shutter = Chance(0.5) ? WoodM : Metal(Pick(DoorColors));
            Visual(wp + face * 0.2f + side * (w / 2f + 0.2f), new Vector3(0.45f, h, 0.03f), shutter, faceRot * Quaternion.Euler(0, 60f, 0));
            Visual(wp + face * 0.2f - side * (w / 2f + 0.2f), new Vector3(0.45f, h, 0.03f), shutter, faceRot * Quaternion.Euler(0, -60f, 0));
        }
    }

    // Lit or unlit shop sign facing 'face', using one row of the sign atlas.
    static void SignQuad(Vector3 center, Vector3 face, float w, float h, int row, bool glow)
    {
        Vector3 sr = Vector3.Cross(face, Vector3.up);
        Visual(center - face * 0.03f, new Vector3(w + 0.08f, h + 0.08f, 0.05f), Metal("#2A2A2A"), Quaternion.LookRotation(face));
        var b = Geo(glow ? SignsGlowM : SignsM, center);
        Vector3 up = Vector3.up * h / 2f, rr = sr * w / 2f;
        float v0 = row / 8f + 0.004f, v1 = (row + 1) / 8f - 0.004f;
        b.Quad(center - rr - up, center - rr + up, center + rr + up, center + rr - up, new Vector2(0, v0), new Vector2(0, v1), new Vector2(1, v1), new Vector2(1, v0));
        lightmapScale[glow ? SignsGlowM : SignsM] = 0.3f;
    }

    static void RoofClutter(Matrix4x4 sheet, float w, float d, float yOff)
    {
        Mesh tyre = PropMesh("Tyre", b => b.Torus(Vector3.zero, 0.26f, 0.1f, 14, 6));
        Mesh brick = PropMesh("Brick", b => b.Box(Vector3.zero, new Vector3(0.23f, 0.075f, 0.11f), 4f));
        int n = rng.Next(2, 6);
        for (int i = 0; i < n; i++)
        {
            Vector3 local = new Vector3(R(-w * 0.4f, w * 0.4f), 0.08f + yOff, R(-d * 0.4f, d * 0.4f));
            Vector3 p = sheet.MultiplyPoint3x4(local);
            Quaternion r = sheet.rotation * Quaternion.Euler(0, R(0, 360), 0);
            if (Chance(0.5)) Inst(tyre, RubberM, p + Vector3.up * 0.05f, r, Vector3.one);
            else for (int k = 0; k < 3; k++) Inst(brick, BrickM, p + Vector3.up * (0.04f + k * 0.075f), r * Quaternion.Euler(0, k * 90f, 0), Vector3.one);
        }
    }

    // Black plastic water tank, the kind on every roof.
    static void WaterTank(Vector3 bottom)
    {
        var m = WMat("Tank", "Metal", Hex("#202022"), 1f, 0.35f);
        var b = GeoAt(m, Matrix4x4.TRS(bottom, Quaternion.identity, Vector3.one));
        b.Cylinder(Vector3.zero, 0.55f, 1.15f, 16);
        b.Cylinder(new Vector3(0, 1.15f, 0), 0.5f, 0.12f, 16, 0.25f);
        b.Torus(new Vector3(0, 0.38f, 0), 0.55f, 0.025f, 18, 4);
        b.Torus(new Vector3(0, 0.78f, 0), 0.55f, 0.025f, 18, 4);
        ColliderBox("Tank", Matrix4x4.TRS(bottom + Vector3.up * 0.6f, Quaternion.identity, Vector3.one), new Vector3(1.1f, 1.2f, 1.1f));
    }

    static void SatelliteDish(Vector3 bottom)
    {
        var m = Metal("#D8D8D2", 0.5f);
        var b = GeoAt(m, Matrix4x4.TRS(bottom, Quaternion.Euler(0, R(140, 220), 0), Vector3.one), false);
        b.Cylinder(Vector3.zero, 0.03f, 0.9f, 6);
        b.Matrix = b.Matrix * Matrix4x4.TRS(new Vector3(0, 1.0f, 0.05f), Quaternion.Euler(-25f, 0, 0), Vector3.one);
        b.Sphere(new Vector3(0, 0, -0.32f), new Vector3(0.36f, 0.36f, 0.36f), 14, 10, null, d => d.z > 0.75f);
        b.CylinderBetween(new Vector3(0, 0, 0.05f), new Vector3(0, -0.05f, 0.4f), 0.012f, 5);
    }

    static void Drum(Vector3 bottom, string hex, float r, float h)
    {
        var b = GeoAt(WMat("Plastic" + hex, "Tarp", Hex(hex), 0.8f, 0.4f), Matrix4x4.TRS(bottom, Quaternion.identity, Vector3.one));
        b.Cylinder(Vector3.zero, r, h, 14);
        b.Torus(new Vector3(0, h * 0.33f, 0), r, 0.012f, 14, 4);
        b.Torus(new Vector3(0, h * 0.66f, 0), r, 0.012f, 14, 4);
        ColliderBox("Drum", Matrix4x4.TRS(bottom + Vector3.up * h / 2f, Quaternion.identity, Vector3.one), new Vector3(r * 2f, h, r * 2f));
    }

    static void SackPile(Transform parent, Vector3 center, int count, float spread)
    {
        var pile = Group("SackPile", parent);
        pile.localPosition = center;
        for (int s = 0; s < count; s++)
            Prim(PrimitiveType.Sphere, "Sack", pile, new Vector3(R(-spread, spread), R(0.3f, 0.9f), R(-spread, spread)),
                new Vector3(R(0.8f, 1.3f), R(0.6f, 0.9f), R(0.8f, 1.2f)), Sack(Chance(0.5) ? "#F2EFE6" : "#DCD5C4"));
    }

    // ---------------- auto-rickshaw (procedural model) ----------------

    static Mesh autoMesh;
    static Material[] autoMats;

    static void BuildAutoModel()
    {
        var b = new MeshBuilder();
        const int Green = 0, Yellow = 1, Black = 2, Chrome = 3, Glass = 4, Lamp = 5;
        b.SetSubmesh(Lamp);

        b.SetSubmesh(Green);
        b.Box(new Vector3(0, 0.62f, -0.45f), new Vector3(1.34f, 0.52f, 1.5f), 2f);
        var saved = b.Matrix;
        b.Matrix = Matrix4x4.TRS(new Vector3(0, 0.66f, 0f), Quaternion.Euler(90f, 0, 0), Vector3.one);
        b.Loft(new[] { new MeshBuilder.Ring(0.25f, 0.66f, 0.3f), new MeshBuilder.Ring(0.8f, 0.52f, 0.3f), new MeshBuilder.Ring(1.18f, 0.3f, 0.25f), new MeshBuilder.Ring(1.28f, 0.18f, 0.16f) }, 14, false, true, 2f);
        b.Matrix = saved;
        b.Box(new Vector3(0, 1.0f, 0.6f), new Vector3(1.1f, 0.2f, 0.26f), 2f);
        b.Box(new Vector3(0, 0.52f, 1.06f), new Vector3(0.24f, 0.04f, 0.5f));

        b.SetSubmesh(Yellow);
        b.Sphere(new Vector3(0, 1.42f, -0.3f), new Vector3(0.7f, 0.36f, 1.08f), 18, 10, null, d => d.y > -0.08f);
        b.Box(new Vector3(0, 1.41f, -0.3f), new Vector3(1.4f, 0.06f, 2.14f));

        b.SetSubmesh(Black);
        b.Box(new Vector3(-0.67f, 1.12f, -0.78f), new Vector3(0.02f, 0.56f, 1.0f));
        b.Box(new Vector3(0.67f, 1.12f, -0.78f), new Vector3(0.02f, 0.56f, 1.0f));
        b.Box(new Vector3(0, 1.12f, -1.34f), new Vector3(1.34f, 0.56f, 0.02f));
        b.Box(new Vector3(-0.56f, 1.2f, 0.66f), new Vector3(0.05f, 0.44f, 0.05f));
        b.Box(new Vector3(0.56f, 1.2f, 0.66f), new Vector3(0.05f, 0.44f, 0.05f));
        b.Box(new Vector3(0, 0.95f, 0.15f), new Vector3(0.5f, 0.1f, 0.42f));
        b.Box(new Vector3(0, 0.92f, -0.78f), new Vector3(1.2f, 0.12f, 0.5f));
        b.Box(new Vector3(0, 1.15f, -1.05f), new Vector3(1.2f, 0.4f, 0.1f));
        Vector3[] wheels = { new Vector3(0, 0.27f, 1.05f), new Vector3(-0.64f, 0.27f, -0.85f), new Vector3(0.64f, 0.27f, -0.85f) };
        foreach (var w in wheels)
        {
            b.Matrix = Matrix4x4.TRS(w, Quaternion.Euler(0, 0, 90f), Vector3.one);
            b.Torus(Vector3.zero, 0.19f, 0.08f, 16, 6);
            b.Matrix = saved;
        }

        b.SetSubmesh(Chrome);
        foreach (var w in wheels) b.CylinderBetween(w + new Vector3(-0.06f, 0, 0), w + new Vector3(0.06f, 0, 0), 0.11f, 10);
        b.CylinderBetween(new Vector3(-0.32f, 1.08f, 0.5f), new Vector3(0.32f, 1.08f, 0.5f), 0.015f, 6);
        b.Box(new Vector3(0, 0.42f, -1.25f), new Vector3(1.3f, 0.06f, 0.06f));
        b.CylinderBetween(new Vector3(0, 0.98f, 1.1f), new Vector3(0, 0.98f, 1.22f), 0.09f, 12);

        b.SetSubmesh(Glass);
        b.Box(new Vector3(0, 1.28f, 0.68f), new Vector3(1.04f, 0.42f, 0.015f), Quaternion.Euler(-10f, 0, 0));

        b.SetSubmesh(Lamp);
        b.CylinderBetween(new Vector3(0, 0.98f, 1.215f), new Vector3(0, 0.98f, 1.235f), 0.075f, 12);

        autoMesh = SaveMesh(b.ToMesh("AutoRickshaw"));
        autoMats = new[]
        {
            Metal("#3E8E3A", 0.55f), Metal("#E3C23A", 0.5f), RubberM,
            WMat("Chrome", null, Hex("#D0D0D0"), 1f, 0.85f, 1f, false), GlassM, Glow("#FFF4D6", 3f)
        };
    }

    static void AutoRickshaw(Vector3 pos, float yaw)
    {
        if (autoMesh == null || !AssetDatabase.Contains(autoMesh)) BuildAutoModel();
        var root = Group("AutoRickshaw", dynamicRoot);
        root.localPosition = pos;
        root.localRotation = Quaternion.Euler(0f, yaw, 0f);
        MeshObject("Body", root, autoMesh, autoMats);
        var body = root.gameObject.AddComponent<BoxCollider>();
        body.center = new Vector3(0, 0.72f, 0f);
        body.size = new Vector3(1.36f, 0.95f, 2.6f);
        var top = root.gameObject.AddComponent<BoxCollider>();
        top.center = new Vector3(0, 1.45f, -0.3f);
        top.size = new Vector3(1.38f, 0.55f, 2.1f);
        root.gameObject.AddComponent<Rigidbody>();
        root.gameObject.AddComponent<Vehicle>();
    }

    // ---------------- world basics ----------------

    static void CreateGameAssets()
    {
        var ga = new GameObject("GameAssets").AddComponent<GameAssets>();
        ga.baseMaterial = WMat("CharacterBase", null, Color.white, 1f, 0.2f, 0f, false);
        ga.lineMaterial = LineMaterial();
        ga.flashMaterial = FlashMaterial();
        ga.waterMaterial = WaterMaterial();
        ga.smokeMaterial = SmokeMaterial();
        // Keep one emissive and one textured Lit variant in the build for runtime materials.
        Glow("#FFFFFF", 1f);
    }

    static void BuildGround()
    {
        var g = Group("Ground", world);
        Box("Dirt", g, new Vector3(0, -0.5f, 40), new Vector3(250, 1, 340), DirtM);
        lightmapScale[DirtM] = 0.35f;
        var outer = WMat("DirtOuter", "Dirt", Color.white, 5f, 0.05f);
        lightmapScale[outer] = 0.02f;
        Box("DirtN", g, new Vector3(0, -0.5f, 360), new Vector3(800, 1, 300), outer, false);
        Box("DirtS", g, new Vector3(0, -0.5f, -280), new Vector3(800, 1, 300), outer, false);
        Box("DirtE", g, new Vector3(275, -0.5f, 40), new Vector3(300, 1, 340), outer, false);
        Box("DirtW", g, new Vector3(-275, -0.5f, 40), new Vector3(300, 1, 340), outer, false);

        Box("MainRoad", g, new Vector3(0, 0.01f, -2), new Vector3(12, 0.02f, 232), RoadM, false);
        lightmapScale[RoadM] = 0.5f;
        foreach (float x in new[] { -6.3f, 6.3f })
        {
            Box("GutterKerbIn", g, new Vector3(x - Mathf.Sign(x) * 0.31f, 0.03f, -2), new Vector3(0.12f, 0.06f, 232), ConcreteM, false);
            Box("GutterKerbOut", g, new Vector3(x + Mathf.Sign(x) * 0.31f, 0.03f, -2), new Vector3(0.12f, 0.06f, 232), ConcreteM, false);
            Box("GutterBed", g, new Vector3(x, 0.012f, -2), new Vector3(0.5f, 0.02f, 232), Concrete("#4A4538"), false);
        }
        foreach (float z in CrossLanes)
            Box("CrossLane", g, new Vector3(0, 0.014f, z), new Vector3(232, 0.02f, 5f), LaneM, false);
        lightmapScale[LaneM] = 0.5f;
    }

    static void BuildBoundary()
    {
        var b = Group("BoundaryWall", world);
        const float h = 4f, minX = -117f, maxX = 117f, minZ = -121f, maxZ = 201f;
        Box("WallSouth", b, new Vector3(0, h / 2, minZ), new Vector3(maxX - minX + 2, h, 1f), BrickDarkM);
        Box("WallNorth", b, new Vector3(0, h / 2, maxZ), new Vector3(maxX - minX + 2, h, 1f), BrickDarkM);
        Box("WallWest", b, new Vector3(minX, h / 2, (minZ + maxZ) / 2), new Vector3(1f, h, maxZ - minZ), BrickDarkM);
        Box("WallEast", b, new Vector3(maxX, h / 2, (minZ + maxZ) / 2), new Vector3(1f, h, maxZ - minZ), BrickDarkM);
        Box("CopingS", b, new Vector3(0, h + 0.06f, minZ), new Vector3(maxX - minX + 2.2f, 0.12f, 1.2f), ConcreteM, false);
        Box("CopingN", b, new Vector3(0, h + 0.06f, maxZ), new Vector3(maxX - minX + 2.2f, 0.12f, 1.2f), ConcreteM, false);
        Box("CopingW", b, new Vector3(minX, h + 0.06f, (minZ + maxZ) / 2), new Vector3(1.2f, 0.12f, maxZ - minZ), ConcreteM, false);
        Box("CopingE", b, new Vector3(maxX, h + 0.06f, (minZ + maxZ) / 2), new Vector3(1.2f, 0.12f, maxZ - minZ), ConcreteM, false);
    }

    static void BuildBackdropTowers()
    {
        // The rich city, always visible just beyond the slum.
        var towers = Group("CityTowers", world);
        string[] tints = { "#C9D2D8", "#B8C4CC", "#D6D2C8", "#AFC0C8" };
        for (int i = 0; i < 28; i++)
        {
            float x, z;
            int sideIdx = i % 3;
            if (sideIdx == 0) { x = R(-180f, 180f); z = R(230f, 330f); }
            else { x = (sideIdx == 1 ? -1 : 1) * R(140f, 220f); z = R(-120f, 260f); }
            float w = R(18f, 30f), h = R(50f, 130f);
            var m = Chance(0.7) ? FacadeM(Pick(tints)) : Concrete("#C4CDD3");
            lightmapScale[m] = 0.03f;
            Box("Tower", towers, new Vector3(x, h / 2f, z), new Vector3(w, h, w), m, false);
            Box("Crown", towers, new Vector3(x, h + 1.5f, z), new Vector3(w * 0.6f, 3f, w * 0.6f), Concrete("#C4CDD3"), false);
            if (Chance(0.4)) Box("Mast", towers, new Vector3(x, h + 8f, z), new Vector3(0.4f, 12f, 0.4f), Metal("#9A9A9A"), false);
        }
    }

    static void BuildWires()
    {
        var wires = Group("OverheadWires", world);
        var mat = LineMaterial();
        for (int i = 0; i < 26; i++)
        {
            float z1 = R(-105f, 105f), z2 = z1 + R(-12f, 12f);
            Wire(wires, mat, new Vector3(-7f, R(5.5f, 8f), z1), new Vector3(7f, R(5.5f, 8f), z2), R(0.6f, 1.6f), new Color(0.1f, 0.1f, 0.1f));
        }
    }

    static Vector3 WirePoint(Vector3 a, Vector3 b, float sag, float t)
    {
        var pt = Vector3.Lerp(a, b, t);
        pt.y -= Mathf.Sin(t * Mathf.PI) * sag;
        return pt;
    }

    static void Wire(Transform parent, Material mat, Vector3 a, Vector3 b, float sag, Color color, float width = 0.025f)
    {
        var go = new GameObject("Wire");
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.startColor = lr.endColor = color;
        lr.startWidth = lr.endWidth = width;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        const int points = 12;
        lr.positionCount = points;
        for (int p = 0; p < points; p++) lr.SetPosition(p, WirePoint(a, b, sag, p / (float)(points - 1)));
    }

    // ---------------- characters ----------------

    static GameObject Character(string name, Vector3 position, float yaw, CharacterLook look, float maxHealth, bool armed, Transform parent = null)
    {
        var root = new GameObject(name);
        if (parent != null) root.transform.SetParent(parent, true);
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        float h = look.height;
        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f * h;
        cc.radius = 0.35f * Mathf.Max(1f, h * (0.9f + look.build * 0.2f));
        cc.center = new Vector3(0f, 0.9f * h, 0f);
        cc.slopeLimit = 50f;
        cc.stepOffset = 0.4f;

        root.AddComponent<Health>().maxHealth = maxHealth;

        var rig = root.AddComponent<CharacterRig>();
        rig.look = look;
        rig.armed = armed;

        if (armed)
        {
            var holder = new GameObject("Weapons").transform;
            holder.SetParent(root.transform, false);
            holder.localPosition = new Vector3(0.25f * h, 1.35f * h, 0.5f * h);
            rig.weaponHolder = holder;
        }
        return root;
    }

    static Camera BuildPlayer()
    {
        var player = Character("Player", new Vector3(0f, 0.05f, -108f), 0f, CharacterLook.Player(), 150f, true);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 700f;
        cam.fieldOfView = 60f;
        camGo.AddComponent<AudioListener>();
        camGo.transform.position = player.transform.position + new Vector3(0.7f, 2f, -3.8f);
        camGo.AddComponent<ThirdPersonCamera>().target = player.transform;

        player.AddComponent<PlayerController>().cameraTransform = camGo.transform;
        var shooter = player.AddComponent<PlayerShooter>();
        shooter.cam = cam;
        shooter.startingWeapons = new[] { WeaponType.Pistol };
        return cam;
    }

    static EnemyAI GangMember(Zone zone, Vector3 pos, Transform parent, EnemyKind kind)
    {
        var look = CharacterLook.Enemy(kind, rng);
        var enemy = Character(EnemyAI.TitleFor(kind), pos, R(0f, 360f), look, EnemyAI.HealthFor(kind), true, parent);
        var ai = enemy.AddComponent<EnemyAI>();
        ai.zone = zone;
        ai.ApplyKind(kind);
        return ai;
    }
}
