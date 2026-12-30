using System.Collections.Generic;
using UnityEngine;

// Shared materials that scripts need at runtime (characters, guns, pickups, tracers, effects).
// Runtime materials are copies of one base material saved with the scene, so builds never
// depend on Shader.Find.
[DefaultExecutionOrder(-200)]
public class GameAssets : MonoBehaviour
{
    public Material baseMaterial;   // white URP Lit
    public Material lineMaterial;   // Sprites/Default, for tracers and wires
    public Material flashMaterial;  // additive particle material for muzzle flashes and sparks
    public Material waterMaterial;  // planar reflective water (puddles)
    public Material smokeMaterial;  // soft puff for smoke and impact dust

    static GameAssets instance;
    public static GameAssets Instance
    {
        get
        {
            if (instance == null) instance = FindAnyObjectByType<GameAssets>();
            return instance;
        }
    }

    void Awake() => instance = this;

    public Material Tinted(Color color) => Mats.Get(null, color, 1f, 0.2f);

    public static Material TintedOrNull(Color color) => Instance != null && Instance.baseMaterial != null ? Instance.Tinted(color) : null;
}

// Cached runtime materials: a texture (optional), a colour, tiling and surface settings.
public static class Mats
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Material fallbackBase;

    public static Material Get(Texture2D tex, Color color, float tiling = 1f, float smoothness = 0.2f, float metallic = 0f, Color emission = default)
    {
        string key = (tex != null ? tex.name + tex.GetHashCode() : "-") + ColorUtility.ToHtmlStringRGBA(color) + tiling.ToString("F2") +
                     smoothness.ToString("F2") + metallic.ToString("F2") + ColorUtility.ToHtmlStringRGBA(emission);
        if (cache.TryGetValue(key, out var m) && m != null) return m;

        Material baseM = GameAssets.Instance != null ? GameAssets.Instance.baseMaterial : null;
        if (baseM == null)
        {
            if (fallbackBase == null) fallbackBase = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            baseM = fallbackBase;
        }
        m = new Material(baseM) { name = "RT_" + key, enableInstancing = true };
        m.SetColor("_BaseColor", color);
        m.color = color;
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.mainTextureScale = Vector2.one * tiling;
        }
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        cache[key] = m;
        return m;
    }
}
