using System;
using System.Collections.Generic;
using UnityEngine;

// Procedural modeling: builds meshes from shapes (boxes, cylinders, ellipsoids, lofted
// tubes, corrugated sheets, sagging tarps, stairs, tori, blobs) with UVs in metres so
// tiling textures keep a constant size. Used by the level builder, characters and guns.
public class MeshBuilder
{
    public readonly List<Vector3> verts = new List<Vector3>();
    public readonly List<Vector3> normals = new List<Vector3>();
    public readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<List<int>> subs = new List<List<int>> { new List<int>() };
    int sub;
    Matrix4x4 matrix = Matrix4x4.identity, normalMatrix = Matrix4x4.identity;
    bool mirrored;
    public Vector2 uvOffset;   // shifts metre UVs so repeated pieces don't look identical

    public int VertexCount => verts.Count;
    public int SubmeshCount => subs.Count;
    public bool IsEmpty => verts.Count == 0;

    public Matrix4x4 Matrix
    {
        get => matrix;
        set { matrix = value; normalMatrix = value.inverse.transpose; mirrored = value.determinant < 0f; }
    }

    public void SetSubmesh(int index)
    {
        while (subs.Count <= index) subs.Add(new List<int>());
        sub = index;
    }

    public int Vert(Vector3 p, Vector3 n, Vector2 uv)
    {
        verts.Add(matrix.MultiplyPoint3x4(p));
        normals.Add(normalMatrix.MultiplyVector(n).normalized);
        uvs.Add(uv);
        return verts.Count - 1;
    }

    public void Tri(int a, int b, int c)
    {
        var list = subs[sub];
        if (mirrored) { list.Add(a); list.Add(c); list.Add(b); }
        else { list.Add(a); list.Add(b); list.Add(c); }
    }

    // ---------------- smoothing ----------------

    int smoothStart;
    readonly List<int> smoothIndexStart = new List<int>();

    // Shapes added between BeginSmooth and EndSmooth get smooth normals, welded by position.
    public void BeginSmooth()
    {
        smoothStart = verts.Count;
        smoothIndexStart.Clear();
        foreach (var s in subs) smoothIndexStart.Add(s.Count);
    }

