using System;
using System.Collections.Generic;
using UnityEngine;

// Procedural textures: tileable noise, world surfaces (plaster, brick, tin, tarp, dirt...),
// fabrics for clothes, faces, wood, and shop signs drawn with a tiny built-in pixel font.
// The level builder saves world textures as PNG assets; characters and guns make theirs at runtime.
public static class ProcTex
{
    // ---------------- noise ----------------

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xffffff) / 16777215f;
        }
    }

    static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    static float Smooth(float t) => t * t * (3f - 2f * t);

    // Value noise that repeats every 'period' units, so textures tile seamlessly.
    public static float Value(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = Smooth(x - x0), fy = Smooth(y - y0);
        int xa = Mod(x0, period), xb = Mod(x0 + 1, period), ya = Mod(y0, period), yb = Mod(y0 + 1, period);
        float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    // Fractal noise over a [0,1) tile. 'freq' = features across the tile.
    public static float Fbm(float u, float v, int freq, int octaves, int seed, float gain = 0.5f)
    {
        float sum = 0f, amp = 1f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            int f = freq << o;
            sum += Value(u * f, v * f, f, seed + o * 31) * amp;
            norm += amp;
            amp *= gain;
        }
        return sum / norm;
    }

    // Tileable cellular noise: distance to the nearest and second nearest cell point.
    public static void Cells(float u, float v, int freq, int seed, out float f1, out float f2, out float id)
    {
        float x = u * freq, y = v * freq;
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        f1 = f2 = 10f; id = 0f;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int gx = cx + i, gy = cy + j;
                int wx = Mod(gx, freq), wy = Mod(gy, freq);
                float px = gx + Hash(wx, wy, seed), py = gy + Hash(wx, wy, seed + 7);
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (d < f1) { f2 = f1; f1 = d; id = Hash(wx, wy, seed + 13); }
                else if (d < f2) f2 = d;
            }
    }

    // ---------------- texture helpers ----------------

    public static Texture2D ToTexture(Color[] px, int w, int h, string name, bool linear = false, bool repeat = true)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear)
        {
            name = name,
            wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4
        };
        t.SetPixels(px);
        t.Apply(true);
        return t;
    }

    static Color[] Fill(int size, Func<float, float, Color> f)
    {
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
        return px;
    }

    static float[] FillH(int size, Func<float, float, float> f)
    {
        var h = new float[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                h[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
        return h;
    }

    // Tangent-space normal map (encoded 0..1) from a tileable height field.
    public static Color[] NormalFromHeight(float[] h, int size, float strength)
    {
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = h[y * size + Mod(x - 1, size)], r = h[y * size + Mod(x + 1, size)];
                float d = h[Mod(y - 1, size) * size + x], u = h[Mod(y + 1, size) * size + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        return px;
    }

    static Color Grey(float g) => new Color(g, g, g, 1f);
    static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

    // ---------------- world surfaces (albedo + height) ----------------

    public struct Surface { public Color[] albedo; public float[] height; public float normalStrength; }

    public static Surface Plaster(int size, int seed)
    {
        var s = new Surface { normalStrength = 3f };
        s.height = FillH(size, (u, v) =>
        {
            Cells(u, v, 9, seed + 5, out float f1, out float f2, out _);
            float crack = Mathf.Clamp01(1f - (f2 - f1) * 14f) * (Fbm(u, v, 4, 2, seed + 9) > 0.55f ? 1f : 0f);
            return Fbm(u, v, 16, 4, seed) * 0.6f - crack * 0.5f;
        });
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.78f + Fbm(u, v, 8, 4, seed + 1) * 0.22f;
            float stain = Mathf.Clamp01((Fbm(u, v, 3, 3, seed + 2) - 0.5f) * 3f);
            float drip = Mathf.Clamp01((Fbm(u * 6f % 1f, v, 2, 3, seed + 3) - 0.62f) * 4f) * Mathf.Clamp01(1.2f - v);
            g *= 1f - stain * 0.28f - drip * 0.18f;
            int i = Mathf.Clamp((int)(v * size), 0, size - 1) * size + Mathf.Clamp((int)(u * size), 0, size - 1);
            if (s.height[i] < 0.12f) g *= 0.6f; // cracks
            var c = Grey(g);
            c.r *= 1.02f; c.b *= 0.95f;
            return c;
        });
        return s;
    }

    public static Surface Brick(int size, int seed, bool dark = false)
    {
        const int rows = 12, perRow = 4;
        var s = new Surface { normalStrength = 5f };
        float mortarV = 0.012f * rows, mortarU = 0.01f * perRow;
        float BrickMask(float u, float v, out float id)
        {
            float rv = v * rows;
            int row = Mathf.FloorToInt(rv);
            float ru = u * perRow + (row % 2 == 0 ? 0f : 0.5f);
            int col = Mathf.FloorToInt(ru);
            id = Hash(Mod(col, perRow), row, seed);
            float fu = ru - col, fv = rv - row;
            float m = Mathf.Min(Mathf.Min(fu, 1f - fu) / mortarU, Mathf.Min(fv, 1f - fv) / mortarV);
            return Mathf.Clamp01(m * 2f - 0.5f);
        }
        s.height = FillH(size, (u, v) => BrickMask(u, v, out _) * 0.8f + Fbm(u, v, 32, 3, seed) * 0.2f);
        s.albedo = Fill(size, (u, v) =>
        {
            float b = BrickMask(u, v, out float id);
            Color brick = Color.Lerp(new Color(0.55f, 0.27f, 0.18f), new Color(0.72f, 0.42f, 0.28f), id);
            if (dark) brick = Mul(brick, 0.75f);
            brick = Mul(brick, 0.85f + Fbm(u, v, 24, 3, seed + 3) * 0.3f);
            Color mortar = Grey(0.62f + Fbm(u, v, 30, 2, seed + 4) * 0.15f);
            float soot = Mathf.Clamp01((Fbm(u, v, 3, 3, seed + 6) - 0.55f) * 3f) * 0.35f;
            return Mul(Color.Lerp(mortar, brick, b), 1f - soot);
        });
        return s;
    }

    // Corrugated sheet metal: galvanised grey with rust runs. Ridges run along v.
    public static Surface Tin(int size, int seed, float rust)
    {
        var s = new Surface { normalStrength = 4f };
        s.height = FillH(size, (u, v) => Mathf.Sin(u * Mathf.PI * 2f * 8f) * 0.5f + 0.5f + Fbm(u, v, 16, 2, seed) * 0.1f);
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.62f + Fbm(u, v, 12, 3, seed + 1) * 0.18f + Mathf.Sin(u * Mathf.PI * 16f) * 0.04f;
            Color metal = new Color(g, g * 1.01f, g * 1.04f);
            float streak = Fbm(u, v * 0.15f % 1f, 16, 3, seed + 2);
            float r = Mathf.Clamp01((Fbm(u, v, 4, 4, seed + 3) * 0.7f + streak * 0.5f - (1f - rust) * 0.9f) * 2.5f);
            Color rustC = Color.Lerp(new Color(0.42f, 0.2f, 0.09f), new Color(0.62f, 0.33f, 0.14f), Fbm(u, v, 20, 2, seed + 4));
            return Color.Lerp(metal, rustC, r);
        });
        return s;
    }

    // Woven plastic tarp, light grey so a material tint makes it blue, orange, etc.
    public static Surface Tarp(int size, int seed)
    {
        var s = new Surface { normalStrength = 2f };
        s.height = FillH(size, (u, v) =>
        {
            float weave = (Mathf.Sin(u * Mathf.PI * 2f * 96f) * Mathf.Sin(v * Mathf.PI * 2f * 96f)) * 0.15f;
            return Fbm(u, v, 3, 3, seed) * 0.9f + weave;
        });
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.85f + Fbm(u, v, 6, 3, seed + 1) * 0.15f;
            float dirt = Mathf.Clamp01((Fbm(u, v, 4, 4, seed + 2) - 0.55f) * 2.5f);
            return Color.Lerp(Grey(g), new Color(0.55f, 0.5f, 0.42f), dirt * 0.5f);
        });
        return s;
    }

    public static Surface Dirt(int size, int seed, Color baseColor)
    {
        // Fine gravel (many small stones) over soft clumpy dust; no big pebble blobs.
        var s = new Surface { normalStrength = 2f };
        s.height = FillH(size, (u, v) =>
        {
            Cells(u, v, 70, seed, out float f1, out _, out float id);
            float grit = id > 0.72f ? Mathf.Clamp01(1f - f1 * 3f) * 0.35f : 0f;
            return Fbm(u, v, 10, 5, seed + 1) * 0.6f + Fbm(u, v, 40, 3, seed + 4) * 0.15f + grit;
        });
        s.albedo = Fill(size, (u, v) =>
        {
            Cells(u, v, 70, seed, out float f1, out _, out float id);
            float k = 0.84f + Fbm(u, v, 6, 5, seed + 2) * 0.28f;
            Color c = Mul(baseColor, k);
            float dark = Mathf.Clamp01((Fbm(u, v, 3, 3, seed + 3) - 0.55f) * 3f);
            c = Color.Lerp(c, Mul(baseColor, 0.7f), dark * 0.4f);
            if (id > 0.72f && f1 < 0.3f) c = Color.Lerp(c, Grey(0.5f + id * 0.25f), 0.35f);
            return c;
        });
        return s;
    }

    // Packed dusty road with two tyre ruts along v.
    public static Surface Road(int size, int seed, Color baseColor)
    {
        var s = Dirt(size, seed, baseColor);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float rut = Mathf.Exp(-Mathf.Pow((u - 0.3f) * 14f, 2f)) + Mathf.Exp(-Mathf.Pow((u - 0.72f) * 14f, 2f));
                int i = y * size + x;
                s.albedo[i] = Color.Lerp(s.albedo[i], Mul(baseColor, 0.72f), rut * 0.45f);
                s.height[i] -= rut * 0.25f;
            }
        return s;
    }

    public static Surface Concrete(int size, int seed)
    {
        var s = new Surface { normalStrength = 2.5f };
        s.height = FillH(size, (u, v) =>
        {
            float seam = (Mathf.Abs(v * 2f % 1f - 0.5f) > 0.49f ? -0.4f : 0f);
            return Fbm(u, v, 24, 4, seed) * 0.5f + seam;
        });
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.66f + Fbm(u, v, 10, 4, seed + 1) * 0.2f;
            float stain = Mathf.Clamp01((Fbm(u, v * 0.3f % 1f, 6, 3, seed + 2) - 0.5f) * 2.5f);
            float seam = Mathf.Abs(v * 2f % 1f - 0.5f) > 0.49f ? 0.75f : 1f;
            return Grey(g * (1f - stain * 0.25f) * seam);
        });
        return s;
    }

    public static Surface WoodPlanks(int size, int seed)
    {
        const int planks = 5;
        var s = new Surface { normalStrength = 3f };
        s.height = FillH(size, (u, v) =>
        {
            float fu = u * planks % 1f;
            float gap = fu < 0.03f || fu > 0.97f ? -0.6f : 0f;
            return Fbm(u * 0.2f % 1f, v, 4, 3, seed) * 0.3f + Value(u * 64f, v * 4f, 64, seed + 1) * 0.3f + gap;
        });
        s.albedo = Fill(size, (u, v) =>
        {
            int plank = Mathf.FloorToInt(u * planks);
            float tone = Hash(plank, 0, seed);
            float grain = Value(u * 96f, v * 3f + tone * 9f, 96, seed + 2);
            Color c = Color.Lerp(new Color(0.42f, 0.29f, 0.18f), new Color(0.62f, 0.46f, 0.3f), tone * 0.6f + grain * 0.4f);
            float fu = u * planks % 1f;
            if (fu < 0.03f || fu > 0.97f) c = Mul(c, 0.4f);
            float weather = Mathf.Clamp01((Fbm(u, v, 4, 3, seed + 3) - 0.5f) * 2f);
            return Color.Lerp(c, Grey(0.55f), weather * 0.35f);
        });
        return s;
    }

    // Painted metal (white so it can be tinted) with scratches, chips and grime.
    public static Surface PaintedMetal(int size, int seed)
    {
        var s = new Surface { normalStrength = 1.5f };
        s.height = FillH(size, (u, v) => Fbm(u, v, 32, 2, seed) * 0.3f);
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.9f + Fbm(u, v, 8, 3, seed + 1) * 0.1f;
            float chip = Fbm(u, v, 12, 4, seed + 2) > 0.68f ? 1f : 0f;
            float scratch = Mathf.Abs(Value(u * 4f + v * 40f, v * 2f, 40, seed + 3) - 0.5f) < 0.01f ? 1f : 0f;
            float grime = Mathf.Clamp01((Fbm(u, v, 3, 4, seed + 4) - 0.5f) * 2f) * Mathf.Clamp01(1.3f - v);
            Color c = Grey(g * (1f - grime * 0.35f));
            if (chip > 0 || scratch > 0) c = new Color(0.3f, 0.28f, 0.26f);
            return c;
        });
        return s;
    }

    // Rolling shop shutter: horizontal ribs.
    public static Surface Shutter(int size, int seed)
    {
        var s = new Surface { normalStrength = 5f };
        s.height = FillH(size, (u, v) => Mathf.Abs(Mathf.Sin(v * Mathf.PI * 2f * 14f)) * 0.8f + Fbm(u, v, 16, 2, seed) * 0.1f);
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.55f + Fbm(u, v, 10, 3, seed + 1) * 0.2f;
            float rust = Mathf.Clamp01((Fbm(u, v, 5, 4, seed + 2) - 0.58f) * 3f);
            float groove = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 2f * 14f)) < 0.15f ? 0.6f : 1f;
            return Mul(Color.Lerp(Grey(g), new Color(0.5f, 0.27f, 0.12f), rust), groove);
        });
        return s;
    }

    public static Surface Sack(int size, int seed)
    {
        var s = new Surface { normalStrength = 2f };
        s.height = FillH(size, (u, v) => (Mathf.Sin(u * Mathf.PI * 2f * 64f) + Mathf.Sin(v * Mathf.PI * 2f * 64f)) * 0.15f + Fbm(u, v, 4, 3, seed) * 0.6f);
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.82f + Fbm(u, v, 8, 3, seed + 1) * 0.15f;
            Color c = Grey(g);
            float band = v % 0.5f;
            if (band > 0.08f && band < 0.11f) c = Color.Lerp(c, new Color(0.25f, 0.45f, 0.7f), 0.7f);
            float dirt = Mathf.Clamp01((Fbm(u, v, 4, 4, seed + 2) - 0.5f) * 2f);
            return Color.Lerp(c, new Color(0.55f, 0.48f, 0.38f), dirt * 0.4f);
        });
        return s;
    }

    public static Surface Clay(int size, int seed)
    {
        var s = new Surface { normalStrength = 1.5f };
        s.height = FillH(size, (u, v) => Fbm(u, v, 16, 3, seed) * 0.4f + Mathf.Sin(v * Mathf.PI * 2f * 10f) * 0.05f);
        s.albedo = Fill(size, (u, v) =>
        {
            float g = 0.85f + Fbm(u, v, 12, 3, seed + 1) * 0.2f;
            float speck = Hash((int)(u * 300), (int)(v * 300), seed) > 0.97f ? 0.75f : 1f;
            return Grey(g * speck);
        });
        return s;
    }

    // Glass-and-concrete tower facade for the rich skyline.
    public static Surface Facade(int size, int seed)
    {
        const int cols = 8, rows = 16;
        var s = new Surface { normalStrength = 3f };
        float Win(float u, float v) { float fu = u * cols % 1f, fv = v * rows % 1f; return fu > 0.12f && fu < 0.88f && fv > 0.2f && fv < 0.9f ? 1f : 0f; }
        s.height = FillH(size, (u, v) => 1f - Win(u, v) * 0.5f);
        s.albedo = Fill(size, (u, v) =>
        {
            if (Win(u, v) < 0.5f) return Grey(0.72f + Fbm(u, v, 16, 2, seed) * 0.12f);
            int cx = Mathf.FloorToInt(u * cols), cy = Mathf.FloorToInt(v * rows);
            float h = Hash(cx, cy, seed);
            float fv = v * rows % 1f;
            Color glass = Color.Lerp(new Color(0.28f, 0.36f, 0.42f), new Color(0.62f, 0.7f, 0.76f), fv * 0.6f + h * 0.4f);
            if (h > 0.85f) glass = new Color(0.8f, 0.76f, 0.62f); // blinds drawn
            return glass;
        });
        return s;
    }

    // Smooth tileable noise in R and G, used for water ripples.
    public static Color[] RippleNoise(int size, int seed) =>
        Fill(size, (u, v) => new Color(Fbm(u, v, 4, 4, seed), Fbm(u, v, 4, 4, seed + 50), 0.5f, 1f));

    // ---------------- shop signs ----------------

    public static readonly string[] SignTexts =
    {
        "MOBILE REPAIR", "CHAI & SNACKS", "KIRANA STORE", "RAJU TAILORS", "SAI CLINIC", "NEW HAIR SALOON", "SCRAP DEALER", "HOTEL ANNAPURNA"
    };
    static readonly Color[] SignBack =
    {
        new Color(0.85f, 0.12f, 0.1f), new Color(0.95f, 0.75f, 0.1f), new Color(0.1f, 0.35f, 0.7f), new Color(0.1f, 0.5f, 0.3f),
        new Color(0.95f, 0.95f, 0.92f), new Color(0.55f, 0.1f, 0.45f), new Color(0.15f, 0.15f, 0.15f), new Color(0.9f, 0.45f, 0.1f)
    };
    static readonly Color[] SignInk =
    {
        new Color(1f, 0.95f, 0.6f), new Color(0.6f, 0.05f, 0.05f), Color.white, new Color(1f, 0.9f, 0.3f),
        new Color(0.1f, 0.45f, 0.2f), new Color(1f, 0.85f, 0.95f), new Color(0.95f, 0.8f, 0.2f), Color.white
    };

    // An atlas of 8 signboards stacked vertically (row i spans v = i/8 .. (i+1)/8).
    // 'glow' gives the emission map: only the letters and border light up.
    public static Color[] SignAtlas(int w, int h, bool glow)
    {
        var px = new Color[w * h];
        int rowH = h / SignTexts.Length;
        for (int r = 0; r < SignTexts.Length; r++)
        {
            Color back = glow ? new Color(0.05f, 0.05f, 0.05f) : SignBack[r];
            Color ink = SignInk[r];
            for (int y = 0; y < rowH; y++)
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 4 || x >= w - 4 || y < 4 || y >= rowH - 4;
                    float n = Fbm(x / (float)w, (r * rowH + y) / (float)h, 8, 3, r);
                    px[(r * rowH + y) * w + x] = border ? (glow ? ink * 0.8f : Mul(ink, 0.9f)) : Mul(back, glow ? 1f : 0.85f + n * 0.2f);
                }
            DrawText(px, w, SignTexts[r], ink, 8, r * rowH + 8, w - 16, rowH - 16);
        }
        return px;
    }

    const string Glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789&-.'/";
    static readonly string[] Font =
    {
        "01110100011000111111100011000110001","11110100011000111110100011000111110","01110100011000010000100001000101110",
        "11110100011000110001100011000111110","11111100001000011110100001000011111","11111100001000011110100001000010000",
        "01110100011000010111100011000101111","10001100011000111111100011000110001","01110001000010000100001000010001110",
        "00111000100001000010000101001001100","10001100101010011000101001001010001","10000100001000010000100001000011111",
        "10001110111010110101100011000110001","10001100011100110101100111000110001","01110100011000110001100011000101110",
        "11110100011000111110100001000010000","01110100011000110001101011001001101","11110100011000111110101001001010001",
        "01111100001000001110000010000111110","11111001000010000100001000010000100","10001100011000110001100011000101110",
        "10001100011000110001100010101000100","10001100011000110101101011010101010","10001100010101000100010101000110001",
        "10001100010101000100001000010000100","11111000010001000100010001000011111","01110100011001110101110011000101110",
        "00100011000010000100001000010001110","01110100010000100010001000100011111","11111000100010000010000011000101110",
        "00010001100101010010111110001000010","11111100001111000001000011000101110","00110010001000011110100011000101110",
        "11111000010001000100010000100001000","01110100011000101110100011000101110","01110100011000101111000010001001100",
        "01100100101010001000101011001001101","00000000000000011111000000000000000","00000000000000000000000000110001100",
        "01100001000100000000000000000000000","00001000100001000100010000100010000"
    };

    // Draws text with the 5x7 pixel font, scaled to fit the box, centred.
    public static void DrawText(Color[] px, int w, string text, Color ink, int x0, int y0, int boxW, int boxH)
    {
        int cell = Mathf.Max(1, Mathf.Min(boxW / Mathf.Max(1, text.Length * 6 - 1), boxH / 7));
        int textW = (text.Length * 6 - 1) * cell;
        int sx = x0 + (boxW - textW) / 2, sy = y0 + (boxH - 7 * cell) / 2;
        for (int c = 0; c < text.Length; c++)
        {
            int g = Glyphs.IndexOf(char.ToUpperInvariant(text[c]));
            if (g < 0) continue;
            string bits = Font[g];
            for (int row = 0; row < 7; row++)
                for (int col = 0; col < 5; col++)
                {
                    if (bits[row * 5 + col] != '1') continue;
                    for (int dy = 0; dy < cell; dy++)
                        for (int dx = 0; dx < cell; dx++)
                        {
                            int x = sx + (c * 6 + col) * cell + dx;
                            int y = sy + (6 - row) * cell + dy; // row 0 is the top of the glyph
                            if (x >= 0 && x < w && y >= 0 && y * w + x < px.Length) px[y * w + x] = ink;
                        }
                }
        }
    }

    // ---------------- runtime: fabrics, skin, faces, wood ----------------

    public enum Fabric { Plain, StripesH, StripesV, Checks, Denim, Camo, Leather, Rib, Dots, Skin, Floral }

    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    // A 128px fabric tile. Plain/Rib/Leather/Skin are white so a material colour tints them;
    // patterned fabrics bake their two colours in.
    public static Texture2D FabricTexture(Fabric kind, Color a, Color b)
    {
        string key = "F" + (int)kind + ColorUtility.ToHtmlStringRGB(a) + ColorUtility.ToHtmlStringRGB(b);
        if (kind == Fabric.Plain || kind == Fabric.Rib || kind == Fabric.Leather || kind == Fabric.Skin) key = "F" + (int)kind;
        if (cache.TryGetValue(key, out var t) && t != null) return t;
        const int size = 128;
        int seed = key.GetHashCode() & 0xffff;
        Color[] px = Fill(size, (u, v) =>
        {
            float weave = 0.94f + 0.06f * Mathf.Sin(u * Mathf.PI * 2f * 64f) * Mathf.Sin(v * Mathf.PI * 2f * 64f);
            float n = Fbm(u, v, 8, 3, seed);
            switch (kind)
            {
                case Fabric.StripesH: return Mul((v * 8f % 1f) < 0.5f ? a : b, weave);
                case Fabric.StripesV: return Mul((u * 10f % 1f) < 0.18f ? b : a, weave);
                case Fabric.Checks:
                {
                    bool cu = (u * 4f % 1f) < 0.5f, cv = (v * 4f % 1f) < 0.5f;
                    Color c = cu && cv ? b : (cu || cv ? Color.Lerp(a, b, 0.45f) : a);
                    if ((u * 4f % 1f) > 0.9f || (v * 4f % 1f) > 0.9f) c = Color.Lerp(c, Color.white, 0.35f);
                    return Mul(c, weave);
                }
                case Fabric.Denim:
                {
                    float twill = 0.85f + 0.15f * Mathf.Sin((u + v) * Mathf.PI * 2f * 48f);
                    return Mul(Color.Lerp(a, Color.white, (Fbm(u, v, 4, 3, seed + 1) - 0.4f) * 0.35f), twill * (0.9f + n * 0.15f));
                }
                case Fabric.Camo:
                {
                    float m1 = Fbm(u, v, 3, 3, seed + 2), m2 = Fbm(u, v, 4, 3, seed + 3);
                    return m1 > 0.55f ? Mul(b, 0.8f) : (m2 > 0.55f ? Mul(a, 0.7f) : a);
                }
                case Fabric.Leather: return Grey((0.82f + n * 0.25f) * (Fbm(u, v, 24, 2, seed + 4) > 0.75f ? 0.8f : 1f));
                case Fabric.Rib: return Grey(0.88f + 0.12f * Mathf.Sin(u * Mathf.PI * 2f * 24f));
                case Fabric.Dots:
                {
                    float du = u * 6f % 1f - 0.5f, dv = v * 6f % 1f - 0.5f;
                    if ((Mathf.FloorToInt(v * 6f) & 1) == 1) du = (u * 6f + 0.5f) % 1f - 0.5f;
                    return Mul(du * du + dv * dv < 0.04f ? b : a, weave);
                }
                case Fabric.Skin: return Grey(0.92f + n * 0.12f);
                case Fabric.Floral:
                {
                    // Loud printed shirt: big petalled flowers in b, leaves in a darker green-gold, on base a.
                    Cells(u, v, 5, seed, out float f1, out _, out float id);
                    Cells(u + 0.37f, v + 0.21f, 7, seed + 9, out float g1, out _, out float gid);
                    float ang = Mathf.Atan2(v * 5f % 1f - 0.5f, u * 5f % 1f - 0.5f);
                    float petal = 0.26f + 0.08f * Mathf.Cos(ang * 5f + id * 6f);
                    Color leaf = Color.Lerp(new Color(0.55f, 0.5f, 0.2f), a, 0.35f);
                    Color c = a;
                    if (g1 < 0.22f && gid > 0.35f) c = leaf;
                    if (f1 < petal) c = Color.Lerp(b, new Color(1f, 0.85f, 0.55f), Mathf.Clamp01(0.5f - f1 * 3f));
                    if (f1 < 0.05f) c = new Color(0.95f, 0.8f, 0.3f);
                    return Mul(c, weave * (0.92f + n * 0.1f));
                }
                default: return Grey(weave * (0.9f + n * 0.12f));
            }
        });
        t = ToTexture(px, size, size, key);
        cache[key] = t;
        return t;
    }

    public struct FaceParams
    {
        public Color skin, lips, iris, brow;
        public float browThickness, stubble, age;
        public bool female, bindi, kohl;
    }

    // The face is painted onto the head's sphere UVs: u wraps around (front at 0.5), v runs bottom to top.
    // Features are placed in front-view metres, matching the head radii used by CharacterRig.
    public static Texture2D FaceTexture(FaceParams f, Vector3 headRadii)
    {
        string key = string.Format("Face{0}{1}{2}{3:F2}{4:F2}{5:F1}{6}{7}{8}", ColorUtility.ToHtmlStringRGB(f.skin), ColorUtility.ToHtmlStringRGB(f.lips),
            ColorUtility.ToHtmlStringRGB(f.brow), f.browThickness, f.stubble, f.age, f.female, f.bindi, f.kohl);
        if (cache.TryGetValue(key, out var t) && t != null) return t;
        const int W = 256, H = 256;
        var px = new Color[W * H];
        int seed = key.GetHashCode() & 0xffff;
        Color white = new Color(0.93f, 0.9f, 0.86f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                float th = u * Mathf.PI * 2f - Mathf.PI, ph = -Mathf.PI / 2f + Mathf.PI * v;
                float dx = Mathf.Sin(th) * Mathf.Cos(ph), dy = Mathf.Sin(ph), dz = Mathf.Cos(th) * Mathf.Cos(ph);
                float fx = dx * headRadii.x, fy = dy * headRadii.y;
                float ax = Mathf.Abs(fx);
                float n = Fbm(u, v, 16, 3, seed);
                Color c = Mul(f.skin, 0.94f + n * 0.1f);
                // cheeks a little warmer, eye sockets a little darker
                c = Color.Lerp(c, Mul(f.skin, 0.8f), Ell(ax - 0.03f, fy - 0.008f, 0.022f, 0.014f) * 0.5f * Mathf.Clamp01(dz * 3f));
                c = Color.Lerp(c, new Color(c.r * 1.06f, c.g * 0.95f, c.b * 0.92f), Ell(ax - 0.045f, fy + 0.03f, 0.025f, 0.02f) * 0.5f);
                if (dz > 0.2f)
                {
                    // stubble / beard shadow on jaw and upper lip
                    float jaw = Mathf.Clamp01((-fy - 0.025f) * 30f) * (1f - Ell(fx, fy + 0.045f, 0.022f, 0.008f));
                    float lip = Ell(fx, fy + 0.033f, 0.022f, 0.006f);
                    c = Color.Lerp(c, Mul(f.brow, 1.2f), Mathf.Max(jaw, lip) * f.stubble * 0.75f);
                    // eyes
                    float ex = ax - 0.031f, ey = fy - 0.012f;
                    float eye = Ell(ex, ey, 0.012f, 0.0055f);
                    if (eye > 0f)
                    {
                        Color e = white;
                        float iris = Ell(ex + 0.001f, ey, 0.0055f, 0.0055f);
                        e = Color.Lerp(e, f.iris, iris);
                        e = Color.Lerp(e, Color.black, Ell(ex + 0.001f, ey, 0.0025f, 0.0025f));
                        c = Color.Lerp(c, e, eye);
                    }
                    // eyelid line and lashes / kohl
                    float lid = Ell(ex, ey - 0.004f, 0.0135f, 0.0025f) * (1f - eye);
                    c = Color.Lerp(c, Mul(f.brow, 0.6f), lid * (f.kohl ? 0.95f : 0.6f));
                    // brows, slightly arched
                    float by = fy - 0.031f - 0.004f * (1f - Mathf.Pow((ax - 0.032f) / 0.018f, 2f));
                    float brow = Ell(ax - 0.032f, by, 0.019f, 0.0022f + f.browThickness * 0.0035f);
                    c = Color.Lerp(c, f.brow, brow * 0.95f);
                    // mouth
                    float mouth = Ell(fx, fy + 0.046f, 0.02f, 0.0055f);
                    c = Color.Lerp(c, f.lips, mouth * 0.85f);
                    c = Color.Lerp(c, Mul(f.lips, 0.5f), Ell(fx, fy + 0.046f, 0.019f, 0.0012f) * 0.8f);
                    // nostril shadows and smile lines with age
                    c = Color.Lerp(c, Mul(f.skin, 0.6f), Ell(ax - 0.008f, fy + 0.022f, 0.004f, 0.0025f) * 0.8f);
                    float fold = Ell(ax - 0.026f - (fy + 0.03f) * 0.4f, fy + 0.03f, 0.002f, 0.016f);
                    c = Color.Lerp(c, Mul(f.skin, 0.75f), fold * (0.25f + f.age * 0.5f));
                    if (f.age > 0.5f) c = Color.Lerp(c, Mul(f.skin, 0.8f), Ell(fx, fy - 0.055f, 0.03f, 0.0015f) * f.age * 0.6f);
                    if (f.bindi) c = Color.Lerp(c, new Color(0.75f, 0.05f, 0.08f), Ell(fx, fy - 0.045f, 0.0035f, 0.0035f));
                }
                px[y * W + x] = c;
            }
        t = ToTexture(px, W, H, key, false, false);
        t.wrapModeU = TextureWrapMode.Repeat;
        cache[key] = t;
        return t;
    }

    // 1 inside an ellipse centred on (x, y) with soft edges, 0 outside.
    static float Ell(float x, float y, float rx, float ry)
    {
        float d = (x * x) / (rx * rx) + (y * y) / (ry * ry);
        return Mathf.Clamp01((1f - d) * 4f);
    }

    public static Texture2D WoodTexture()
    {
        if (cache.TryGetValue("Wood", out var t) && t != null) return t;
        const int size = 128;
        var px = Fill(size, (u, v) =>
        {
            float grain = Value(u * 6f, v * 48f + Fbm(u, v, 4, 2, 3) * 6f, 48, 9);
            return Color.Lerp(new Color(0.36f, 0.2f, 0.1f), new Color(0.55f, 0.33f, 0.17f), grain);
        });
        t = ToTexture(px, size, size, "Wood");
        cache["Wood"] = t;
        return t;
    }
}
