using System.Collections.Generic;
using System;
using System.Collections;
using System.IO;
using UnityEngine;

// Automatic play-test, only active when the game is started with "-autotest".
// It skips the menu, visits every zone, saves screenshots, logs the frame rate
// every second, then quits. Normal players never see this.
//   SlumShooter.exe -autotest -shots C:\path\to\folder
public class AutoTest : MonoBehaviour
{
    string folder;
    float startTime;
    int framesThisSecond;
    float secondTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") < 0) return;
        new GameObject("AutoTest").AddComponent<AutoTest>();
    }

    static string Arg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    IEnumerator Start()
    {
        Tutorial.Disabled = true;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-uncapped") >= 0) GraphicsQuality.ForTest(Arg("-gfx"), false);
        else if (Arg("-gfx") != null) GraphicsQuality.ForTest(Arg("-gfx"), true);
        folder = Arg("-shots") ?? Path.Combine(Application.persistentDataPath, "AutoTest");
        Directory.CreateDirectory(folder);
        yield return new WaitForSecondsRealtime(2.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "00_title.png"));
        yield return null;
        GameFlow.Instance.StartGame();
        startTime = Time.realtimeSinceStartup;
        Log("started: " + FindObjectsByType<EnemyAI>().Length + " enemies, " + FindObjectsByType<CivilianAI>().Length + " civilians, " +
            FindObjectsByType<Vehicle>().Length + " vehicles, " + Zone.All.Count + " zones");

        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ablate") >= 0) { yield return Ablate(); Application.Quit(); yield break; }

        yield return Shot("01_start", new Vector3(0, 0, -104), 0);
        yield return Shot("02_main_road", new Vector3(0, 0, -20), 10);
        yield return Shot("03_potters", new Vector3(-62, 0, 40), -60);
        yield return Shot("04_recycling", new Vector3(60, 0, 50), 70);
        yield return Shot("05_workshop", new Vector3(-60, 0, -60), -90);
        yield return Shot("06_tower_gate", new Vector3(0, 0, 108), 0);
        yield return Aerial("07_aerial");

        while (Time.time < 30f) yield return null; // the first train leaves at 25 s
        yield return Shot("08_railway_train", new Vector3(93.2f, 0, -95), 0);
        yield return Shot("09_main_cross_lane", new Vector3(10, 0, 55), 90);

        // Walk test: hold "forward" and wander through crowded places, turning every 2 s.
        yield return Walk("main road", new Vector3(0, 0, -100), 0f);
        yield return Walk("workshop lanes", new Vector3(-60, 0, -60), -90f);
        yield return Walk("recycling yards", new Vector3(60, 0, 50), 70f);
        yield return Walk("potters", new Vector3(-62, 0, 40), -60f);

        yield return Lineup();

        Log("finished");
        Application.Quit();
    }

    IEnumerator Shot(string name, Vector3 target, float yaw)
    {
        var player = FindAnyObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>();
        var pos = FindFree(target);
        cc.enabled = false;
        player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        cc.enabled = true;
        var cam = FindAnyObjectByType<ThirdPersonCamera>();
        if (cam != null) { cam.enabled = true; cam.SetYaw(yaw); }

        float until = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < until)
        {
            player.GetComponent<Health>().Heal(1000f); // keep the tester alive
            yield return null;
        }
        string file = Path.Combine(folder, name + ".png");
        ScreenCapture.CaptureScreenshot(file);
        yield return null;
        var zone = Zone.At(pos);
        Log("shot " + name + " at " + pos + " zone " + (zone != null ? zone.displayName : "none"));
    }

    // Switch off one kind of script at a time and see how much frame time it was costing.
    IEnumerator Ablate()
    {
        var player = FindAnyObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.transform.position = FindFree(new Vector3(0, 0, -20));
        cc.enabled = true;
        yield return new WaitForSecondsRealtime(4f);
        var skip = new HashSet<string> { "AutoTest", "GameFlow", "ThirdPersonCamera", "PlayerController", "GraphicsQuality", "UniversalAdditionalCameraData", "UniversalAdditionalLightData", "Volume" };
        var byType = new Dictionary<string, List<MonoBehaviour>>();
        foreach (var mb in FindObjectsByType<MonoBehaviour>())
        {
            string n = mb.GetType().Name;
            if (skip.Contains(n) || !mb.enabled) continue;
            if (!byType.TryGetValue(n, out var l)) byType[n] = l = new List<MonoBehaviour>();
            l.Add(mb);
        }
        float Measure(float seconds, out float cpu)
        {
            cpu = 0f; return 0f;
        }
        IEnumerator Sample(float seconds, System.Action<float, float> done)
        {
            float t = 0f, cpu = 0f; int n = 0;
            yield return null; yield return null;
            while (t < seconds)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { cpu += (float)timing[0].cpuMainThreadFrameTime; n++; }
            }
            done(n > 0 ? cpu / n : 0f, t);
        }
        float baseCpu = 0f;
        yield return Sample(3f, (c, t) => baseCpu = c);
        Log($"ablate baseline cpu={baseCpu:F1}ms");
        foreach (var kv in byType)
        {
            foreach (var mb in kv.Value) if (mb != null) mb.enabled = false;
            float off = 0f;
            yield return Sample(2f, (c, t) => off = c);
            foreach (var mb in kv.Value) if (mb != null) mb.enabled = true;
            Log($"ablate {kv.Key} x{kv.Value.Count}: cpu off={off:F1}ms (saves {baseCpu - off:F1}ms)");
            float again = 0f;
            yield return Sample(1f, (c, t) => again = c);
            baseCpu = Mathf.Lerp(baseCpu, again, 0.5f);
        }
    }

    IEnumerator Walk(string label, Vector3 target, float yaw)
    {
        var player = FindAnyObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>();
        var cam = FindAnyObjectByType<ThirdPersonCamera>();
        cc.enabled = false;
        player.transform.SetPositionAndRotation(FindFree(target), Quaternion.Euler(0, yaw, 0));
        cc.enabled = true;
        if (cam != null) cam.SetYaw(yaw);
        int stuck0 = PlayerController.StuckEvents, vault0 = PlayerController.Vaults;
        float path = 0f, slowTime = 0f, t = 0f;
        Vector3 last = player.transform.position, start = last;
        var rng = new System.Random(label.GetHashCode());
        float nextTurn = 2f;
        GameInput.TestMove = Vector2.up;
        while (t < 12f)
        {
            yield return null;
            float dt = Time.deltaTime;
            t += dt;
            if (t > nextTurn) { yaw += (float)(rng.NextDouble() * 140 - 70); if (cam != null) cam.SetYaw(yaw); nextTurn += 2f; }
            Vector3 d = player.transform.position - last; d.y = 0f;
            path += d.magnitude;
            if (dt > 0f && d.magnitude / dt < 1.2f) slowTime += dt;
            last = player.transform.position;
        }
        GameInput.TestMove = Vector2.zero;
        Log($"walk {label}: walked {path:F0} m in 12 s (avg {path / 12f:F1} m/s, walk speed {player.walkSpeed}), " +
            $"blocked {slowTime:F1} s, vaults {PlayerController.Vaults - vault0}, unstuck rescues {PlayerController.StuckEvents - stuck0}, " +
            $"ended {Vector3.Distance(start, last):F0} m from start");
    }

    IEnumerator Aerial(string name)
    {
        var cam = FindAnyObjectByType<ThirdPersonCamera>();
        cam.enabled = false;
        cam.transform.SetPositionAndRotation(new Vector3(0, 140, -190), Quaternion.Euler(38, 0, 0));
        yield return new WaitForSecondsRealtime(2f);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        yield return null;
        cam.enabled = true;
        Log("shot " + name);
    }

    // Lines up the player, every enemy type, civilians and all six guns, and photographs them.
    IEnumerator Lineup()
    {
        foreach (var ai in FindObjectsByType<EnemyAI>()) ai.gameObject.SetActive(false);
        foreach (var c in FindObjectsByType<CivilianAI>()) c.gameObject.SetActive(false);
        var player = FindAnyObjectByType<PlayerController>();
        player.gameObject.SetActive(false);
        var cam = FindAnyObjectByType<ThirdPersonCamera>();
        cam.enabled = false;

        var root = new GameObject("Lineup").transform;
        var rng = new System.Random(5);
        var looks = new List<CharacterLook> { CharacterLook.Player() };
        foreach (EnemyKind k in System.Enum.GetValues(typeof(EnemyKind))) looks.Add(CharacterLook.Enemy(k, rng));
        for (int i = 0; i < 4; i++) looks.Add(CharacterLook.RandomCivilian(rng, i == 3));
        float spacing = 0.95f, x0 = -(looks.Count - 1) * spacing / 2f;
        for (int i = 0; i < looks.Count; i++)
        {
            var go = new GameObject("Person" + i);
            go.transform.SetParent(root);
            go.transform.SetPositionAndRotation(new Vector3(x0 + i * spacing, 0.02f, -113f), Quaternion.Euler(0, 180f, 0));
            var rig = go.AddComponent<CharacterRig>();
            rig.look = looks[i];
            rig.armed = false;
        }
        for (int i = 0; i < Weapons.Count; i++)
        {
            var mesh = Weapons.Model((WeaponType)i, out var mats, out _);
            var g = new GameObject("Gun" + i);
            g.transform.SetParent(root);
            g.transform.SetPositionAndRotation(new Vector3(-3.2f + i * 1.28f, 0.75f, -114.6f), Quaternion.Euler(0, 90f, 0));
            g.transform.localScale = Vector3.one * 1.4f;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }
        cam.transform.SetPositionAndRotation(new Vector3(0, 1.35f, -120f), Quaternion.Euler(4f, 0, 0));
        cam.GetComponent<Camera>().fieldOfView = 50f;
        yield return new WaitForSecondsRealtime(1.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "10_lineup.png"));
        yield return null;
        cam.transform.SetPositionAndRotation(new Vector3(x0 + 2.5f * spacing, 1.6f, -115.2f), Quaternion.Euler(3f, 0, 0));
        cam.GetComponent<Camera>().fieldOfView = 40f;
        yield return new WaitForSecondsRealtime(1f);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "11_faces_gang.png"));
        yield return null;
        cam.transform.SetPositionAndRotation(new Vector3(x0 + 8.5f * spacing, 1.5f, -115.2f), Quaternion.Euler(3f, 0, 0));
        yield return new WaitForSecondsRealtime(1f);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "12_faces_civilians.png"));
        yield return null;
        cam.transform.SetPositionAndRotation(new Vector3(0, 1.3f, -117.6f), Quaternion.Euler(20f, 0, 0));
        yield return new WaitForSecondsRealtime(1f);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "13_weapons.png"));
        yield return null;
        Log("shot lineup");
    }

    static Vector3 FindFree(Vector3 target)
    {
        for (float r = 0; r < 14f; r += 0.7f)
            for (int a = 0; a < 12; a++)
            {
                var p = target + Quaternion.Euler(0, a * 30, 0) * Vector3.forward * r;
                p.y = 0.1f;
                if (!Physics.CheckCapsule(p + Vector3.up * 0.75f, p + Vector3.up * 1.6f, 0.4f, ~0, QueryTriggerInteraction.Ignore))
                    return p;
            }
        return target + Vector3.up * 0.1f;
    }

    PlayerController me;
    float worstFrame, cpuSum, gpuSum;
    int timingCount;
    readonly FrameTiming[] timing = new FrameTiming[1];
    Unity.Profiling.ProfilerRecorder batches, setPass, shadowCasters;
    void Start0() { }
    void OnEnable()
    {
        batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
        setPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
        shadowCasters = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Shadow Casters Count");
        if (Debug.isDebugBuild)
            foreach (var n in markerNames) markers.Add(Unity.Profiling.ProfilerRecorder.StartNew(new Unity.Profiling.ProfilerCategory("Internal"), n));
        if (Debug.isDebugBuild)
        {
            var types = new HashSet<string>();
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)) types.Add(mb.GetType().Name);
            types.Add("CivilianAI"); types.Add("Throwable");
            foreach (var t in types)
                foreach (var m in new[] { "Update", "LateUpdate", "FixedUpdate", "OnGUI" })
                {
                    string n = t + "." + m + "() [Invoke]";
                    scriptNames.Add(n);
                    scripts.Add(Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts, n, 1, Unity.Profiling.ProfilerRecorderOptions.Default | Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame));
                }
        }
    }
    void OnDisable() { batches.Dispose(); setPass.Dispose(); shadowCasters.Dispose(); foreach (var m in markers) m.Dispose(); }

    // In a development build: time spent in each part of the frame.
    static readonly string[] markerNames = {
        "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "FixedUpdate.PhysicsFixedUpdate",
        "PostLateUpdate.FinishFrameRendering", "Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForRenderThread",
        "PreUpdate.SendMouseEvents", "PostLateUpdate.UpdateAllRenderers", "PreLateUpdate.DirectorUpdateAnimationBegin",
        "GUI.Repaint", "GUIUtility.ProcessEvent", "PostLateUpdate.PlayerSendFrameComplete", "Update.DirectorUpdate",
        "FixedUpdate.ScriptRunBehaviourFixedUpdate", "Physics.Simulate", "PreLateUpdate.ParticleSystemBeginUpdateAll",
        "PostLateUpdate.UpdateAudio", "Shadows.RenderShadowMap", "CullScriptable" };
    readonly List<Unity.Profiling.ProfilerRecorder> markers = new List<Unity.Profiling.ProfilerRecorder>();
    readonly double[] markerSum = new double[32];
    int markerFrames;
    readonly List<string> scriptNames = new List<string>();
    readonly List<Unity.Profiling.ProfilerRecorder> scripts = new List<Unity.Profiling.ProfilerRecorder>();
    double[] scriptSum = new double[512];
    int hitches;

    void Update()
    {
        if (GameFlow.Current == GameFlow.State.Paused) GameFlow.Instance.StartGame(); // a stray key press must not stall the test
        if (me == null) me = FindAnyObjectByType<PlayerController>();
        if (me != null && GameFlow.Current == GameFlow.State.Playing) me.GetComponent<Health>().Heal(1000f); // keep the tester alive
        float dt = Time.unscaledDeltaTime;
        framesThisSecond++;
        secondTimer += dt;
        worstFrame = Mathf.Max(worstFrame, dt);
        for (int i = 0; i < markers.Count; i++) markerSum[i] += markers[i].LastValue * 1e-6;
        for (int i = 0; i < scripts.Count && i < scriptSum.Length; i++) scriptSum[i] += scripts[i].LastValue * 1e-6;
        markerFrames++;
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
        { cpuSum += (float)timing[0].cpuMainThreadFrameTime; gpuSum += (float)timing[0].gpuFrameTime; timingCount++; }
        if (dt > 2.2f / GraphicsQuality.TargetFps) hitches++;
        if (secondTimer >= 1f)
        {
            Log($"t={Time.realtimeSinceStartup - startTime:F0}s fps={framesThisSecond / secondTimer:F0} worst={worstFrame * 1000f:F0}ms hitches={hitches} " +
                $"cpu={(timingCount > 0 ? cpuSum / timingCount : 0):F1}ms gpu={(timingCount > 0 ? gpuSum / timingCount : 0):F1}ms res={Screen.width}x{Screen.height} batches={batches.LastValue} setpass={setPass.LastValue} shadowCasters={shadowCasters.LastValue} " +
                $"target={GraphicsQuality.TargetFps:F0} gfx={GraphicsQuality.Label} state={GameFlow.Current} " +
                $"hp={(me != null ? me.GetComponent<Health>().Current : 0):F0} zonesLiberated={Zone.LiberatedCount(false)}");
            framesThisSecond = 0;
            secondTimer = 0f;
            worstFrame = 0f;
            cpuSum = gpuSum = 0f; timingCount = 0;
            if (markers.Count > 0 && markerFrames > 0)
            {
                var sb = new System.Text.StringBuilder("  parts(ms/frame):");
                for (int i = 0; i < markers.Count; i++)
                {
                    double v = markerSum[i] / markerFrames;
                    if (v > 0.3) sb.Append(' ').Append(markerNames[i]).Append('=').Append(v.ToString("F1"));
                    markerSum[i] = 0;
                }
                Log(sb.ToString());
                var top = new List<KeyValuePair<string, double>>();
                for (int i = 0; i < scripts.Count && i < scriptSum.Length; i++) { top.Add(new KeyValuePair<string, double>(scriptNames[i], scriptSum[i] / markerFrames)); scriptSum[i] = 0; }
                top.Sort((a, b) => b.Value.CompareTo(a.Value));
                var sb2 = new System.Text.StringBuilder("  scripts(ms/frame):");
                for (int i = 0; i < Mathf.Min(8, top.Count); i++) if (top[i].Value > 0.05) sb2.Append(' ').Append(top[i].Key.Replace("() [Invoke]", "")).Append('=').Append(top[i].Value.ToString("F2"));
                Log(sb2.ToString());
            }
            markerFrames = 0;
            hitches = 0;
        }
    }

    static void Log(string msg) => Debug.Log("[AutoTest] " + msg);
}
