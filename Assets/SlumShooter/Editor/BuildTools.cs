using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Player settings for PC and Android, and one-click builds.
// Menu: SlumShooter > Build Windows game / Build Android APK.
public static class BuildTools
{
    const string WindowsPath = "Builds/Windows/SlumShooter.exe";
    const string AndroidPath = "Builds/Android/SlumShooter.apk";

    [MenuItem("SlumShooter/Apply Player Settings", priority = 20)]
    public static void ApplyPlayerSettings()
    {
        PlayerSettings.companyName = "SlumShooterDev";
        PlayerSettings.productName = "Slum Shooter";

        // Phones: landscape only.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        // Android: 64-bit ARM with IL2CPP, which Google Play requires.
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.slumshooterdev.slumshooter");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        // Smoothness: spread garbage collection over many frames instead of one big pause,
        // and use the flip-model swap chain for even frame presentation.
        PlayerSettings.gcIncremental = true;
        PlayerSettings.enableFrameTimingStats = true; // lets the game measure CPU vs GPU time
        PlayerSettings.useFlipModelSwapchain = true;
        PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);

        // PC: borderless fullscreen (smoother than a window, which Windows composites).
        // Alt+Enter switches to a window.
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        // DirectX 11 on Windows: far fewer first-time shader stalls than DirectX 12.
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });

        AssetDatabase.SaveAssets();
        Debug.Log("[SlumShooter] Player settings applied.");
    }

    [MenuItem("SlumShooter/Build Windows game", priority = 21)]
    public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, WindowsPath);

    [MenuItem("SlumShooter/Build Android APK", priority = 22)]
    public static void BuildAndroid()
    {
        EditorUserBuildSettings.buildAppBundle = false;
        Build(BuildTarget.Android, AndroidPath);
    }

    static void Build(BuildTarget target, string path, BuildOptions extra = BuildOptions.None)
    {
        ApplyPlayerSettings();
        var options = new BuildPlayerOptions
        {
            scenes = new[] { WorldBuilder.ScenePath },
            locationPathName = path,
            target = target,
            options = extra
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
            Debug.Log($"[SlumShooter] Build succeeded: {path} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:F0}s)");
        else
            Debug.LogError($"[SlumShooter] Build {summary.result}: {summary.totalErrors} errors. See the Console for details.");
    }

    public static void BuildWindowsFromCommandLine() => BuildWindows();

    // Development build for measuring where the frame time goes (not for players).
    public static void BuildProfilingFromCommandLine() =>
        Build(BuildTarget.StandaloneWindows64, "Builds/Profiling/SlumShooter.exe", BuildOptions.Development);

    // Batch mode: rebuild the level from code, then build the Windows game.
    public static void RebuildWorldAndBuildWindows()
    {
        WorldBuilder.Build();
        BuildWindows();
    }
    public static void QuickWorldAndBuildWindows()
    {
        WorldBuilder.Build(false);
        BuildWindows();
    }
    public static void BuildAndroidFromCommandLine() => BuildAndroid();

    // Batch mode: rebuild the level, then build for Windows and Android.
    public static void BuildEverything()
    {
        WorldBuilder.Build();
        BuildWindows();
        BuildAndroid();
    }
}