    public void EndSmooth()
    {
        var acc = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
        for (int s = 0; s < subs.Count; s++)
        {
            var list = subs[s];
            int start = s < smoothIndexStart.Count ? smoothIndexStart[s] : 0;
            for (int i = start; i + 2 < list.Count; i += 3)
            {
                int a = list[i], b = list[i + 1], c = list[i + 2];
                if (a < smoothStart) continue;
                Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]); // area weighted
                foreach (int v in new[] { a, b, c })
                {
                    var k = Key(verts[v]);
                    acc[k] = acc.TryGetValue(k, out var e) ? e + n : n;
                }
            }
        }
        for (int v = smoothStart; v < verts.Count; v++)
            if (acc.TryGetValue(Key(verts[v]), out var n) && n.sqrMagnitude > 1e-12f) normals[v] = n.normalized;
    }

    // ---------------- flat shapes ----------------

    // A rectangle facing 'n', with 'up' as its vertical axis. UVs in metres.
    public void Face(Vector3 center, Vector3 n, Vector3 up, float halfW, float halfH, float uvScale = 1f, bool twoSided = false)
    {
        Vector3 right = Vector3.Cross(n, up);
        Vector3 p0 = center - right * halfW - up * halfH, p1 = center - right * halfW + up * halfH;
        Vector3 p2 = center + right * halfW + up * halfH, p3 = center + right * halfW - up * halfH;
        Vector2 Uv(Vector3 p) => new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up)) * uvScale + uvOffset;
        int a = Vert(p0, n, Uv(p0)), b = Vert(p1, n, Uv(p1)), c = Vert(p2, n, Uv(p2)), d = Vert(p3, n, Uv(p3));
        Tri(a, b, c); Tri(a, c, d);
        if (twoSided)
        {
            a = Vert(p0, -n, Uv(p0)); b = Vert(p1, -n, Uv(p1)); c = Vert(p2, -n, Uv(p2)); d = Vert(p3, -n, Uv(p3));
            Tri(a, c, b); Tri(a, d, c);
        }
    }

    // A quad with explicit corners in clockwise order as seen from the front.
    public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
    {
        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
        int a = Vert(p0, n, uv0), b = Vert(p1, n, uv1), c = Vert(p2, n, uv2), d = Vert(p3, n, uv3);
        Tri(a, b, c); Tri(a, c, d);
    }

    // Axis-aligned box (in the current matrix). 'skipBottom' drops the face nobody sees.
    public void Box(Vector3 center, Vector3 size, float uvScale = 1f, bool skipBottom = false)
    {
        Vector3 h = size * 0.5f;
        Face(center + Vector3.forward * h.z, Vector3.forward, Vector3.up, h.x, h.y, uvScale);
        Face(center + Vector3.back * h.z, Vector3.back, Vector3.up, h.x, h.y, uvScale);
        Face(center + Vector3.right * h.x, Vector3.right, Vector3.up, h.z, h.y, uvScale);
        Face(center + Vector3.left * h.x, Vector3.left, Vector3.up, h.z, h.y, uvScale);
        Face(center + Vector3.up * h.y, Vector3.up, Vector3.forward, h.x, h.z, uvScale);
        if (!skipBottom) Face(center + Vector3.down * h.y, Vector3.down, Vector3.forward, h.x, h.z, uvScale);
    }

    // Box rotated by 'rot' around its own centre (on top of the current matrix).
    public void Box(Vector3 center, Vector3 size, Quaternion rot, float uvScale = 1f)
    {
        var saved = matrix;
        Matrix = saved * Matrix4x4.TRS(center, rot, Vector3.one);
        Box(Vector3.zero, size, uvScale);
        Matrix = saved;
    }

    // A box tapered toward its top (front/back faces lean in). Good for gun stocks, roofs, wedges.
    public void Wedge(Vector3 center, Vector3 bottomSize, Vector3 topSize, float uvScale = 1f)
    {
        Vector3 hb = bottomSize * 0.5f, ht = topSize * 0.5f;
        float y0 = center.y - hb.y, y1 = center.y + hb.y;
        Vector3 B(float sx, float sz) => new Vector3(center.x + sx * hb.x, y0, center.z + sz * hb.z);
        Vector3 T(float sx, float sz) => new Vector3(center.x + sx * ht.x, y1, center.z + sz * ht.z);
        Vector2 U(Vector3 p, Vector3 ax1, Vector3 ax2) => new Vector2(Vector3.Dot(p, ax1), Vector3.Dot(p, ax2)) * uvScale + uvOffset;
        // front (+z), back, right, left, top, bottom; corners clockwise from outside
        void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 ax1, Vector3 ax2) => Quad(a, b, c, d, U(a, ax1, ax2), U(b, ax1, ax2), U(c, ax1, ax2), U(d, ax1, ax2));
        Q(B(1, 1), T(1, 1), T(-1, 1), B(-1, 1), Vector3.left, Vector3.up);
        Q(B(-1, -1), T(-1, -1), T(1, -1), B(1, -1), Vector3.right, Vector3.up);
        Q(B(1, -1), T(1, -1), T(1, 1), B(1, 1), Vector3.forward, Vector3.up);
        Q(B(-1, 1), T(-1, 1), T(-1, -1), B(-1, -1), Vector3.back, Vector3.up);
        Q(T(-1, -1), T(-1, 1), T(1, 1), T(1, -1), Vector3.right, Vector3.forward);
        Q(B(-1, 1), B(-1, -1), B(1, -1), B(1, 1), Vector3.right, Vector3.forward);
    }

    // ---------------- round shapes ----------------

    public struct Ring
    {
        public Vector3 c; public float rx, rz;
        public Ring(Vector3 center, float radiusX, float radiusZ) { c = center; rx = radiusX; rz = radiusZ; }
        public Ring(float y, float radiusX, float radiusZ, float z = 0f) { c = new Vector3(0, y, z); rx = radiusX; rz = radiusZ; }
    }

    // A tube through elliptical rings (rings lie flat in XZ). u wraps around with the front (+z) at 0.5.
    public void Loft(IList<Ring> rings, int segments = 10, bool capStart = true, bool capEnd = true, float uvDensity = 1f, bool smooth = true)
    {
        if (rings.Count < 2) return;
        if (smooth) BeginSmooth();
        int seg = Mathf.Max(3, segments);
        var idx = new int[rings.Count, seg + 1];
        float vDist = 0f;
        float circ = 0f;
        foreach (var r in rings) circ = Mathf.Max(circ, Mathf.PI * (r.rx + r.rz));
        for (int k = 0; k < rings.Count; k++)
        {
            if (k > 0) vDist += Vector3.Distance(rings[k].c, rings[k - 1].c);
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float th = u * Mathf.PI * 2f - Mathf.PI;
                var r = rings[k];
                Vector3 p = r.c + new Vector3(Mathf.Sin(th) * r.rx, 0f, Mathf.Cos(th) * r.rz);
                Vector3 n = new Vector3(Mathf.Sin(th) / Mathf.Max(r.rx, 1e-4f), 0f, Mathf.Cos(th) / Mathf.Max(r.rz, 1e-4f)).normalized;
                idx[k, i] = Vert(p, n, new Vector2(u * circ * uvDensity, vDist * uvDensity) + uvOffset);
            }
        }
        for (int k = 0; k + 1 < rings.Count; k++)
        {
            bool up = rings[k + 1].c.y >= rings[k].c.y;
            for (int i = 0; i < seg; i++)
            {
                int a = idx[k, i], b = idx[k + 1, i], c = idx[k + 1, i + 1], d = idx[k, i + 1];
                if (up) { Tri(a, c, b); Tri(a, d, c); }
                else { Tri(a, b, c); Tri(a, c, d); }
            }
        }
        if (smooth) EndSmooth();
        bool firstUp = rings[rings.Count - 1].c.y >= rings[0].c.y;
        if (capStart) Cap(rings[0], seg, firstUp ? Vector3.down : Vector3.up);
        if (capEnd) Cap(rings[rings.Count - 1], seg, firstUp ? Vector3.up : Vector3.down);
    }

    void Cap(Ring r, int seg, Vector3 n)
    {
        int center = Vert(r.c, n, new Vector2(0.5f, 0.5f));
        var ring = new int[seg + 1];
        for (int i = 0; i <= seg; i++)
        {
            float th = i / (float)seg * Mathf.PI * 2f - Mathf.PI;
            Vector3 p = r.c + new Vector3(Mathf.Sin(th) * r.rx, 0f, Mathf.Cos(th) * r.rz);
            ring[i] = Vert(p, n, new Vector2(Mathf.Sin(th) * r.rx, Mathf.Cos(th) * r.rz) + uvOffset);
        }
        for (int i = 0; i < seg; i++)
        {
            if (n.y > 0) Tri(center, ring[i], ring[i + 1]);
            else Tri(center, ring[i + 1], ring[i]);
        }
    }

    // Vertical cylinder or cone standing on 'bottom'.
    public void Cylinder(Vector3 bottom, float radius, float height, int segments = 12, float topRadius = -1f, bool caps = true, float radiusZ = -1f)
    {
        if (topRadius < 0) topRadius = radius;
        float rz = radiusZ < 0 ? 1f : radiusZ / radius;
        var rings = new[]
        {
            new Ring(bottom, radius, radius * rz),
            new Ring(bottom + Vector3.up * height, topRadius, topRadius * rz),
        };
        BeginSmooth();
        Loft(rings, segments, false, false, 1f, false);
        EndSmooth();
        if (caps) { Cap(rings[0], segments, Vector3.down); Cap(rings[1], segments, Vector3.up); }
    }

    // Cylinder along an arbitrary axis (barrels, pipes, wheels, rails).
    public void CylinderBetween(Vector3 a, Vector3 b, float radius, int segments = 10, bool caps = true, float radiusB = -1f)
    {
        Vector3 dir = b - a;
        float len = dir.magnitude;
        if (len < 1e-5f) return;
        var saved = matrix;
        Matrix = saved * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, dir / len), Vector3.one);
        Cylinder(Vector3.zero, radius, len, segments, radiusB < 0 ? radius : radiusB, caps);
        Matrix = saved;
    }

    // Ellipsoid. 'deform' bends unit-sphere points (before scaling by radii); 'keep' trims triangles.
    public void Sphere(Vector3 center, Vector3 radii, int segU = 14, int segV = 10, Func<Vector3, Vector3> deform = null,
        Func<Vector3, bool> keep = null, Vector2? uvScale = null)
    {
        Vector2 uvMul = uvScale ?? Vector2.one;
        BeginSmooth();
        var idx = new int[segV + 1, segU + 1];
        var unit = new Vector3[segV + 1, segU + 1];
        for (int j = 0; j <= segV; j++)
        {
            float phi = -Mathf.PI / 2f + Mathf.PI * j / segV;
            for (int i = 0; i <= segU; i++)
            {
                float u = i / (float)segU;
                float th = u * Mathf.PI * 2f - Mathf.PI;
                Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(phi), Mathf.Sin(phi), Mathf.Cos(th) * Mathf.Cos(phi));
                unit[j, i] = d;
                Vector3 q = deform != null ? deform(d) : d;
                Vector3 p = center + Vector3.Scale(q, radii);
                idx[j, i] = Vert(p, d, Vector2.Scale(new Vector2(u, j / (float)segV), uvMul) + (uvScale.HasValue ? uvOffset : Vector2.zero));
            }
        }
        for (int j = 0; j < segV; j++)
            for (int i = 0; i < segU; i++)
            {
                if (keep != null && !(keep(unit[j, i]) && keep(unit[j + 1, i]) && keep(unit[j + 1, i + 1]) && keep(unit[j, i + 1]))) continue;
                int a = idx[j, i], b = idx[j + 1, i], c = idx[j + 1, i + 1], d = idx[j, i + 1];
                Tri(a, c, b); Tri(a, d, c);
            }
        EndSmooth();
    }

    // Donut lying flat (tyres on roofs, wheels when rotated).
    public void Torus(Vector3 center, float radius, float tube, int seg = 14, int tubeSeg = 6)
    {
        BeginSmooth();
        var idx = new int[seg + 1, tubeSeg + 1];
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            for (int j = 0; j <= tubeSeg; j++)
            {
                float b = j / (float)tubeSeg * Mathf.PI * 2f;
                Vector3 n = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                idx[i, j] = Vert(center + dir * radius + n * tube, n, new Vector2(i / (float)seg * 4f, j / (float)tubeSeg));
            }
        }
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < tubeSeg; j++)
            {
                int a = idx[i, j], b = idx[i + 1, j], c = idx[i + 1, j + 1], d = idx[i, j + 1];
                Tri(a, c, b); Tri(a, d, c);
            }
        EndSmooth();
    }

    // ---------------- sheets ----------------

    // Corrugated metal sheet lying in XZ, ridges running along Z. Two-sided.
    public void Corrugated(Vector3 center, float width, float length, float amplitude = 0.025f, float wavelength = 0.15f)
    {
        int nx = Mathf.Clamp(Mathf.RoundToInt(width / wavelength * 4f), 4, 400);
        float x0 = center.x - width / 2f, z0 = center.z - length / 2f, z1 = center.z + length / 2f;
        int[] top0 = new int[nx + 1], top1 = new int[nx + 1], bot0 = new int[nx + 1], bot1 = new int[nx + 1];
        for (int i = 0; i <= nx; i++)
        {
            float x = x0 + width * i / nx;
            float ph = (x - x0) / wavelength * Mathf.PI * 2f;
            float y = center.y + Mathf.Sin(ph) * amplitude;
            float slope = Mathf.Cos(ph) * amplitude * Mathf.PI * 2f / wavelength;
            Vector3 n = new Vector3(-slope, 1f, 0f).normalized;
            top0[i] = Vert(new Vector3(x, y, z0), n, new Vector2(x, z0) + uvOffset);
            top1[i] = Vert(new Vector3(x, y, z1), n, new Vector2(x, z1) + uvOffset);
            bot0[i] = Vert(new Vector3(x, y - 0.004f, z0), -n, new Vector2(x, z0) + uvOffset);
            bot1[i] = Vert(new Vector3(x, y - 0.004f, z1), -n, new Vector2(x, z1) + uvOffset);
        }
        for (int i = 0; i < nx; i++)
        {
            Tri(top0[i], top1[i], top1[i + 1]); Tri(top0[i], top1[i + 1], top0[i + 1]);
            Tri(bot0[i], bot1[i + 1], bot1[i]); Tri(bot0[i], bot0[i + 1], bot1[i + 1]);
        }
    }

    // A tarp or cloth sheet in XZ that sags in the middle, with wrinkles. Two-sided.
    public void Sag(Vector3 center, float width, float length, float sag, int seed = 0, float wrinkle = 0.04f, int res = 8)
    {
        var rnd = new System.Random(seed);
        float ox = (float)rnd.NextDouble() * 10f, oz = (float)rnd.NextDouble() * 10f;
        int n = res;
        var top = new int[n + 1, n + 1];
        var bot = new int[n + 1, n + 1];
        var pos = new Vector3[n + 1, n + 1];
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, v = j / (float)n;
                float y = -sag * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI)
                          + wrinkle * (Mathf.PerlinNoise(ox + u * 3f, oz + v * 3f) - 0.5f) * Mathf.Sin(u * Mathf.PI);
                pos[j, i] = center + new Vector3((u - 0.5f) * width, y, (v - 0.5f) * length);
            }
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                Vector3 dx = pos[j, Mathf.Min(i + 1, n)] - pos[j, Mathf.Max(i - 1, 0)];
                Vector3 dz = pos[Mathf.Min(j + 1, n), i] - pos[Mathf.Max(j - 1, 0), i];
                Vector3 nn = Vector3.Cross(dz, dx).normalized;
                Vector2 uv = new Vector2(pos[j, i].x, pos[j, i].z) + uvOffset;
                top[j, i] = Vert(pos[j, i], nn, uv);
                bot[j, i] = Vert(pos[j, i] - nn * 0.003f, -nn, uv);
            }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                Tri(top[j, i], top[j + 1, i], top[j + 1, i + 1]); Tri(top[j, i], top[j + 1, i + 1], top[j, i + 1]);
                Tri(bot[j, i], bot[j + 1, i + 1], bot[j + 1, i]); Tri(bot[j, i], bot[j, i + 1], bot[j + 1, i + 1]);
            }
    }

    // An irregular flat blob (puddles, stains) in XZ, facing up.
    public void Blob(Vector3 center, float radius, int seed, int seg = 16, float roughness = 0.35f, float radiusZ = -1f)
    {
        var rnd = new System.Random(seed);
        float o = (float)rnd.NextDouble() * 100f;
        float rz = radiusZ < 0 ? radius : radiusZ;
        int c = Vert(center, Vector3.up, new Vector2(center.x, center.z) + uvOffset);
        var ring = new int[seg + 1];
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            float k = 1f - roughness + roughness * 2f * Mathf.PerlinNoise(o + Mathf.Cos(a) * 1.3f, o + Mathf.Sin(a) * 1.3f);
            Vector3 p = center + new Vector3(Mathf.Cos(a) * radius * k, 0, Mathf.Sin(a) * rz * k);
            ring[i] = Vert(p, Vector3.up, new Vector2(p.x, p.z) + uvOffset);
        }
        for (int i = 0; i < seg; i++) Tri(c, ring[i + 1], ring[i]);
    }

    // A straight flight of steps rising along +Z, starting at 'bottom' (front edge, centre).
    public void Stairs(Vector3 bottom, float width, float height, float depth, int steps)
    {
        float sh = height / steps, sd = depth / steps;
        for (int s = 0; s < steps; s++)
        {
            float top = sh * (s + 1);
            Box(bottom + new Vector3(0, top / 2f, sd * s + sd / 2f), new Vector3(width, top, sd), 2f, true);
        }
    }

    // ---------------- output ----------------

    public Mesh ToMesh(string name = "Procedural", bool tangents = true)
    {
        var m = new Mesh { name = name };
        if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts);
        m.SetNormals(normals);
        m.SetUVs(0, uvs);
        m.subMeshCount = subs.Count;
        for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i, false);
        m.RecalculateBounds();
        if (tangents) m.RecalculateTangents();
        return m;
    }

    public void Clear()
    {
        verts.Clear(); normals.Clear(); uvs.Clear();
        foreach (var s in subs) s.Clear();
        sub = 0;
        Matrix = Matrix4x4.identity;
    }
}
