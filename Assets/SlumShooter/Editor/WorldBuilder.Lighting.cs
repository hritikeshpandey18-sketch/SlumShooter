using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Lighting and the camera look: hazy procedural sky, warm sun (mixed: baked bounce light,
// real-time shadows), exponential fog, baked lightmaps with ambient occlusion, light probes
// for people and props, a reflection probe, and post-processing (ACES tone mapping, colour
// grading, bloom, motion blur, vignette, film grain).
public static partial class WorldBuilder
{
    static Light sunLight;

    static void SetupLighting()
    {
        string skyPath = MaterialFolder + "/W_Sky.mat";
        var skyShader = Shader.Find("Skybox/Procedural");
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null) { sky = new Material(skyShader); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.SetFloat("_SunDisk", 2f);
        sky.SetFloat("_SunSize", 0.045f);
        sky.SetFloat("_SunSizeConvergence", 4f);
        sky.SetFloat("_AtmosphereThickness", 1.35f);
        sky.SetColor("_SkyTint", Hex("#A8A59C"));
        sky.SetColor("_GroundColor", Hex("#7D6E5C"));
        sky.SetFloat("_Exposure", 1.2f);
        EditorUtility.SetDirty(sky);

        sunLight = new GameObject("Sun").AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.color = Hex("#FFE3BC");
        sunLight.intensity = 2.1f;
        sunLight.shadows = LightShadows.Soft;
        sunLight.shadowStrength = 0.85f;
        sunLight.lightmapBakeType = LightmapBakeType.Mixed;
        sunLight.transform.rotation = Quaternion.Euler(38f, -38f, 0f);

        // Prefer the photographed sky (Poly Haven HDRI) when it is there; the sun follows it.
        var hdri = HdriSky(-38f, out float sunElev);
        if (hdri != null)
        {
            sky = hdri;
            sunLight.transform.rotation = Quaternion.Euler(sunElev, -38f, 0f);
            // Golden hour: a low sun is warmer and a little softer.
            float golden = Mathf.InverseLerp(40f, 14f, sunElev);
            sunLight.color = Color.Lerp(Hex("#FFE3BC"), Hex("#FFB877"), golden);
            sunLight.intensity = Mathf.Lerp(2.1f, 2.5f, golden);
            RenderSettings.fogColor = Color.Lerp(Hex("#CFC6B4"), Hex("#D8B48E"), golden);
        }

        RenderSettings.sun = sunLight;
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.05f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 0.8f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0065f;
        if (hdri == null) RenderSettings.fogColor = Hex("#CFC6B4");
    }

    static void ConfigureLightmapping(bool bake)
    {
        string path = GenFolder + "/SlumLighting.lighting";
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
        if (ls == null) { ls = new LightingSettings { name = "SlumLighting" }; AssetDatabase.CreateAsset(ls, path); }
        ls.bakedGI = bake;
        ls.realtimeGI = false;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
        ls.lightmapResolution = 2.5f;
        ls.lightmapPadding = 2;
        ls.lightmapMaxSize = 2048;
        ls.directSampleCount = 16;
        ls.indirectSampleCount = 96;
        ls.environmentSampleCount = 96;
        ls.maxBounces = 2;
        ls.ao = true;
        ls.aoMaxDistance = 1.4f;
        ls.aoExponentIndirect = 1f;
        ls.aoExponentDirect = 0.3f;
        ls.directionalityMode = LightmapsMode.NonDirectional;
        ls.lightmapCompression = LightmapCompression.NormalQuality;
        ls.autoGenerate = false;
        EditorUtility.SetDirty(ls);
        Lightmapping.lightingSettings = ls;
    }

    // Probes so people, guns and instanced props pick up the baked bounce light.
    static void BuildProbes()
    {
        var positions = new List<Vector3>();
        for (float x = -112f; x <= 112f; x += 8f)
            for (float z = -118f; z <= 198f; z += 8f)
                foreach (float y in new[] { 0.9f, 3.8f, 9f })
                {
                    var p = new Vector3(x, y, z);
                    if (!Physics.CheckSphere(p, 0.35f, ~0, QueryTriggerInteraction.Ignore)) positions.Add(p);
                }
        var go = new GameObject("LightProbes");
        go.AddComponent<LightProbeGroup>().probePositions = positions.ToArray();

        var rp = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
        rp.transform.position = new Vector3(0f, 12f, 40f);
        rp.mode = ReflectionProbeMode.Baked;
        rp.size = new Vector3(240f, 60f, 340f);
        rp.resolution = 128;
        rp.boxProjection = false;
        rp.intensity = 0.9f;
    }

    static void BuildPostProcessing(Camera cam)
    {
        string path = GenFolder + "/PostFX.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        var tone = Add<Tonemapping>();
        tone.mode.Override(TonemappingMode.ACES);

        var color = Add<ColorAdjustments>();
        color.postExposure.Override(0.35f);
        color.contrast.Override(20f);
        color.saturation.Override(-4f);
        color.colorFilter.Override(new Color(1f, 0.97f, 0.92f));

        var wb = Add<WhiteBalance>();
        wb.temperature.Override(14f);
        wb.tint.Override(2f);

        var split = Add<SplitToning>();
        split.shadows.Override(new Color(0.45f, 0.53f, 0.58f));
        split.highlights.Override(new Color(1f, 0.8f, 0.58f));
        split.balance.Override(-15f);

        var bloom = Add<Bloom>();
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.75f);
        bloom.scatter.Override(0.68f);
        bloom.tint.Override(new Color(1f, 0.93f, 0.85f));
        bloom.highQualityFiltering.Override(true);

        var blur = Add<MotionBlur>();
        blur.mode.Override(MotionBlurMode.CameraOnly);
        blur.quality.Override(MotionBlurQuality.Medium);
        blur.intensity.Override(0.32f);
        blur.clamp.Override(0.06f);

        var vignette = Add<Vignette>();
        vignette.intensity.Override(0.27f);
        vignette.smoothness.Override(0.42f);

        var grain = Add<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.16f);
        grain.response.Override(0.8f);

        var ca = Add<ChromaticAberration>();
        ca.intensity.Override(0.05f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volGo = new GameObject("PostProcessing");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;
        vol.sharedProfile = profile;

        var gq = new GameObject("GraphicsQuality").AddComponent<GraphicsQuality>();
        gq.postVolume = vol;

        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.Medium;
        data.renderShadows = true;
        cam.allowHDR = true;
    }

    // Shadow distance and cascades for each quality level's URP asset.
    public static void ConfigurePipelineAssets()
    {
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            if (!(QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset urp)) continue;
            bool mobile = QualitySettings.names[i].ToLower().Contains("mobile");
            urp.shadowDistance = mobile ? 45f : 90f;
            urp.shadowCascadeCount = mobile ? 1 : 3;
            urp.supportsHDR = true;
            EditorUtility.SetDirty(urp);
        }
        AssetDatabase.SaveAssets();
    }

    static void BakeLighting()
    {
        Debug.Log("[SlumShooter] Baking lightmaps...");
        var t0 = System.DateTime.Now;
        bool ok = Lightmapping.Bake();
        Debug.Log("[SlumShooter] Lightmap bake " + (ok ? "finished" : "FAILED") + " in " + (System.DateTime.Now - t0).TotalSeconds.ToString("F0") + " s");
    }
}
