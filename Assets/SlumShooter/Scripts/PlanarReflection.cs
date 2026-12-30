using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Planar reflections for puddles and drains: a second camera mirrored below the water
// plane renders into a texture that the SlumShooter/PlanarWater shader samples in screen
// space. Only renders when a reflective surface is on screen. Off on phones (the shader
// then shows the sky colour instead).
public class PlanarReflection : MonoBehaviour
{
    public float planeHeight = 0.035f;
    public Renderer[] surfaces;
    [Range(0.25f, 1f)] public float resolutionScale = 0.5f;
    public Color skyColor = new Color(0.72f, 0.78f, 0.82f);

    static readonly int TexId = Shader.PropertyToID("_PlanarReflectionTex");
    Camera reflCam, mainCam;
    RenderTexture rt;
    Texture2D fallback;
    bool wasOn;

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += Begin;
        RenderPipelineManager.endCameraRendering += End;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Begin;
        RenderPipelineManager.endCameraRendering -= End;
        SetFallback();
        if (reflCam != null) reflCam.enabled = false;
    }

    void OnDestroy()
    {
        if (rt != null) rt.Release();
    }

    void SetFallback()
    {
        if (fallback == null)
        {
            fallback = new Texture2D(1, 1);
            fallback.SetPixel(0, 0, skyColor);
            fallback.Apply();
        }
        Shader.SetGlobalTexture(TexId, fallback);
    }

    void Start()
    {
        SetFallback();

        var go = new GameObject("ReflectionCamera");
        go.transform.SetParent(transform, false);
        reflCam = go.AddComponent<Camera>();
        reflCam.enabled = false;
        reflCam.depth = -10;
        reflCam.clearFlags = CameraClearFlags.SolidColor;
        reflCam.backgroundColor = skyColor;
        reflCam.cullingMask = ~((1 << 4) | (1 << 5)); // not the water itself, not UI
        reflCam.useOcclusionCulling = false;
        var data = reflCam.GetUniversalAdditionalCameraData();
        data.renderShadows = false;
        data.renderPostProcessing = false;
        data.requiresDepthTexture = false;
        data.requiresColorTexture = false;
        data.antialiasing = AntialiasingMode.None;
    }

    void LateUpdate()
    {
        if (reflCam == null) return;
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;
        if (!GraphicsQuality.PlanarReflections)
        {
            if (reflCam.enabled || wasOn) { reflCam.enabled = false; SetFallback(); wasOn = false; }
            return;
        }
        wasOn = true;
        // Medium quality refreshes the reflection every other frame (the texture is kept).
        if (Time.frameCount % GraphicsQuality.ReflectionEveryNFrames != 0) { reflCam.enabled = false; return; }

        bool visible = false;
        if (surfaces != null)
            foreach (var s in surfaces)
                if (s != null && s.isVisible) { visible = true; break; }
        // Not worth rendering if the camera is far above or below the puddles.
        if (Mathf.Abs(mainCam.transform.position.y - planeHeight) > 60f) visible = false;
        reflCam.enabled = visible;
        if (!visible) return;

        float scale = Mathf.Min(resolutionScale, GraphicsQuality.ReflectionScale);
        int w = Mathf.Max(64, (int)(Screen.width * scale)), h = Mathf.Max(64, (int)(Screen.height * scale));
        if (rt == null || rt.width != w || rt.height != h)
        {
            if (rt != null) rt.Release();
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "PlanarReflection" };
            reflCam.targetTexture = rt;
        }

        reflCam.fieldOfView = mainCam.fieldOfView;
        reflCam.aspect = mainCam.aspect;
        reflCam.nearClipPlane = mainCam.nearClipPlane;
        reflCam.farClipPlane = Mathf.Min(mainCam.farClipPlane, GraphicsQuality.ReflectionFar);

        Vector3 normal = Vector3.up, pos = new Vector3(0, planeHeight, 0);
        float d = -Vector3.Dot(normal, pos);
        Matrix4x4 reflection = ReflectionMatrix(new Vector4(normal.x, normal.y, normal.z, d));
        reflCam.worldToCameraMatrix = mainCam.worldToCameraMatrix * reflection;

        Vector3 camPos = reflection.MultiplyPoint(mainCam.transform.position);
        Vector3 euler = mainCam.transform.eulerAngles;
        reflCam.transform.SetPositionAndRotation(camPos, Quaternion.Euler(-euler.x, euler.y, euler.z));

        Vector4 clip = CameraSpacePlane(reflCam, pos, normal, 0.02f);
        reflCam.projectionMatrix = mainCam.CalculateObliqueMatrix(clip);
        Shader.SetGlobalTexture(TexId, rt);
    }

    void Begin(ScriptableRenderContext ctx, Camera cam) { if (cam == reflCam) GL.invertCulling = true; }
    void End(ScriptableRenderContext ctx, Camera cam) { if (cam == reflCam) GL.invertCulling = false; }

    static Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float offset)
    {
        Matrix4x4 m = cam.worldToCameraMatrix;
        Vector3 cpos = m.MultiplyPoint(pos + normal * offset);
        Vector3 cnormal = m.MultiplyVector(normal).normalized;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }

    static Matrix4x4 ReflectionMatrix(Vector4 p)
    {
        var m = Matrix4x4.identity;
        m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y; m.m02 = -2f * p.x * p.z; m.m03 = -2f * p.w * p.x;
        m.m10 = -2f * p.y * p.x; m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z; m.m13 = -2f * p.w * p.y;
        m.m20 = -2f * p.z * p.x; m.m21 = -2f * p.z * p.y; m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
        m.m30 = 0f; m.m31 = 0f; m.m32 = 0f; m.m33 = 1f;
        return m;
    }
}
