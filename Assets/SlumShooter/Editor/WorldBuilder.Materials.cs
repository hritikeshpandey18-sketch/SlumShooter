using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Procedural textures (saved as PNG assets with normal maps) and the world's materials:
// plaster, brick, corrugated tin, tarps, dirt, road, concrete, wood, painted metal, shutters,
// sacks, clay, glass facades, shop signs (lit and unlit), emissive lights and puddle water.
public static partial class WorldBuilder
{
    public const string GenFolder = "Assets/SlumShooter/Generated";
    const string TexFolder = GenFolder + "/Textures";
    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

    static void GenerateTextures()
    {
        Directory.CreateDirectory(TexFolder);
        textures.Clear();
        AssetDatabase.StartAssetEditing();
        try
        {
            SaveSurface("Plaster", ProcTex.Plaster(512, 11));
            SaveSurface("Brick", ProcTex.Brick(512, 12));
            SaveSurface("BrickDark", ProcTex.Brick(512, 13, true));
            SaveSurface("Tin", ProcTex.Tin(512, 14, 0.25f));
            SaveSurface("TinRust", ProcTex.Tin(512, 15, 0.8f));
            SaveSurface("Tarp", ProcTex.Tarp(512, 16));
            SaveSurface("Dirt", ProcTex.Dirt(512, 17, Hex("#A48E70")));
            SaveSurface("Road", ProcTex.Road(512, 18, Hex("#BFAA88")));
            SaveSurface("Concrete", ProcTex.Concrete(512, 19));
            SaveSurface("Wood", ProcTex.WoodPlanks(512, 20));
            SaveSurface("Metal", ProcTex.PaintedMetal(512, 21));
            SaveSurface("Shutter", ProcTex.Shutter(512, 22));
            SaveSurface("Sack", ProcTex.Sack(256, 23));
            SaveSurface("Clay", ProcTex.Clay(256, 24));
            SaveSurface("Facade", ProcTex.Facade(512, 25));
            WritePng("Signs", ProcTex.SignAtlas(512, 512, false), 512, 512);
            WritePng("SignsGlow", ProcTex.SignAtlas(512, 512, true), 512, 512);
            WritePng("Ripple", ProcTex.RippleNoise(256, 26), 256, 256);
            WritePng("Flare", FlarePixels(128), 128, 128);
            WritePng("Hoarding", HoardingPixels(1024, 128), 1024, 128);
        }
        finally { AssetDatabase.StopAssetEditing(); }

        foreach (var name in new List<string>(pendingImports.Keys)) ConfigureTexture(name, pendingImports[name]);
        pendingImports.Clear();
        PrepareScans();
    }

    enum TexKind { Color, Normal, Linear, Clamp }
    static readonly Dictionary<string, TexKind> pendingImports = new Dictionary<string, TexKind>();

    static void SaveSurface(string name, ProcTex.Surface s)
    {
        int size = Mathf.RoundToInt(Mathf.Sqrt(s.albedo.Length));
        WritePng(name, s.albedo, size, size);
        WritePng(name + "_N", ProcTex.NormalFromHeight(s.height, size, s.normalStrength), size, size, TexKind.Normal);
    }

    static void WritePng(string name, Color[] px, int w, int h, TexKind kind = TexKind.Color)
    {
        if (name == "Ripple") kind = TexKind.Linear;
        if (name == "Flare" || name == "Signs" || name == "SignsGlow" || name == "Hoarding") kind = TexKind.Clamp;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(px);
        t.Apply();
        File.WriteAllBytes(TexFolder + "/" + name + ".png", t.EncodeToPNG());
        Object.DestroyImmediate(t);
        pendingImports[name] = kind;
    }

    static void ConfigureTexture(string name, TexKind kind)
    {
        string path = TexFolder + "/" + name + ".png";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = kind == TexKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = kind == TexKind.Color || kind == TexKind.Clamp;
            ti.wrapMode = kind == TexKind.Clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.alphaSource = name == "Flare" ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }
        textures[name] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D Tex(string name)
    {
        if (name == null) return null;
        if (textures.TryGetValue(name, out var t) && t != null) return t;
        t = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/" + name + ".png");
        textures[name] = t;
        return t;
    }

