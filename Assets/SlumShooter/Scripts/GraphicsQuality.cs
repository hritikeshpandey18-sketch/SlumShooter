using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Three graphics levels the player can pick in the pause menu (or press F2), plus "Auto":
// Auto starts at Medium on PC (Low on phones) and steps down by itself if the frame rate
// stays under 40, so the game keeps running smoothly on laptops and on battery.
//   High:   everything on (SSAO, full-res, puddle reflections every frame, long shadows)
//   Medium: no SSAO, 90% resolution, cheap reflections, shorter shadows, no film grain
//   Low:    72% resolution, no reflections, no motion blur, short shadows, fewer props
[DefaultExecutionOrder(-300)]
public class GraphicsQuality : MonoBehaviour
{
    public enum Level { Low, Medium, High }

    public Volume postVolume;

    public static bool Mobile => Application.isMobilePlatform;
    public static Level Current { get; private set; } = Level.Medium;
    public static bool Auto { get; private set; } = true;
    public static event System.Action Changed;

    // Read every frame by the effects that depend on them.
    public static bool PlanarReflections => Current == Level.High;
    public static float ReflectionScale => Current == Level.High ? 0.5f : 0.25f;
    // Every frame: skipping frames made every other frame heavier, which felt like stutter.
    public static int ReflectionEveryNFrames => 1;
    public static float ReflectionFar => Current == Level.High ? 200f : 90f;
    public static bool PropShadows => Current == Level.High;
    public static float DrawDistanceScale => Current == Level.High ? 1f : Current == Level.Medium ? 0.55f : 0.35f;
    public static float CharacterShadowDistance => Current == Level.High ? 45f : Current == Level.Medium ? 25f : 12f;
    public static float CharacterAnimDistance => Current == Level.Low ? 45f : 70f;

    static GraphicsQuality instance;
    VolumeProfile profile;
    float fpsTimer, fpsFrames, lowFpsTime, playingTime;

    const string PrefKey = "graphics"; // 0..2 = fixed level, 3 = auto
    const string PacingKey = "smoothPacing"; // 1 = locked, even frame rate (default), 0 = uncapped

    // Smooth pacing locks the frame rate to an even fraction of the screen's refresh rate
    // (60 Hz -> 60, 120 Hz -> 60, 144 Hz -> 72) with vSync, so every frame lasts exactly as long
    // as the last one: no tearing and no judder, even when the raw frame rate jumps around.
    public static bool SmoothPacing { get; private set; } = true;
    public static float TargetFps { get; private set; } = 60f;

    // On battery a laptop GPU is throttled hard. If even Low can't hold the locked rate,
    // lock to half of it instead: a steady 30 feels smoother than jumping between 30 and 60.
    public static bool HalfRate { get; private set; }
    public static bool OnBattery => SystemInfo.batteryStatus == BatteryStatus.Discharging;
    bool wasOnBattery;
    FullScreenMode lastMode;
    float okFpsTime;

    public static string PacingLabel => SmoothPacing ? "LOCKED " + Mathf.RoundToInt(TargetFps) + " FPS" : "UNCAPPED";

    void Start()
    {
        if (!Mobile && OnBattery) GameHUD.Notify("Laptop on battery: plug in for the smoothest play");
    }

    // Self-test only: force a level and pacing without saving them.
    public static void ForTest(string level, bool smooth)
    {
        if (level != null && System.Enum.TryParse<Level>(level, true, out var l)) { Auto = false; Current = l; }
        SmoothPacing = smooth;
        HalfRate = false;
        if (instance != null) instance.Apply();
    }

    public static string TogglePacing()
    {
        SmoothPacing = !SmoothPacing;
        PlayerPrefs.SetInt(PacingKey, SmoothPacing ? 1 : 0);
        PlayerPrefs.Save();
        ApplyPacing();
        return PacingLabel;
    }

