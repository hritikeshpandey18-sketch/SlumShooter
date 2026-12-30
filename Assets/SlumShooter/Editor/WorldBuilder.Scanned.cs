using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Photo-scanned surfaces from Poly Haven (CC0, see Scanned/CREDITS.txt). When a scanned set
// exists for a material key (Scanned/<Key>/<Key>_diff.jpg, _nor.jpg, _arm.jpg) it replaces the
// procedural texture: real colour, normal detail, ambient occlusion and roughness at true
// real-world scale. The packed ARM map (AO, roughness, metal) is converted once into the two
// maps URP's Lit shader wants. Also sets up the HDRI sky and lines the sun up with it.
public static partial class WorldBuilder
{
    const string ScanFolder = "Assets/SlumShooter/Scanned";

    [System.Serializable] class ScanInfo { public string id; public float metres; }
    static Dictionary<string, float> scanMetres;
    static readonly Dictionary<string, Color> scanAverage = new Dictionary<string, Color>();

    // Average colour of a scan, so tinted materials can cancel the photo's own colour cast.
    static Color ScanAverage(string key)
    {
        if (scanAverage.TryGetValue(key, out var c)) return c;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(ScanPath(key, "diff")));
        var px = t.GetPixels32();
        double r = 0, g = 0, b = 0; int n = 0;
        for (int i = 0; i < px.Length; i += 97) { r += px[i].r; g += px[i].g; b += px[i].b; n++; }
        Object.DestroyImmediate(t);
        c = new Color((float)(r / n / 255), (float)(g / n / 255), (float)(b / n / 255), 1f);
        scanAverage[key] = c;
        return c;
    }

    static string ScanPath(string key, string suffix, string ext = "jpg") => $"{ScanFolder}/{key}/{key}_{suffix}.{ext}";
    static bool HasScan(string key) => key != null && File.Exists(ScanPath(key, "diff"));

    static float ScanMetres(string key)
    {
        if (scanMetres == null)
        {
            scanMetres = new Dictionary<string, float>();
            string json = ScanFolder + "/scanned.json";
            if (File.Exists(json))
            {
                // tiny parser for {"Key": {"id": "...", "metres": 1.0}, ...}
                var text = File.ReadAllText(json);
                foreach (var part in text.Split('}'))
                {
                    int q1 = part.IndexOf('"'); if (q1 < 0) continue;
                    int q2 = part.IndexOf('"', q1 + 1); if (q2 < 0) continue;
                    string k = part.Substring(q1 + 1, q2 - q1 - 1);
                    int mi = part.IndexOf("\"metres\":"); if (mi < 0) continue;
                    string num = part.Substring(mi + 9).Trim().TrimEnd(',', ' ', '\n', '\r');
                    if (float.TryParse(num, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                        scanMetres[k] = v;
                }
            }
        }
        return scanMetres.TryGetValue(key, out var m) ? m : 2f;
    }

    // Import settings for every scanned set, and build the URP mask maps from ARM.
    static void PrepareScans()
    {
        scanMetres = null;
        if (!Directory.Exists(ScanFolder)) return;
        foreach (var dir in Directory.GetDirectories(ScanFolder))
        {
            string key = Path.GetFileName(dir);
            if (!HasScan(key)) continue;
            string mg = ScanPath(key, "mg", "png"), ao = ScanPath(key, "ao", "png");
            if (!File.Exists(mg) || !File.Exists(ao))
            {
                var arm = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                arm.LoadImage(File.ReadAllBytes(ScanPath(key, "arm")));
                var px = arm.GetPixels32();
                var mgPx = new Color32[px.Length];
                var aoPx = new Color32[px.Length];
                for (int i = 0; i < px.Length; i++)
                {
                    mgPx[i] = new Color32(px[i].b, 0, 0, (byte)(255 - px[i].g)); // metal, smoothness = 1 - roughness
                    aoPx[i] = new Color32(px[i].r, px[i].r, px[i].r, 255);
                }
                SaveRaw(mg, mgPx, arm.width, arm.height);
                SaveRaw(ao, aoPx, arm.width, arm.height);
                Object.DestroyImmediate(arm);
                AssetDatabase.ImportAsset(mg, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(ao, ImportAssetOptions.ForceSynchronousImport);
            }
            ConfigureScan(ScanPath(key, "diff"), true, false);
            ConfigureScan(ScanPath(key, "nor"), false, true);
            ConfigureScan(mg, false, false);
            ConfigureScan(ao, false, false);
        }
    }

    static void SaveRaw(string path, Color32[] px, int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels32(px);
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    static void ConfigureScan(string path, bool srgb, bool normal)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
        if (ti == null) return;
        bool changed = ti.textureType != (normal ? TextureImporterType.NormalMap : TextureImporterType.Default) || ti.sRGBTexture != srgb || ti.anisoLevel != 8;
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = srgb;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        var android = ti.GetPlatformTextureSettings("Android");
        if (!android.overridden || android.maxTextureSize != 512)
        {
            android.overridden = true;
            android.maxTextureSize = 512;
            android.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(android);
            changed = true;
        }
        if (changed) ti.SaveAndReimport();
    }

    // Replaces a material's maps with the scanned set. smoothness scales the scan's own gloss.
    static void ApplyScan(Material m, string key, Vector2? tiling, float smoothness, float bump)
    {
        var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanPath(key, "diff"));
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanPath(key, "nor"));
        var mg = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanPath(key, "mg", "png"));
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(ScanPath(key, "ao", "png"));
        if (diff == null) return;
        m.SetTexture("_BaseMap", diff);
        m.mainTexture = diff;
        Color tint = m.GetColor("_BaseColor");
        if (Mathf.Abs(tint.r - tint.g) > 0.01f || Mathf.Abs(tint.g - tint.b) > 0.01f || tint.r < 0.99f)
        {
            // Tinted (e.g. painted plaster): neutralise the photo's colour so the paint colour shows true.
            Color avg = ScanAverage(key);
            const float target = 0.62f;
            var c = new Color(tint.r * target / Mathf.Max(0.05f, avg.r), tint.g * target / Mathf.Max(0.05f, avg.g), tint.b * target / Mathf.Max(0.05f, avg.b), 1f);
            float max = c.maxColorComponent;
            if (max > 1.6f) c *= 1.6f / max;
            c.a = 1f;
            m.SetColor("_BaseColor", c);
            m.color = c;
        }
        m.mainTextureScale = tiling ?? Vector2.one / ScanMetres(key);
        if (nor != null) { m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
        if (mg != null)
        {
            m.SetTexture("_MetallicGlossMap", mg);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", Mathf.Clamp01(0.55f + smoothness)); // multiplier on the map
            m.SetFloat("_SmoothnessTextureChannel", 0f);
        }
        if (ao != null)
        {
            m.SetTexture("_OcclusionMap", ao);
            m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_OCCLUSIONMAP");
        }
    }

    static void ClearScanMaps(Material m)
    {
        m.SetTexture("_MetallicGlossMap", null);
        m.DisableKeyword("_METALLICSPECGLOSSMAP");
        m.SetTexture("_OcclusionMap", null);
        m.DisableKeyword("_OCCLUSIONMAP");
    }

    // ---------------- HDRI sky ----------------

    // Returns a panoramic sky material from Scanned/Sky.hdr, rotated so the sun in the photo
    // lines up with 'sunYaw'; outputs the sun's height in the photo. Null if there is no HDRI.
    static Material HdriSky(float sunYaw, out float sunElevation)
    {
        sunElevation = 38f;
        string hdr = ScanFolder + "/Sky.hdr";
        if (!File.Exists(hdr)) return null;
        AssetDatabase.ImportAsset(hdr, ImportAssetOptions.ForceSynchronousImport);
        var ti = AssetImporter.GetAtPath(hdr) as TextureImporter;
        if (ti == null) return null;
        if (!ti.isReadable || ti.textureShape != TextureImporterShape.Texture2D || ti.mipmapEnabled)
        {
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.isReadable = true;
            ti.mipmapEnabled = false;
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(hdr);
        if (tex == null) return null;

        // Find the sun: the brightest pixel in the upper half of the panorama.
        float best = 0f; int bx = 0, by = 0;
        int step = Mathf.Max(1, tex.width / 512);
        for (int y = tex.height / 2; y < tex.height; y += step)
            for (int x = 0; x < tex.width; x += step)
            {
                var c = tex.GetPixel(x, y);
                float l = c.r + c.g + c.b;
                if (l > best) { best = l; bx = x; by = y; }
            }
        float u = (bx + 0.5f) / tex.width, v = (by + 0.5f) / tex.height;
        sunElevation = Mathf.Clamp((v - 0.5f) * 180f, 14f, 60f);
        // Skybox/Panoramic samples u = 0.5 - atan2(p.z, p.x) / 2pi of the view direction p after
        // turning it about Y by _Rotation (which adds _Rotation to that angle). So turn the
        // direction towards our sun onto the photo's sun.
        float yawRad = sunYaw * Mathf.Deg2Rad;
        Vector2 toSunXZ = new Vector2(-Mathf.Sin(yawRad), -Mathf.Cos(yawRad)); // light points away from the sun
        float phiSun = Mathf.Atan2(toSunXZ.y, toSunXZ.x);
        float phiPhoto = (0.5f - u) * 2f * Mathf.PI;
        float rotation = Mathf.Repeat((phiPhoto - phiSun) * Mathf.Rad2Deg, 360f);

        string path = MaterialFolder + "/W_SkyHDRI.mat";
        var shader = Shader.Find("Skybox/Panoramic");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else m.shader = shader;
        m.SetTexture("_MainTex", tex);
        m.SetFloat("_Mapping", 1f);       // latitude-longitude
        m.SetFloat("_ImageType", 0f);     // 360 degrees
        m.SetFloat("_Exposure", 0.85f);
        m.SetFloat("_Rotation", rotation);
        m.SetColor("_Tint", new Color(0.6f, 0.54f, 0.48f)); // warm dust in the air
        EditorUtility.SetDirty(m);
        Debug.Log($"[SlumShooter] HDRI sky: sun at u={u:F3} v={v:F3}, elevation {sunElevation:F0}, rotation {rotation:F0}");
        return m;
    }
}
