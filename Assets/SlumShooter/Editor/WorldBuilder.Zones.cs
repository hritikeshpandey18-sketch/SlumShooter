using System.Collections.Generic;
using UnityEngine;

// The six zones of the slum, laid out like this (north is up, +z):
//
//              [ Tower Site (final, gated) ]
//   [ Potters' Quarter ] [ Main ] [ Recycling Yards ]
//   [ Workshop Lanes   ] [ Road ] [ Railway Edge    ]
//
// Cross lanes at z = -55 and z = +55 connect the main road to the side zones.
public static partial class WorldBuilder
{
    static readonly float[] CrossLanes = { -55f, 55f };

    struct ZoneDef
    {
        public string name; public Vector2 min, max; public string color; public bool final;
        public ZoneDef(string n, float x0, float z0, float x1, float z1, string c, bool f = false)
        { name = n; min = new Vector2(x0, z0); max = new Vector2(x1, z1); color = c; final = f; }
    }

    static readonly ZoneDef[] ZoneDefs =
    {
        new ZoneDef("Main Road",        -26f, -118f,  26f, 116f, "#D9A441"),
        new ZoneDef("Potters' Quarter", -114f,  10f, -28f, 114f, "#C9673A"),
        new ZoneDef("Recycling Yards",    28f,  10f, 114f, 114f, "#3B86C4"),
        new ZoneDef("Workshop Lanes",   -114f, -118f, -28f, -10f, "#8A5AA8"),
        new ZoneDef("Railway Edge",       28f, -118f, 114f, -10f, "#2E8C84"),
        new ZoneDef("Tower Site",        -45f,  121f,  45f, 197f, "#B23A2E", true),
    };

    static Rect AreaOf(ZoneDef z, float inset = 3f) => Area(z.min.x + inset, z.min.y + inset, z.max.x - inset, z.max.y - inset);

    // ---------------- Main Road ----------------

    static bool InCrossLane(float z0, float z1)
    {
        foreach (float lane in CrossLanes)
            if (z1 > lane - 2.5f && z0 < lane + 2.5f) return true;
        return false;
    }