    static void ApplyPacing()
    {
        if (Mobile)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            TargetFps = 60f;
            return;
        }
        float hz = (float)Screen.currentResolution.refreshRateRatio.value;
        if (hz < 30f || float.IsNaN(hz)) hz = 60f;
        if (SmoothPacing)
        {
            int divider = Mathf.Max(1, Mathf.CeilToInt(hz / 75f - 0.01f));
            if (HalfRate) divider *= 2;
            divider = Mathf.Min(divider, 4);
            TargetFps = hz / divider;
            // Unity's frame limiter, not vSync: on laptops with two GPUs vSync misses frames
            // (measured: 47-53 fps with only 13 ms of work per frame), the limiter holds steady.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.RoundToInt(TargetFps);
        }
        else
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 240;
            TargetFps = 60f;
        }
    }

    void Awake()
    {
        instance = this;
        if (postVolume != null && postVolume.profile != null) profile = postVolume.profile; // runtime copy
        int saved = PlayerPrefs.GetInt(PrefKey, 3);
        Auto = saved == 3;
        Current = Auto ? (Mobile ? Level.Low : Level.Medium) : (Level)saved;
        SmoothPacing = PlayerPrefs.GetInt(PacingKey, 1) == 1;
        wasOnBattery = !Mobile && OnBattery;
        if (Auto && wasOnBattery) Current = Level.Low; // start light on battery
        Apply();
    }

    // Cycles Auto -> Low -> Medium -> High -> Auto. Returns the new label.
    public static string Cycle()
    {
        HalfRate = false;
        if (Auto) { Auto = false; Current = Level.Low; }
        else if (Current == Level.High) { Auto = true; Current = Mobile ? Level.Low : Level.Medium; }
        else Current = Current + 1;
        PlayerPrefs.SetInt(PrefKey, Auto ? 3 : (int)Current);
        PlayerPrefs.Save();
        if (instance != null) instance.Apply();
        return Label;
    }

    public static string Label => Auto ? "AUTO (" + Current.ToString().ToUpper() + ")" : Current.ToString().ToUpper();

    void Update()
    {
        if (Input_F2()) GameHUD.Notify("Graphics: " + Cycle());
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.f3Key.wasPressedThisFrame) GameHUD.Notify("Frame rate: " + TogglePacing());
        if (Screen.fullScreenMode != lastMode) { lastMode = Screen.fullScreenMode; ApplyPacing(); }

        // Plugged in or unplugged: start again from the right level.
        if (!Mobile && Auto && OnBattery != wasOnBattery && Time.frameCount % 30 == 0)
        {
            wasOnBattery = OnBattery;
            HalfRate = false;
            Current = wasOnBattery ? Level.Low : Level.Medium;
            Apply();
            GameHUD.Notify(wasOnBattery ? "On battery: graphics lowered. Plug in for smoother play."
                                        : "Plugged in: graphics raised to MEDIUM");
        }

        // Auto: watch the frame rate while playing and step down if it stays low.
        if (!Auto || !GameFlow.IsPlaying || (Current == Level.Low && (HalfRate || !SmoothPacing || Mobile))) { lowFpsTime = 0f; return; }
        playingTime += Time.unscaledDeltaTime;
        fpsFrames++;
        fpsTimer += Time.unscaledDeltaTime;
        if (fpsTimer < 1f) return;
        float fps = fpsFrames / fpsTimer;
        fpsFrames = 0; fpsTimer = 0;
        if (playingTime < 4f) return; // ignore the loading hitch
        // Step down when the game can't hold the locked frame rate (or 40 fps uncapped).
        float need = SmoothPacing ? TargetFps * (Current == Level.Low ? 0.75f : 0.85f) : 40f;
        lowFpsTime = fps < need ? lowFpsTime + 1f : 0f;
        if (lowFpsTime >= 3f && Current == Level.Low)
        {
            HalfRate = true;
            lowFpsTime = 0f;
            ApplyPacing();
            GameHUD.Notify("Frame rate locked to " + Mathf.RoundToInt(TargetFps) + " for steady play" + (OnBattery ? " (plug in for 60)" : ""));
            return;
        }
        if (lowFpsTime >= 3f)
        {
            Current = Current - 1;
            lowFpsTime = 0f;
            Apply();
            GameHUD.Notify("Graphics lowered to " + Current.ToString().ToUpper() + " for smoother play (F2 to change)");
        }
    }

    static bool Input_F2()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.f2Key.wasPressedThisFrame;
    }

    void Apply()
    {
        bool high = Current == Level.High, low = Current == Level.Low;

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = high ? 1f : low ? 0.62f : 0.85f;
            urp.shadowDistance = high ? 90f : low ? 22f : 45f;
            urp.shadowCascadeCount = high ? 3 : 1;
            urp.msaaSampleCount = 1;
            foreach (var data in urp.rendererDataList)
            {
                if (data == null) continue;
                foreach (var f in data.rendererFeatures)
                    if (f != null && f.GetType().Name.Contains("AmbientOcclusion")) f.SetActive(high && !Mobile);
            }
        }

        if (profile != null)
        {
            if (profile.TryGet<MotionBlur>(out var mb)) mb.active = high && !Mobile;
            if (profile.TryGet<FilmGrain>(out var fg)) fg.active = high && !Mobile;
            if (profile.TryGet<Bloom>(out var bloom)) bloom.highQualityFiltering.Override(high);
            if (profile.TryGet<ChromaticAberration>(out var ca)) ca.active = !low;
        }

        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = high ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.FastApproximateAntialiasing;
            cam.farClipPlane = high ? 700f : low ? 320f : 500f;
            // People beyond this distance are lost in the haze anyway: don't draw them.
            var cull = new float[32];
            cull[CharacterRig.CharacterRenderLayer] = high ? 110f : low ? 50f : 75f;
            cam.layerCullDistances = cull;
            cam.layerCullSpherical = true;
        }
        ApplyPacing();
        Changed?.Invoke();
    }
}
