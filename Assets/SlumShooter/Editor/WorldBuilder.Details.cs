using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Finishing touches: reflective puddles and gutters, fairy lights over the main road,
// thousands of instanced stones, litter, bricks and weeds, glowing kilns, bamboo
// scaffolding and warning lights on the tower site, the developer's hoarding and the train.
public static partial class WorldBuilder
{
    static readonly List<Renderer> waterRenderers = new List<Renderer>();
    const float WaterY = 0.035f;

    // ---------------- water ----------------

    static void BuildWater()
    {
        var b = new MeshBuilder();
        // gutters along the main road, broken where the cross lanes pass over them
        foreach (float x in new[] { -6.3f, 6.3f })
        {
            float z = -117f;
            foreach (float lane in new[] { -55f, 55f, 115f })
            {
                float z1 = lane - 2.6f;
                if (z1 > z) b.Face(new Vector3(x, WaterY, (z + z1) / 2f), Vector3.up, Vector3.forward, 0.19f, (z1 - z) / 2f);
                z = lane + 2.6f;
            }
        }
        void Puddles(Rect area, int count, float rMin, float rMax)
        {
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(R(area.xMin, area.xMax), WaterY, R(area.yMin, area.yMax));
                if (Physics.CheckSphere(p + Vector3.up * 0.3f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float r = R(rMin, rMax);
                b.Blob(p, r, rng.Next(), 18, 0.35f, r * R(0.5f, 1f));
            }
        }
        Puddles(Area(-5f, -112f, 5f, 112f), 22, 0.5f, 2f);
        Puddles(Area(-110f, -56.5f, 110f, -53.5f), 8, 0.4f, 1.2f);
        Puddles(Area(-110f, 53.5f, 110f, 56.5f), 8, 0.4f, 1.2f);
        Puddles(AreaOf(ZoneDefs[2], 10f), 10, 0.6f, 2.4f);
        Puddles(Area(40f, -110f, TrackX - 8f, -16f), 8, 0.5f, 1.8f);
        Puddles(AreaOf(ZoneDefs[5], 6f), 10, 0.8f, 3f);
        Puddles(AreaOf(ZoneDefs[3], 3f), 10, 0.3f, 0.9f);

        var go = new GameObject("Water");
        go.transform.SetParent(world, false);
        go.layer = 4; // Water: hidden from the reflection camera
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(b.ToMesh("Water", false));
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = WaterMaterial();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveGI = ReceiveGI.LightProbes;
        waterRenderers.Add(mr);
    }

    // ---------------- fairy lights ----------------

    static void BuildFairyLights()
    {
        var parent = Group("FairyLights", world);
        Mesh bulb = PropMesh("Bulb", b => b.Sphere(Vector3.zero, Vector3.one * 0.04f, 6, 4));
        Material[] colors = { Glow("#FF4A3A", 6f), Glow("#FFD23A", 5f), Glow("#4AFF6A", 4.5f), Glow("#4A8BFF", 6f), Glow("#FF5AD2", 5f) };
        var line = LineMaterial();
        for (int i = 0; i < 20; i++)
        {
            float z = R(-100f, 104f);
            if (InCrossLane(z - 3f, z + 3f)) continue;
            Vector3 a = new Vector3(-6.9f, R(4.6f, 6.4f), z), c = new Vector3(6.9f, R(4.6f, 6.4f), z + R(-7f, 7f));
            float sag = R(0.5f, 1.2f);
            Wire(parent, line, a, c, sag, new Color(0.08f, 0.08f, 0.08f), 0.012f);
            int n = Mathf.RoundToInt(Vector3.Distance(a, c) / 0.42f);
            int offset = rng.Next(colors.Length);
            for (int k = 1; k < n; k++)
                Inst(bulb, colors[(k + offset) % colors.Length], WirePoint(a, c, sag, k / (float)n) - Vector3.up * 0.05f, Quaternion.identity, Vector3.one, false);
        }
    }

    // ---------------- scattered props (GPU instanced) ----------------

    static void BuildScatter()
    {
        Mesh rock = PropMesh("Rock", b => b.Sphere(Vector3.zero, new Vector3(0.12f, 0.07f, 0.1f), 7, 5,
            d => d * (0.75f + 0.5f * Mathf.PerlinNoise(d.x * 2.3f + 5.1f, d.z * 2.7f + d.y * 1.3f + 2.2f))));
        Mesh litter = PropMesh("Litter", b => b.Box(Vector3.zero, new Vector3(0.18f, 0.012f, 0.11f), 4f));
        Mesh can = PropMesh("Bottle", b => b.Cylinder(Vector3.zero, 0.035f, 0.22f, 8, 0.02f));
        Mesh brick = PropMesh("Brick", b => b.Box(Vector3.zero, new Vector3(0.23f, 0.075f, 0.11f), 4f));
        Mesh weed = PropMesh("Weed", b =>
        {
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f;
                b.Cylinder(new Vector3(Mathf.Cos(a) * 0.05f, 0, Mathf.Sin(a) * 0.05f), 0.025f, 0.22f + (k % 3) * 0.08f, 5, 0.002f, false);
            }
        });
        Material[] plastics =
        {
            WMat("Litter_R", "Tarp", Hex("#D94A3A"), 0.5f, 0.35f), WMat("Litter_B", "Tarp", Hex("#3A7AD9"), 0.5f, 0.35f),
            WMat("Litter_W", "Tarp", Hex("#ECE8DE"), 0.5f, 0.35f), WMat("Litter_G", "Tarp", Hex("#3AA84A"), 0.5f, 0.35f),
            WMat("Litter_Y", "Tarp", Hex("#E8C43A"), 0.5f, 0.35f), WMat("Litter_K", "Tarp", Hex("#222222"), 0.5f, 0.35f),
        };
        var weedMat = WMat("Weed", null, Hex("#5C7A3A"), 1f, 0.2f, 0f, false);
        var bottleMat = WMat("BottleGlass", null, Hex("#3D6B4A"), 1f, 0.9f, 0f, false);

        bool Free(Vector3 p, float r) => !Physics.CheckSphere(p + Vector3.up * (r + 0.02f), r, ~0, QueryTriggerInteraction.Ignore);
        Vector3 Anywhere() => new Vector3(R(-115f, 115f), 0f, R(-119f, 199f));

        for (int i = 0; i < 3800; i++)
        {
            var p = Anywhere();
            if (!Free(p, 0.12f)) continue;
            float s = R(0.5f, 1.9f);
            Inst(rock, StoneM, p + Vector3.up * 0.02f * s, Quaternion.Euler(R(-10, 10), R(0, 360), R(-10, 10)), Vector3.one * s, s > 1.2f);
        }
        for (int i = 0; i < 2600; i++)
        {
            var p = Chance(0.5) ? new Vector3(R(-7f, 7f), 0.03f, R(-115f, 115f)) : Anywhere() + Vector3.up * 0.01f;
            if (!Free(p, 0.1f)) continue;
            if (Chance(0.15)) Inst(can, bottleMat, p + Vector3.up * 0.035f, Quaternion.Euler(0, R(0, 360), 90f), Vector3.one, false);
            else Inst(litter, Pick(plastics), p, Quaternion.Euler(R(-8, 8), R(0, 360), R(-8, 8)), new Vector3(R(0.5f, 1.4f), 1f, R(0.5f, 1.4f)), false);
        }
        for (int i = 0; i < 500; i++)
        {
            var p = Chance(0.5) ? new Vector3((Chance(0.5) ? -1 : 1) * R(6.8f, 8f), 0f, R(-112f, 112f)) : Anywhere();
            if (!Free(p, 0.1f)) continue;
            Inst(brick, BrickM, p + Vector3.up * 0.038f, Quaternion.Euler(0, R(0, 360), Chance(0.2) ? 90f : 0f), Vector3.one);
        }
        for (int i = 0; i < 1400; i++)
        {
            Vector3 p;
            double k = rng.NextDouble();
            if (k < 0.3) p = new Vector3(TrackX + (Chance(0.5) ? -1 : 1) * R(2.6f, 4.5f), 0f, R(-118f, -12f));
            else if (k < 0.55) p = new Vector3((Chance(0.5) ? -1 : 1) * R(114.5f, 116.3f), 0f, R(-119f, 199f));
            else if (k < 0.75) p = new Vector3(R(-115f, 115f), 0f, Chance(0.5) ? R(-120.3f, -118.5f) : R(198.5f, 200.3f));
            else p = Anywhere();
            if (!Free(p, 0.1f)) continue;
            Inst(weed, weedMat, p, Quaternion.Euler(0, R(0, 360), 0), Vector3.one * R(0.7f, 1.8f), false);
        }
    }