    // A star-shaped glow for muzzle flashes and sparks.
    static Color[] FlarePixels(int n)
    {
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 3f)), 8f) * Mathf.Clamp01(1f - r);
                float core = Mathf.Clamp01(1f - r * 1.6f);
                float a = Mathf.Clamp01(core * core + spikes * 0.8f);
                px[y * n + x] = new Color(1f, 0.85f + 0.15f * core, 0.6f + 0.4f * core, a);
            }
        return px;
    }

    // The developer's hoarding on the Tower Site fence.
    static Color[] HoardingPixels(int w, int h)
    {
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = ProcTex.Fbm(x / (float)w, y / (float)h, 8, 3, 3);
                Color c = Color.Lerp(Hex("#1F5FA0"), Hex("#2F7FC1"), y / (float)h) * (0.92f + n * 0.12f);
                if (y < 10 || y > h - 10) c = Hex("#E3B630");
                c.a = 1f;
                px[y * w + x] = c;
            }
        ProcTex.DrawText(px, w, "SKYLINE TOWERS - LUXURY LIVING - COMING SOON", Color.white, 20, 18, w - 40, h - 36);
        return px;
    }

    // ---------------- materials ----------------

    static Shader LitShader()
    {
        var s = Shader.Find("Universal Render Pipeline/Lit");
        return s != null ? s : Shader.Find("Standard");
    }

    // A textured world material. 'metres' = how many metres one repeat of the texture covers.
    static Material WMat(string name, string tex, Color color, float metres, float smoothness = 0.1f, float metallic = 0f,
        bool normal = true, Color emission = default, string emissionTex = null, Vector2? tiling = null, float bump = 1f)
    {
        if (materials.TryGetValue(name, out var cached)) return cached;
        string path = MaterialFolder + "/W_" + name.Replace("#", "") + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(LitShader()); AssetDatabase.CreateAsset(m, path); }
        else m.shader = LitShader();
        m.SetColor("_BaseColor", color);
        m.color = color;
        var t = Tex(tex);
        m.SetTexture("_BaseMap", t);
        m.mainTexture = t;
        m.mainTextureScale = tiling ?? Vector2.one / Mathf.Max(0.01f, metres);
        var n = normal ? Tex(tex + "_N") : null;
        if (n != null)
        {
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
        }
        else { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.SetTexture("_EmissionMap", Tex(emissionTex));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }
        ClearScanMaps(m);
        if (HasScan(tex) && tex != "Facade") ApplyScan(m, tex, tiling, smoothness, Mathf.Max(1f, bump));
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        materials[name] = m;
        return m;
    }

    static Material Plaster(string hex) => WMat("Plaster" + hex, "Plaster", Hex(hex), 2.5f, 0.06f);
    static Material BrickM => WMat("Brick", "Brick", Color.white, 1.2f, 0.08f, 0f, true, default, null, null, 1.2f);
    static Material BrickDarkM => WMat("BrickDark", "BrickDark", Color.white, 1.2f, 0.08f);
    static Material TinM => WMat("Tin", "Tin", Color.white, 1.2f, 0.45f, 0.55f);
    static Material TinRustM => WMat("TinRust", "TinRust", Color.white, 1.2f, 0.25f, 0.3f);
    static Material Tarp(string hex) => WMat("Tarp" + hex, "Tarp", Hex(hex), 1.6f, 0.35f);
    static Material DirtM => WMat("Dirt", "Dirt", Color.white, 5f, 0.05f);
    static Material LaneM => WMat("Lane", HasScan("Lane") ? "Lane" : "Dirt", HasScan("Lane") ? Hex("#C9BBA6") : Hex("#E4DCCB"), 4f, 0.05f);
    static Material RoadM => WMat("Road", "Road", Color.white, 7f, 0.08f);
    static Material ConcreteM => WMat("Concrete", "Concrete", Color.white, 3f, 0.12f);
    static Material Concrete(string hex) => WMat("Concrete" + hex, "Concrete", Hex(hex), 3f, 0.12f);
    static Material WoodM => WMat("Wood", "Wood", Color.white, 1.8f, 0.15f);
    static Material Metal(string hex, float smooth = 0.45f) => WMat("Metal" + hex + smooth.ToString("F1"), "Metal", Hex(hex), 1.5f, smooth, 0.25f);
    static Material ShutterM => WMat("Shutter", "Shutter", Color.white, 1.4f, 0.35f, 0.4f);
    static Material Sack(string hex) => WMat("Sack" + hex, "Sack", Hex(hex), 0.9f, 0.05f);
    static Material Clay(string hex) => WMat("Clay" + hex, "Clay", Hex(hex), 0.8f, 0.15f);
    static Material FacadeM(string hex) => WMat("Facade" + hex, "Facade", Hex(hex), 1f, 0.6f, 0.2f, true, default, null, new Vector2(1f / 24f, 1f / 48f));
    static Material GlassM => WMat("Glass", null, Hex("#1C2428"), 1f, 0.92f, 0.1f, false);
    static Material InteriorM => WMat("Interior", null, Hex("#17130F"), 1f, 0.05f, 0f, false);
    static Material SignsM => WMat("Signs", "Signs", Color.white, 1f, 0.3f, 0f, false, default, null, Vector2.one);
    static Material SignsGlowM => WMat("SignsGlow", "Signs", Color.white, 1f, 0.5f, 0f, false, new Color(2.4f, 2.4f, 2.4f), "SignsGlow", Vector2.one);
    static Material HoardingM => WMat("Hoarding", "Hoarding", Color.white, 1f, 0.3f, 0f, false, default, null, Vector2.one);
    static Material Glow(string hex, float intensity) => WMat("Glow" + hex + intensity.ToString("F1"), null, Hex(hex), 1f, 0.6f, 0f, false, Hex(hex) * intensity);
    static Material RubberM => WMat("Rubber", null, Hex("#151515"), 1f, 0.2f, 0f, false);
    static Material StoneM => WMat("Stone", "Concrete", Hex("#8C8579"), 0.6f, 0.15f);

    static Material WaterMaterial()
    {
        string path = MaterialFolder + "/W_PlanarWater.mat";
        var shader = Shader.Find("SlumShooter/PlanarWater");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else m.shader = shader;
        m.SetTexture("_NoiseTex", Tex("Ripple"));
        m.SetColor("_BaseColor", Hex("#2E2A22"));
        EditorUtility.SetDirty(m);
        return m;
    }

    // Additive glow for muzzle flashes and impact sparks (URP particle shader).
    static Material FlashMaterial()
    {
        string path = MaterialFolder + "/W_Flash.mat";
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else m.shader = shader;
        m.SetTexture("_BaseMap", Tex("Flare"));
        m.mainTexture = Tex("Flare");
        m.SetColor("_BaseColor", new Color(4f, 2.8f, 1.5f, 1f));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3100;
        m.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(m);
        return m;
    }
}