    static void BuildMainRoad()
    {
        var parent = Group("MainRoad", world);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int row = 0; row < 2; row++)
            {
                float xFront = 7f + row * 9f;
                float z = -114f;
                while (z < 112f)
                {
                    float width = R(4f, 8f);
                    if (InCrossLane(z, z + width)) { z += 1f; continue; }
                    if (row == 0 && Chance(0.1)) { z += R(2.2f, 3f); continue; } // narrow side lane
                    float depth = R(5f, 8f);
                    int floors = 1 + rng.Next(row == 0 ? 3 : 4);
                    var center = new Vector3(side * (xFront + depth / 2f), 0f, z + width / 2f);
                    Shack(parent, center, depth, width, floors, new Vector3(-side, 0, 0), row == 0, 0.55f);
                    z += width + R(0f, 0.3f);
                }
            }
        }

        var props = Group("MainRoadProps", world);
        for (int i = 0; i < 18; i++)
        {
            float side = Chance(0.5) ? -1f : 1f;
            float z = R(-96f, 104f);
            if (InCrossLane(z - 2, z + 2)) continue;
            AutoRickshaw(new Vector3(side * R(3.4f, 5.2f), 0f, z), (Chance(0.5) ? 0f : 180f) + R(-20f, 20f));
        }
        for (int i = 0; i < 16; i++)
            SackPile(props, new Vector3((Chance(0.5) ? -1 : 1) * R(4.6f, 5.8f), 0f, R(-100f, 105f)), 5 + rng.Next(6), 1.1f);

        var wood = WoodM;
        for (int i = 0; i < 8; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            var stall = Group("MarketStall", props);
            stall.localPosition = new Vector3(side * 5.2f, 0f, -85f + i * 24f + R(-3f, 3f));
            Box("Table", stall, new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.9f, 2.6f), wood);
            foreach (var c in new[] { new Vector3(-0.8f, 0, -1.3f), new Vector3(0.8f, 0, -1.3f), new Vector3(-0.8f, 0, 1.3f), new Vector3(0.8f, 0, 1.3f) })
                Box("Pole", stall, c + Vector3.up * 1.2f, new Vector3(0.08f, 2.4f, 0.08f), wood, false);
            Box("Canopy", stall, new Vector3(0, 2.45f, 0), new Vector3(2.2f, 0.05f, 3.2f), Tarp(Pick(new[] { "#2F7FC1", "#C9673A", "#E3C23A" })), false,
                Quaternion.Euler(0, 0, side * 8f));
            for (int k = 0; k < 6; k++)
                Box("Goods", stall, new Vector3(R(-0.6f, 0.6f), 0.97f, R(-1.1f, 1.1f)), Vector3.one * R(0.15f, 0.3f),
                    Mat(Pick(new[] { "#C94F2E", "#E3B630", "#6CA04A", "#D9D2C0" })), false);
        }

        // The yellow loader from the reference photo.
        var loader = Group("Loader", props);
        loader.localPosition = new Vector3(3.8f, 0f, 70f);
        loader.localRotation = Quaternion.Euler(0f, -20f, 0f);
        var yellow = Metal("#E3B630", 0.45f);
        Box("Body", loader, new Vector3(0, 1.1f, 0), new Vector3(2.2f, 1.4f, 3.6f), yellow);
        Box("Cab", loader, new Vector3(0, 2.4f, -0.6f), new Vector3(1.6f, 1.3f, 1.4f), yellow);
        Box("Bucket", loader, new Vector3(0, 0.6f, 2.4f), new Vector3(2.4f, 0.9f, 0.8f), TinRustM);
        Box("Window", loader, new Vector3(0, 2.5f, 0.11f), new Vector3(1.4f, 0.8f, 0.02f), GlassM, false);
        foreach (var wpos in new[] { new Vector3(-1.15f, 0.55f, 1.1f), new Vector3(1.15f, 0.55f, 1.1f), new Vector3(-1.15f, 0.55f, -1.1f), new Vector3(1.15f, 0.55f, -1.1f) })
            Prim(PrimitiveType.Cylinder, "Wheel", loader, wpos, new Vector3(1.1f, 0.2f, 1.1f), RubberM, false, Quaternion.Euler(0, 0, 90f));
    }

    // Rows of shacks separating the north and south side zones, with a gap to walk through.
    static void BuildZoneDividers()
    {
        var parent = Group("Dividers", world);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = 28f;
            while (x < 114f)
            {
                float width = R(5f, 8f);
                if (x + width > 64f && x < 76f) { x = 76f; continue; } // passage
                Shack(parent, new Vector3(side * (x + width / 2f), 0f, 0f), width, R(10f, 14f), 1 + rng.Next(3), new Vector3(0, 0, 1), false);
                x += width + R(0f, 0.4f);
            }
        }
    }

    // ---------------- Potters' Quarter ----------------

    static void BuildPottersQuarter()
    {
        var parent = Group("PottersQuarter", world);
        var z = ZoneDefs[1];

        // Homes along the outer edges.
        for (float x = z.min.x + 2f; x < z.max.x - 6f; x += R(6f, 9f))
            Shack(parent, new Vector3(x + 3f, 0, z.max.y - 5f), R(5f, 7f), R(6f, 8f), 1 + rng.Next(2), new Vector3(0, 0, -1));
        for (float zz = z.min.y + 4f; zz < z.max.y - 12f; zz += R(6f, 9f))
            Shack(parent, new Vector3(z.min.x + 5f, 0, zz + 3f), R(6f, 8f), R(5f, 7f), 1 + rng.Next(2), new Vector3(1, 0, 0));

        // Kilns with rising smoke: cover, and smoke that hides you.
        var smoke = SmokeMaterial();
        var brick = BrickM;
        var soot = Mat("#3A2E28");
        Vector2[] kilns = { new Vector2(-95, 30), new Vector2(-78, 48), new Vector2(-60, 28), new Vector2(-92, 70), new Vector2(-70, 80),
                            new Vector2(-50, 62), new Vector2(-45, 95), new Vector2(-80, 98), new Vector2(-40, 30) };
        foreach (var k in kilns)
        {
            var pos = new Vector3(k.x + R(-2, 2), 0, k.y + R(-2, 2));
            var kiln = Group("Kiln", parent);
            kiln.localPosition = pos;
            Prim(PrimitiveType.Cylinder, "Body", kiln, new Vector3(0, 1.3f, 0), new Vector3(3.4f, 1.3f, 3.4f), brick);
            Prim(PrimitiveType.Cylinder, "Rim", kiln, new Vector3(0, 2.65f, 0), new Vector3(2.6f, 0.08f, 2.6f), soot, false);
            KilnGlow(kiln);
            AddSmoke(kiln, new Vector3(0, 2.7f, 0), smoke);
        }

        // Stacks of clay pots and drying racks.
        string[] clay = { "#B5653A", "#A0522D", "#C47A4A", "#8E4A2A" };
        var area = AreaOf(z, 10f);
        for (int i = 0; i < 40; i++)
        {
            var stack = Group("PotStack", parent);
            stack.localPosition = new Vector3(R(area.xMin, area.xMax), 0, R(area.yMin, area.yMax));
            int n = 2 + rng.Next(3);
            float r = R(0.45f, 0.7f);
            for (int p = 0; p < n; p++)
                if (p == 0) Prim(PrimitiveType.Cylinder, "Pot", stack, new Vector3(0, 0.22f, 0), new Vector3(r, 0.21f, r), Clay(Pick(clay)), true);
                else Inst(PotMesh(), Clay(Pick(clay)), stack.position + new Vector3(R(-0.05f, 0.05f), p * 0.42f, R(-0.05f, 0.05f)), Quaternion.Euler(0, R(0, 360), 0), new Vector3(r, 1f, r) * 1f);
        }
        var wood = WoodM;
        for (int i = 0; i < 10; i++)
        {
            var rack = Group("DryingRack", parent);
            rack.localPosition = new Vector3(R(area.xMin, area.xMax), 0, R(area.yMin, area.yMax));
            rack.localRotation = Quaternion.Euler(0, R(0, 180), 0);
            Box("Plank", rack, new Vector3(0, 0.6f, 0), new Vector3(4f, 0.08f, 0.8f), wood);
            for (int p = 0; p < 7; p++)
                Inst(PotMesh(), Clay(Pick(clay)), rack.TransformPoint(new Vector3(-1.7f + p * 0.56f, 0.64f, 0)), Quaternion.Euler(0, R(0, 360), 0), new Vector3(0.38f, 0.85f, 0.38f));
        }
        for (int i = 0; i < 6; i++)
            Prim(PrimitiveType.Sphere, "ClayHeap", parent, new Vector3(R(area.xMin, area.xMax), 0.3f, R(area.yMin, area.yMax)),
                new Vector3(R(3f, 5f), 1.4f, R(3f, 5f)), Clay("#7E5A40"));

        // Open work sheds.
        for (int i = 0; i < 4; i++)
            OpenShed(parent, new Vector3(R(-100f, -45f), 0, R(25f, 95f)), R(0f, 90f));
    }

    static void AddSmoke(Transform parent, Vector3 localPos, Material mat)
    {
        var go = new GameObject("Smoke");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startColor = new Color(0.55f, 0.53f, 0.5f, 0.35f);
        main.maxParticles = 50;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        var emission = ps.emission;
        emission.rateOverTime = 6f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.6f;
        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = grad;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.3f, 0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.15f);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
    }

    static void OpenShed(Transform parent, Vector3 pos, float yaw)
    {
        var shed = Group("OpenShed", parent);
        shed.localPosition = pos;
        shed.localRotation = Quaternion.Euler(0, yaw, 0);
        var post = WoodM;
        float w = R(5f, 8f), d = R(4f, 6f);
        foreach (var c in new[] { new Vector3(-w / 2, 0, -d / 2), new Vector3(w / 2, 0, -d / 2), new Vector3(-w / 2, 0, d / 2), new Vector3(w / 2, 0, d / 2) })
            Box("Post", shed, c + Vector3.up * 1.5f, new Vector3(0.15f, 3f, 0.15f), post);
        Box("Roof", shed, new Vector3(0, 3.05f, 0), new Vector3(w + 0.6f, 0.1f, d + 0.6f), TinM, false,
            Quaternion.Euler(4f, 0, 0));
        Box("BackWall", shed, new Vector3(0, 1.2f, d / 2), new Vector3(w, 2.4f, 0.1f), TinRustM);
    }

    // ---------------- Recycling Yards ----------------

    static void BuildRecyclingYards()
    {
        var parent = Group("RecyclingYards", world);
        var z = ZoneDefs[2];
        var area = AreaOf(z, 8f);

        for (float zz = z.min.y + 4f; zz < z.max.y - 8f; zz += R(6f, 9f))
            Shack(parent, new Vector3(z.max.x - 5f, 0, zz + 3f), R(6f, 8f), R(5f, 7f), 1 + rng.Next(2), new Vector3(-1, 0, 0));

        // Mountains of sacks.
        for (int i = 0; i < 7; i++)
        {
            var c = new Vector3(R(area.xMin + 6, area.xMax - 14), 0, R(area.yMin + 6, area.yMax - 6));
            Prim(PrimitiveType.Sphere, "SackMound", parent, c + Vector3.up * 0.5f, new Vector3(R(9f, 14f), R(4f, 6f), R(9f, 14f)),
                Sack(Pick(new[] { "#F0ECE2", "#DCD5C4", "#D2CAB4" })));
            SackPile(parent, c + new Vector3(R(-6, 6), 0, R(-6, 6)), 8, 2.5f);
        }

        // Plastic bales stacked into cover walls.
        string[] bale = { "#2F6FA8", "#3E8E3A", "#B23A2E", "#E0DED6", "#D8B23A", "#5A8FB8" };
        for (int w = 0; w < 10; w++)
        {
            var start = new Vector3(R(area.xMin, area.xMax - 10), 0, R(area.yMin, area.yMax));
            bool alongX = Chance(0.5);
            int len = 3 + rng.Next(4);
            for (int i = 0; i < len; i++)
            {
                int height = 1 + rng.Next(3);
                for (int h = 0; h < height; h++)
                    Box("Bale", parent, start + (alongX ? Vector3.right : Vector3.forward) * i * 1.35f + Vector3.up * (0.65f + h * 1.3f),
                        new Vector3(1.3f, 1.3f, 1.3f), Tarp(Pick(bale)), true, Quaternion.Euler(0, R(-4, 4), 0));
            }
        }

        // Scrap metal heaps.
        string[] scrap = { "#7A4A30", "#5E5E5E", "#8A6A4A", "#4A4F55" };
        for (int i = 0; i < 9; i++)
        {
            var heap = Group("ScrapHeap", parent);
            heap.localPosition = new Vector3(R(area.xMin, area.xMax), 0, R(area.yMin, area.yMax));
            for (int k = 0; k < 12; k++)
                Box("Scrap", heap, new Vector3(R(-1.5f, 1.5f), R(0.2f, 1.2f), R(-1.5f, 1.5f)), new Vector3(R(0.6f, 2.4f), R(0.05f, 0.4f), R(0.3f, 1.5f)),
                    (Chance(0.5) ? TinRustM : Metal(Pick(scrap), 0.3f)), k < 5, Quaternion.Euler(R(-30, 30), R(0, 180), R(-30, 30)));
        }

        for (int i = 0; i < 4; i++)
            OpenShed(parent, new Vector3(R(40f, 95f), 0, R(25f, 100f)), R(0f, 90f));
    }

    // ---------------- Workshop Lanes ----------------

    static void BuildWorkshopLanes()
    {
        var parent = Group("WorkshopLanes", world);
        var z = ZoneDefs[3];
        const float cell = 7f, alley = 2.4f;
        string[] cloth = { "#C94F2E", "#E3B630", "#2F7FC1", "#8A5AA8", "#D9D2C0", "#3E8E3A", "#B23A6A" };

        for (float x = z.min.x + 2f; x + cell <= z.max.x - 1f; x += cell)
        {
            for (float zz = z.min.y + 2f; zz + cell <= z.max.y - 1f; zz += cell)
            {
                if (Chance(0.16)) continue; // small courtyard
                float bw = cell - alley - R(0f, 0.8f), bd = cell - alley - R(0f, 0.8f);
                var center = new Vector3(x + cell / 2f, 0, zz + cell / 2f);
                Vector3 face = Pick(new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right });
                Shack(parent, center, bw, bd, 1 + rng.Next(3), face);

                if (Chance(0.35))
                {
                    // Cloth and hides hung across the alley to dry.
                    bool alongX = Chance(0.5);
                    var pos = center + (alongX ? new Vector3(0, 3.2f, cell / 2f) : new Vector3(cell / 2f, 3.2f, 0));
                    Box("HangingCloth", parent, pos, alongX ? new Vector3(R(1.5f, 4f), R(0.8f, 1.6f), 0.03f) : new Vector3(0.03f, R(0.8f, 1.6f), R(1.5f, 4f)),
                        Tarp(Pick(cloth)), false);
                }
            }
        }
    }

    static List<Vector3> AlleyPoints(int count)
    {
        var z = ZoneDefs[3];
        var points = new List<Vector3>();
        const float cell = 7f;
        for (int i = 0; i < count * 20 && points.Count < count; i++)
        {
            float x = z.min.x + 2f + cell * rng.Next(1, 11) - 1.2f;
            float zz = z.min.y + 2f + cell * rng.Next(1, 14) - 1.2f;
            var p = new Vector3(x, 0.05f, zz);
            if (!Physics.CheckCapsule(p + Vector3.up * 0.75f, p + Vector3.up * 1.6f, 0.5f, ~0, QueryTriggerInteraction.Ignore))
                points.Add(p);
        }
        return points;
    }

    // ---------------- Railway Edge ----------------

    const float TrackX = 97f;

    static void BuildRailwayEdge()
    {
        var parent = Group("RailwayEdge", world);
        var z = ZoneDefs[4];

        // Track bed, rails and sleepers.
        Box("TrackBed", parent, new Vector3(TrackX, 0.1f, -64f), new Vector3(5f, 0.2f, 112f), Concrete("#6E675E"));
        var rail = Metal("#8A8A8A", 0.7f);
        Box("RailL", parent, new Vector3(TrackX - 0.72f, 0.3f, -64f), new Vector3(0.1f, 0.15f, 112f), rail, false);
        Box("RailR", parent, new Vector3(TrackX + 0.72f, 0.3f, -64f), new Vector3(0.1f, 0.15f, 112f), rail, false);
        Mesh sleeper = PropMesh("Sleeper", b => b.Box(Vector3.zero, new Vector3(2.6f, 0.1f, 0.25f), 1f));
        for (float zz = -119f; zz < -9f; zz += 0.9f)
            Inst(sleeper, WoodM, new Vector3(TrackX, 0.22f, zz), Quaternion.Euler(0, R(-2f, 2f), 0), Vector3.one);

        // Tunnel portal where the train disappears.
        var concrete = ConcreteM;
        Box("TunnelBlock", parent, new Vector3(TrackX, 4f, -8f), new Vector3(16f, 8f, 6f), concrete);
        Box("TunnelDark", parent, new Vector3(TrackX, 2.4f, -11.05f), new Vector3(4.4f, 4.8f, 0.1f), Mat("#0E0E0E"), false);
        Box("EastFence", parent, new Vector3(TrackX + 5f, 1.2f, -64f), new Vector3(0.15f, 2.4f, 110f), Metal("#5E6A70", 0.35f));

        // Homes pressed right up to the tracks.
        float zc = -116f;
        while (zc < -14f)
        {
            float width = R(4f, 6.5f);
            float depth = R(5f, 8f);
            Shack(parent, new Vector3(TrackX - 5.5f - depth / 2f, 0, zc + width / 2f), depth, width, 1 + rng.Next(2), new Vector3(1, 0, 0));
            zc += width + R(0f, 0.5f);
        }
        // Clotheslines between the homes and the tracks.
        var line = LineMaterial();
        string[] cloth = { "#C94F2E", "#E3B630", "#2F7FC1", "#D9D2C0", "#B23A6A" };
        for (float zz = -112f; zz < -20f; zz += R(8f, 14f))
        {
            var a = new Vector3(TrackX - 5.4f, 2.6f, zz);
            var b = new Vector3(TrackX - 5.4f, 2.6f, zz + 6f);
            Wire(parent, line, a, b, 0.3f, new Color(0.15f, 0.15f, 0.15f), 0.015f);
            for (int k = 0; k < 4; k++)
                Box("Laundry", parent, new Vector3(TrackX - 5.4f, 2.05f, zz + 1f + k * 1.3f), new Vector3(0.03f, R(0.6f, 0.9f), R(0.5f, 0.9f)), Tarp(Pick(cloth)), false);
        }

        // Scattered blocks further west.
        var area = Area(z.min.x + 4, z.min.y + 6, TrackX - 16f, z.max.y - 6);
        for (int i = 0; i < 26; i++)
        {
            var c = new Vector3(R(area.xMin, area.xMax), 0, R(area.yMin, area.yMax));
            Shack(parent, c, R(5f, 8f), R(5f, 8f), 1 + rng.Next(3), Pick(new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }));
        }
        for (int i = 0; i < 6; i++)
            SackPile(parent, new Vector3(R(area.xMin, area.xMax), 0, R(area.yMin, area.yMax)), 6, 1.2f);

        BuildTrain();
    }

    // ---------------- Tower Site ----------------

    static void BuildTowerSite()
    {
        var parent = Group("TowerSite", world);
        var z = ZoneDefs[5];
        var hoarding = Metal("#2F6FA8", 0.35f);
        const float h = 2.8f;
        float x0 = z.min.x - 1f, x1 = z.max.x + 1f, z0 = z.min.y - 2f, z1 = z.max.y + 3f;
        Box("FenceWest", parent, new Vector3(x0, h / 2, (z0 + z1) / 2), new Vector3(0.2f, h, z1 - z0), hoarding);
        Box("FenceEast", parent, new Vector3(x1, h / 2, (z0 + z1) / 2), new Vector3(0.2f, h, z1 - z0), hoarding);
        Box("FenceSouthW", parent, new Vector3((x0 - 7f) / 2, h / 2, z0), new Vector3(-7f - x0, h, 0.2f), hoarding);
        Box("FenceSouthE", parent, new Vector3((x1 + 7f) / 2, h / 2, z0), new Vector3(x1 - 7f, h, 0.2f), hoarding);

        // Gate: opens when the other five zones are liberated. Kept out of static batching.
        var gate = new GameObject("TowerGate");
        gate.transform.position = new Vector3(0, 0, z0);
        var barrier = Group("Barrier", gate.transform);
        for (int i = 0; i < 7; i++)
            Box("Bar", barrier, new Vector3(-6f + i * 2f, h / 2, 0), new Vector3(2f, h, 0.25f), Metal(i % 2 == 0 ? "#E3B630" : "#1E1E1E", 0.35f));
        gate.AddComponent<ZoneGate>().barrier = barrier.gameObject;

        // The half-built luxury tower.
        var concrete = Concrete("#CFC8BA");
        var tower = Group("HalfBuiltTower", parent);
        tower.localPosition = new Vector3(0, 0, 165f);
        const int floors = 9;
        const float floorH = 3.5f, half = 12f;
        float[] cols = { -11f, -3.7f, 3.7f, 11f };
        Box("GroundSlab", tower, new Vector3(0, 0.15f, 0), new Vector3(24f, 0.3f, 24f), concrete);
        for (int f = 1; f <= floors; f++)
        {
            float y = f * floorH;
            foreach (float cx in cols)
                foreach (float cz in cols)
                    if (f < floors - 1 || Chance(0.6))
                        Box("Column", tower, new Vector3(cx, y - floorH / 2f, cz), new Vector3(0.6f, floorH, 0.6f), concrete);
            if (f < floors - 1)
                Box("Slab", tower, new Vector3(0, y, 0), new Vector3(24f, 0.3f, 24f), concrete);
            else
                for (int r = 0; r < 8; r++)
                    Box("Rebar", tower, new Vector3(R(-half, half), y + R(0, 1.5f), R(-half, half)), new Vector3(0.05f, R(1f, 3f), 0.05f), TinRustM, false);
        }
        // Ramps up to the first two floors.
        Ramp(tower, new Vector3(14.2f, 0, -10f), new Vector3(14.2f, floorH, -1f), ConcreteM);
        Box("Landing1", tower, new Vector3(13.1f, floorH - 0.15f, 1f), new Vector3(2.4f, 0.3f, 4f), ConcreteM);
        Ramp(tower, new Vector3(-14.2f, floorH, -1f), new Vector3(-14.2f, floorH * 2, 8f), ConcreteM);
        Box("Landing2a", tower, new Vector3(-13.1f, floorH - 0.15f, -2f), new Vector3(2.4f, 0.3f, 3f), ConcreteM);
        Box("Landing2b", tower, new Vector3(-13.1f, floorH * 2 - 0.15f, 10f), new Vector3(2.4f, 0.3f, 4f), ConcreteM);

        // Crane.
        var crane = Group("Crane", parent);
        crane.localPosition = new Vector3(-32f, 0, 185f);
        var cy = Metal("#E3B630", 0.45f);
        Box("Mast", crane, new Vector3(0, 22f, 0), new Vector3(1.6f, 44f, 1.6f), cy);
        Box("Jib", crane, new Vector3(16f, 44.5f, 0), new Vector3(42f, 1.2f, 1.2f), cy, false);
        Box("Counterweight", crane, new Vector3(-7f, 43.5f, 0), new Vector3(4f, 2.5f, 2f), Mat("#6E6E6E"), false);
        Box("Cab", crane, new Vector3(1.5f, 42.5f, 0), new Vector3(2f, 2f, 2f), Mat("#C9C4B8"), false);
        Wire(crane, LineMaterial(), new Vector3(-32f + 26f, 44f, 185f), new Vector3(-32f + 26f, 14f, 185f), 0f, new Color(0.15f, 0.15f, 0.15f), 0.04f);

        // Site clutter: containers, rebar, cement bags, sand, bricks.
        string[] containers = { "#B23A2E", "#2F6FA8", "#3E8E3A", "#C47A2A" };
        for (int i = 0; i < 6; i++)
            Box("SiteCabin", parent, new Vector3(R(-40f, 40f), 1.3f, R(128f, 145f)), new Vector3(2.4f, 2.6f, 6f), Metal(Pick(containers), 0.35f), true,
                Quaternion.Euler(0, Chance(0.5) ? 0 : 90, 0));
        for (int i = 0; i < 8; i++)
        {
            var pile = Group("RebarBundle", parent);
            pile.localPosition = new Vector3(R(-40f, 40f), 0, R(140f, 192f));
            pile.localRotation = Quaternion.Euler(0, R(0, 180), 0);
            for (int k = 0; k < 10; k++)
                Box("Rebar", pile, new Vector3(R(-0.4f, 0.4f), 0.1f + (k / 5) * 0.12f, 0), new Vector3(0.06f, 0.06f, 6f), TinRustM, k == 0);
        }
        for (int i = 0; i < 6; i++)
        {
            var pallet = Group("CementBags", parent);
            pallet.localPosition = new Vector3(R(-40f, 40f), 0, R(130f, 195f));
            for (int k = 0; k < 9; k++)
                Box("Bag", pallet, new Vector3((k % 3) * 0.7f, 0.18f + (k / 3) * 0.3f, 0), new Vector3(0.65f, 0.28f, 1f), Sack("#BDB7AA"));
        }
        Prim(PrimitiveType.Sphere, "SandHeap", parent, new Vector3(28f, 0.2f, 140f), new Vector3(8f, 3f, 7f), WMat("Sand", "Dirt", Hex("#F0DCB0"), 3f, 0.05f));
        TowerSiteExtras(z0);
    }

    static void Ramp(Transform parent, Vector3 bottom, Vector3 top, Material mat)
    {
        Vector3 mid = (bottom + top) / 2f;
        Vector3 dir = top - bottom;
        float len = dir.magnitude;
        var ramp = Box("Ramp", parent, mid, new Vector3(2.4f, 0.3f, len), mat);
        ramp.transform.localRotation = Quaternion.LookRotation(dir);
    }

    // ---------------- zones, gang, pickups, civilians ----------------

    static Zone[] CreateZones()
    {
        var root = new GameObject("Zones").transform;
        var zones = new Zone[ZoneDefs.Length];
        for (int i = 0; i < ZoneDefs.Length; i++)
        {
            var d = ZoneDefs[i];
            var zone = new GameObject(d.name).AddComponent<Zone>();
            zone.transform.SetParent(root, false);
            zone.displayName = d.name;
            zone.min = d.min;
            zone.max = d.max;
            zone.mapColor = Hex(d.color);
            zone.isFinalZone = d.final;
            zones[i] = zone;
        }
        return zones;
    }

    static void BuildGang(Zone[] zones)
    {
        var parent = new GameObject("Gang").transform;

        // Main road: thugs and runners spread along the road, away from the player's start.
        float[] roadZ = { -70f, -48f, -25f, 0f, 22f, 48f, 75f, 98f };
        EnemyKind[] roadKinds = { EnemyKind.Thug, EnemyKind.Thug, EnemyKind.Runner, EnemyKind.Thug, EnemyKind.Gunman, EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Gunman };
        for (int i = 0; i < roadZ.Length; i++)
            if (FreeSpot(Area(-5f, roadZ[i] - 4f, 5f, roadZ[i] + 4f), out var p)) GangMember(zones[0], p, parent, roadKinds[i]);

        var mixes = new[]
        {
            new EnemyKind[0],
            new[] { EnemyKind.Thug, EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Thug, EnemyKind.Runner },
            new[] { EnemyKind.Gunman, EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Thug, EnemyKind.Gunman },
            new[] { EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Thug, EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Thug },
            new[] { EnemyKind.Gunman, EnemyKind.Thug, EnemyKind.Runner, EnemyKind.Gunman },
            new EnemyKind[0],
        };
        for (int i = 1; i < ZoneDefs.Length - 1; i++)
        {
            if (i == 3)
            {
                var pts = AlleyPoints(mixes[i].Length);
                for (int k = 0; k < pts.Count; k++) GangMember(zones[i], pts[k], parent, mixes[i][k]);
                continue;
            }
            var area = AreaOf(ZoneDefs[i], 6f);
            if (i == 4) area = Area(area.xMin, area.yMin, TrackX - 4f, area.yMax); // not on the tracks
            foreach (var kind in mixes[i])
                if (FreeSpot(area, out var p)) GangMember(zones[i], p, parent, kind);
        }

        // Marksmen on high ground: the tunnel roof by the tracks and a sack mountain.
        GangMember(zones[4], new Vector3(TrackX - 4f, 8.05f, -8f), parent, EnemyKind.Marksman);
        GangMember(zones[2], new Vector3(100f, 0.1f, 100f), parent, EnemyKind.Marksman);

        // The boss guards the foot of the tower; gunmen on the first floor, a marksman higher up.
        GangMember(zones[5], new Vector3(0f, 0.35f, 158f), parent, EnemyKind.Enforcer);
        GangMember(zones[5], new Vector3(-6f, 3.8f, 165f), parent, EnemyKind.Gunman);
        GangMember(zones[5], new Vector3(6f, 3.8f, 170f), parent, EnemyKind.Bruiser);
        GangMember(zones[5], new Vector3(8f, 10.8f, 160f), parent, EnemyKind.Marksman);
        GangMember(zones[5], new Vector3(-20f, 0.1f, 150f), parent, EnemyKind.Runner);
    }

    static Mesh PotMesh() => PropMesh("Pot", b =>
        b.Loft(new[] { new MeshBuilder.Ring(0f, 0.32f, 0.32f), new MeshBuilder.Ring(0.18f, 0.5f, 0.5f), new MeshBuilder.Ring(0.34f, 0.42f, 0.42f),
                       new MeshBuilder.Ring(0.4f, 0.26f, 0.26f), new MeshBuilder.Ring(0.44f, 0.3f, 0.3f) }, 14, true, false, 2f));

    static void BuildPickups(Zone[] zones)
    {
        var parent = new GameObject("PickupSpots").transform;
        for (int i = 0; i < ZoneDefs.Length; i++)
        {
            var area = AreaOf(ZoneDefs[i], 6f);
            if (i == 0) area = Area(-5f, -100f, 5f, 110f);
            if (i == 4) area = Area(area.xMin, area.yMin, TrackX - 4f, area.yMax);
            for (int k = 0; k < 4; k++)
            {
                if (!FreeSpot(area, out var p)) continue;
                var spot = new GameObject("PickupSpot").AddComponent<PickupSpot>();
                spot.transform.SetParent(parent, false);
                spot.transform.position = p + Vector3.up * 0.35f;
                spot.kind = k % 2 == 0 ? Pickup.Kind.Ammo : Pickup.Kind.Health;
            }
        }
        // One weapon crate per zone.
        var weapons = new[] { (0, WeaponType.SMG), (1, WeaponType.Shotgun), (2, WeaponType.Rifle), (3, WeaponType.SMG), (4, WeaponType.Sniper), (5, WeaponType.Rifle) };
        foreach (var (zi, type) in weapons)
        {
            var area = zi == 0 ? Area(-4f, -75f, 4f, -60f) : AreaOf(ZoneDefs[zi], 8f);
            if (zi == 4) area = Area(area.xMin, area.yMin, TrackX - 4f, area.yMax);
            if (!FreeSpot(area, out var p)) continue;
            var spot = new GameObject("WeaponSpot").AddComponent<PickupSpot>();
            spot.transform.SetParent(parent, false);
            spot.transform.position = p + Vector3.up * 0.45f;
            spot.kind = Pickup.Kind.Weapon;
            spot.weapon = type;
        }

        // The iron rod lies somewhere in the Workshop Lanes.
        if (FreeSpot(AreaOf(ZoneDefs[3], 6f), out var rodAt))
        {
            var rod = new GameObject("RodSpot").AddComponent<PickupSpot>();
            rod.transform.SetParent(parent, false);
            rod.transform.position = rodAt + Vector3.up * 0.35f;
            rod.kind = Pickup.Kind.Rod;
        }

        // Starter ammo near the spawn.
        var start = new GameObject("PickupSpot").AddComponent<PickupSpot>();
        start.transform.SetParent(parent, false);
        start.transform.position = new Vector3(2.5f, 0.4f, -104f);
    }

    static void BuildCivilians()
    {
        var spawner = new GameObject("Civilians").AddComponent<CivilianSpawner>();
        spawner.areas = new[]
        {
            Area(-5f, -100f, 5f, 110f), Area(-5f, -100f, 5f, 110f), Area(-5f, -100f, 5f, 110f),
            AreaOf(ZoneDefs[1], 10f), AreaOf(ZoneDefs[2], 10f), AreaOf(ZoneDefs[3], 4f),
            Area(40f, -110f, TrackX - 12f, -16f),
            Area(-110f, -57.5f, 110f, -52.5f), Area(-110f, 52.5f, 110f, 57.5f),
        };
    }
}