    // ---------------- kilns ----------------

    static void KilnGlow(Transform kiln)
    {
        Vector3 p = kiln.position;
        Box("Mouth", kiln, new Vector3(0, 0.5f, 1.68f), new Vector3(0.9f, 0.8f, 0.1f), Mat("#2A201A"), false);
        Box("Fire", kiln, new Vector3(0, 0.45f, 1.735f), new Vector3(0.68f, 0.56f, 0.02f), Glow("#FF6A1A", 7f), false);
        var light = new GameObject("KilnLight").AddComponent<Light>();
        light.transform.SetParent(kiln, false);
        light.transform.localPosition = new Vector3(0, 0.6f, 2.3f);
        light.type = LightType.Point;
        light.color = Hex("#FF8A3A");
        light.range = 7f;
        light.intensity = 3f;
        light.lightmapBakeType = LightmapBakeType.Baked;
        light.shadows = LightShadows.Soft;
    }

    // ---------------- tower site extras ----------------

    static void TowerSiteExtras(float fenceZ)
    {
        // The developer's hoardings facing the slum.
        foreach (float x in new[] { -34f, -18f, 18f, 34f })
        {
            Vector3 c = new Vector3(x, 1.75f, fenceZ - 0.12f);
            var b = Geo(HoardingM, c);
            Vector3 sr = Vector3.Cross(Vector3.back, Vector3.up) * 6f, up = Vector3.up * 0.75f;
            b.Quad(c - sr - up, c - sr + up, c + sr + up, c + sr - up, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
        }

        // Bamboo scaffolding on the tower's south face.
        Mesh pole = PropMesh("Pole", b => b.Cylinder(Vector3.zero, 0.045f, 1f, 6));
        var bamboo = WMat("Bamboo", null, Hex("#B59A5E"), 1f, 0.3f, 0f, false);
        float z0 = 165f - 12f - 1.2f;
        for (float x = -12f; x <= 12.01f; x += 1.6f)
        {
            Inst(pole, bamboo, new Vector3(x, 0f, z0), Quaternion.identity, new Vector3(1f, 19f, 1f));
            Inst(pole, bamboo, new Vector3(x, 0f, z0 - 0.9f), Quaternion.identity, new Vector3(1f, 19f, 1f));
        }
        for (float y = 1.8f; y < 19f; y += 1.75f)
        {
            Inst(pole, bamboo, new Vector3(-12.3f, y, z0), Quaternion.Euler(0, 0, -90f), new Vector3(1f, 24.6f, 1f));
            Inst(pole, bamboo, new Vector3(-12.3f, y, z0 - 0.9f), Quaternion.Euler(0, 0, -90f), new Vector3(1f, 24.6f, 1f));
        }

        // Red aircraft-warning lights.
        var red = Glow("#FF2A1A", 9f);
        foreach (var p in new[] { new Vector3(-32f, 45.6f, 185f), new Vector3(5f, 45.2f, 185f), new Vector3(-11.5f, 33f, 153.5f), new Vector3(11.5f, 33f, 153.5f) })
            GeoAt(red, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one), false).Sphere(Vector3.zero, Vector3.one * 0.18f, 8, 6);
    }

    // ---------------- train ----------------

    static void BuildTrain()
    {
        var root = Group("LocalTrain", dynamicRoot);
        root.localPosition = new Vector3(TrackX, 0f, -150f);
        var rb = root.gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;

        const int count = 6;
        const float carLength = 14f;
        Mesh car = TrainCarMesh(false, carLength), cab = TrainCarMesh(true, carLength);
        var mats = new[] { Metal("#7A2E2E", 0.4f), Metal("#D8B23A", 0.4f), GlassM, Metal("#707070", 0.5f), RubberM, Glow("#FFF6DA", 6f) };
        var cars = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            var go = MeshObject("Car" + i, root, i == 0 ? cab : car, mats);
            go.transform.localPosition = new Vector3(0f, 0f, -i * carLength - carLength / 2f);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 2.1f, 0);
            bc.size = new Vector3(3.2f, 3.6f, carLength - 0.6f);
            cars[i] = go.transform;
        }
        var train = root.gameObject.AddComponent<Train>();
        train.cars = cars;
        train.carLength = carLength;
        train.startZ = -125f;
        train.endZ = -10f + count * carLength + 2f;
        train.visibleMinZ = -120f;
        train.visibleMaxZ = -11f;
    }

    static Mesh TrainCarMesh(bool cab, float len)
    {
        var b = new MeshBuilder();
        const int Body = 0, Stripe = 1, Glass = 2, Roof = 3, Under = 4, Lamp = 5;
        b.SetSubmesh(Lamp);
        float L = len - 0.6f;

        b.SetSubmesh(Body);
        b.Box(new Vector3(0, 2.0f, 0), new Vector3(3.1f, 2.6f, L), 1f);

        b.SetSubmesh(Roof);
        var saved = b.Matrix;
        b.Matrix = Matrix4x4.TRS(new Vector3(0, 3.3f, -L / 2f), Quaternion.Euler(90f, 0, 0), Vector3.one);
        b.Loft(new[] { new MeshBuilder.Ring(0f, 1.55f, 0.38f), new MeshBuilder.Ring(L, 1.55f, 0.38f) }, 16, true, true, 1f);
        b.Matrix = saved;

        b.SetSubmesh(Stripe);
        b.Box(new Vector3(0, 1.05f, 0), new Vector3(3.14f, 0.24f, L));
        b.Box(new Vector3(0, 3.0f, 0), new Vector3(3.14f, 0.1f, L));

        b.SetSubmesh(Glass);
        foreach (float sx in new[] { -1.56f, 1.56f })
            for (float z = -L / 2f + 1.1f; z < L / 2f - 0.8f; z += 1.5f)
            {
                if (Mathf.Abs(Mathf.Abs(z) - L / 4f) < 1.0f) continue; // doors here
                b.Box(new Vector3(sx, 2.35f, z), new Vector3(0.03f, 0.75f, 1.05f));
            }

        b.SetSubmesh(Under);
        foreach (float sx in new[] { -1.56f, 1.56f })
            foreach (float dz in new[] { -L / 4f, L / 4f })
                b.Box(new Vector3(sx, 1.85f, dz), new Vector3(0.04f, 2.1f, 1.3f));
        b.Box(new Vector3(0, 0.75f, 0), new Vector3(2.6f, 0.35f, L - 1f));
        foreach (float dz in new[] { -L * 0.32f, L * 0.32f })
        {
            b.Box(new Vector3(0, 0.5f, dz), new Vector3(2.3f, 0.45f, 2.6f));
            foreach (float wz in new[] { dz - 0.8f, dz + 0.8f })
                b.CylinderBetween(new Vector3(-0.85f, 0.42f, wz), new Vector3(0.85f, 0.42f, wz), 0.42f, 14);
        }

        if (cab)
        {
            b.SetSubmesh(Glass);
            b.Box(new Vector3(0, 2.55f, L / 2f + 0.01f), new Vector3(2.5f, 0.95f, 0.04f));
            b.SetSubmesh(Lamp);
            foreach (float sx in new[] { -0.95f, 0.95f })
                b.CylinderBetween(new Vector3(sx, 1.45f, L / 2f), new Vector3(sx, 1.45f, L / 2f + 0.06f), 0.15f, 12);
            b.CylinderBetween(new Vector3(0, 3.25f, L / 2f), new Vector3(0, 3.25f, L / 2f + 0.06f), 0.18f, 12);
        }
        return SaveMesh(b.ToMesh(cab ? "TrainCab" : "TrainCar"));
    }
}
