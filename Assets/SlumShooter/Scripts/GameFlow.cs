using UnityEngine;
using UnityEngine.SceneManagement;

// Title screen, pause menu, win and lose screens, and the game's overall state.
[DefaultExecutionOrder(-150)]
public class GameFlow : MonoBehaviour
{
    public enum State { Title, Playing, Paused, Won, Lost }

    public static GameFlow Instance { get; private set; }
    public static State Current => Instance != null ? Instance.state : State.Playing;
    public static bool IsPlaying => Current == State.Playing;
    public static int Kills;

    static bool skipTitle;
    State state;
    Health playerHealth;
    bool showControls;
    float playTime;
    GUIStyle titleStyle, textStyle, buttonStyle;

    void Awake()
    {
        Instance = this;
        Kills = 0;
        if (GetComponent<Tutorial>() == null) gameObject.AddComponent<Tutorial>();
        state = skipTitle ? State.Playing : State.Title;
        skipTitle = false;
        Apply();
    }

    void Start()
    {
        if (state == State.Title) StartCoroutine(Prewarm());
        var pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            playerHealth = pc.GetComponent<Health>();
            playerHealth.OnDied += () => SetState(State.Lost);
        }
    }

    // Behind the title screen, swing the camera over every zone for a moment so the GPU
    // prepares all shaders and textures now instead of freezing for a moment in play.
    public static bool Loading { get; private set; }

    System.Collections.IEnumerator Prewarm()
    {
        Loading = true;
        yield return null;
        yield return null; // let "LOADING" appear on screen before the heavy first frames
        var cam = Camera.main;
        if (cam == null) yield break;
        var tpc = cam.GetComponent<ThirdPersonCamera>();
        if (tpc != null) tpc.enabled = false;
        Vector3 savedPos = cam.transform.position;
        Quaternion savedRot = cam.transform.rotation;
        var spots = new System.Collections.Generic.List<Vector3> { new Vector3(0, 6, -100), new Vector3(0, 6, 0), new Vector3(0, 6, 100) };
        foreach (var z in Zone.All) spots.Add(z.transform.position + Vector3.up * 8f);
        foreach (var p in spots)
            for (int a = 0; a < 4; a++)
            {
                cam.transform.SetPositionAndRotation(p, Quaternion.Euler(15f, a * 90f, 0));
                yield return null;
            }
        cam.transform.SetPositionAndRotation(new Vector3(0, 140, -190), Quaternion.Euler(38, 0, 0));
        yield return null;
        cam.transform.SetPositionAndRotation(savedPos, savedRot);
        if (tpc != null) tpc.enabled = true;
        yield return null;
        Loading = false;
    }

    void OnEnable() => Zone.AnyLiberated += OnZoneLiberated;
    void OnDisable() => Zone.AnyLiberated -= OnZoneLiberated;

    void OnZoneLiberated(Zone z)
    {
        foreach (var zone in Zone.All) if (!zone.IsLiberated) return;
        SetState(State.Won);
    }

    void Update()
    {
        if (state == State.Playing) playTime += Time.deltaTime;

        if (GameInput.PausePressed)
        {
            if (state == State.Playing) SetState(State.Paused);
            else if (state == State.Paused) SetState(State.Playing);
        }

        // Click back into the game after alt-tabbing.
        if (state == State.Playing && !Application.isMobilePlatform && Cursor.lockState != CursorLockMode.Locked && GameInput.ClickPressed)
            LockCursor(true);

        if ((state == State.Won || state == State.Lost) && GameInput.RestartPressed) Restart();
    }

    public void StartGame() => SetState(State.Playing);

    void SetState(State s)
    {
        state = s;
        Apply();
    }

    void Apply()
    {
        Time.timeScale = state == State.Playing ? 1f : (state == State.Won || state == State.Lost ? 0.25f : 0f);
        AudioListener.pause = state == State.Title || state == State.Paused;
        LockCursor(state == State.Playing && !Application.isMobilePlatform);
    }

    static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    public void Restart()
    {
        skipTitle = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnGUI()
    {
        if (state == State.Playing) return;

        float s = Screen.height / 1080f;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true };
            buttonStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            buttonStyle.normal.background = Solid(new Color(0.06f, 0.06f, 0.07f, 0.72f));
            buttonStyle.hover.background = Solid(new Color(1f, 0.72f, 0.25f, 0.95f));
            buttonStyle.active.background = Solid(new Color(1f, 0.85f, 0.45f, 1f));
            buttonStyle.normal.textColor = new Color(0.94f, 0.93f, 0.9f);
            buttonStyle.hover.textColor = new Color(0.08f, 0.06f, 0.04f);
            buttonStyle.active.textColor = Color.black;
        }
        titleStyle.fontSize = Mathf.RoundToInt(110 * s);
        textStyle.fontSize = Mathf.RoundToInt(26 * s);
        buttonStyle.fontSize = Mathf.RoundToInt(26 * s);
        titleStyle.normal.textColor = new Color(1f, 0.76f, 0.32f);
        textStyle.normal.textColor = new Color(0.9f, 0.88f, 0.84f);

        // Cinematic look: dark overlay, heavier at the left where the menu sits, plus letterbox bars.
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
            new Color(0.02f, 0.02f, 0.03f, state == State.Title ? 0.55f : 0.6f), 0, 0);
        if (menuGradient == null) menuGradient = Gradient();
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), menuGradient, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, 70 * s), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.black, 0, 0);
        GUI.DrawTexture(new Rect(0, Screen.height - 70 * s, Screen.width, 70 * s), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.black, 0, 0);

        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        float bw = 420 * s, bh = 78 * s, gap = 20 * s;

        string title, sub;
        switch (state)
        {
            case State.Title: title = "SLUM SHOOTER"; sub = "A developer wants this land for towers. You grew up here.\nTake back all six zones."; break;
            case State.Paused: title = "PAUSED"; sub = ""; break;
            case State.Won: title = "THE SLUM IS YOURS"; sub = Stats(); break;
            default: title = "YOU DIED"; sub = Stats(); break;
        }

        var shadow = new GUIStyle(titleStyle) { normal = { textColor = new Color(0, 0, 0, 0.6f) } };
        GUI.Label(new Rect(4 * s, cy - 336 * s, Screen.width, 130 * s), title, shadow);
        GUI.Label(new Rect(0, cy - 340 * s, Screen.width, 130 * s), title, titleStyle);
        GUI.DrawTexture(new Rect(cx - 180 * s, cy - 205 * s, 360 * s, 3 * s), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1f, 0.72f, 0.25f, 0.9f), 0, 0);
        if (!string.IsNullOrEmpty(sub)) GUI.Label(new Rect(cx - 600 * s, cy - 190 * s, 1200 * s, 120 * s), sub, textStyle);
        if (state == State.Title)
            GUI.Label(new Rect(0, Screen.height - 62 * s, Screen.width - 30 * s, 50 * s), "F2 graphics  ·  textures & sky: Poly Haven (CC0)",
                new GUIStyle(textStyle) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(16 * s), normal = { textColor = new Color(1, 1, 1, 0.45f) } });

        if (showControls)
        {
            GUI.Label(new Rect(cx - 760 * s, cy - 150 * s, 1520 * s, 420 * s), ControlsText(), textStyle);
            if (GUI.Button(new Rect(cx - bw / 2, cy + 300 * s, bw, bh), "BACK", buttonStyle)) showControls = false;
            return;
        }

        float y = cy - 110 * s;
        bool Button(string label)
        {
            bool clicked = GUI.Button(new Rect(cx - bw / 2, y, bw, bh), label, buttonStyle);
            y += bh + gap;
            return clicked;
        }

        switch (state)
        {
            case State.Title:
                if (Loading)
                {
                    GUI.Label(new Rect(cx - bw, y, bw * 2, bh), "LOADING THE SLUM" + new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3), buttonStyle);
                    break;
                }
                if (Button("PLAY")) SetState(State.Playing);
                if (Button("TUTORIAL")) { Tutorial.ForceNextStart = true; SetState(State.Playing); }
                if (Button("CONTROLS")) showControls = true;
                if (Button("GRAPHICS: " + GraphicsQuality.Label)) GraphicsQuality.Cycle();
                if (!GraphicsQuality.Mobile && Button("FRAME RATE: " + GraphicsQuality.PacingLabel)) GraphicsQuality.TogglePacing();
                if (Button("QUIT")) Quit();
                break;
            case State.Paused:
                if (Button("RESUME")) SetState(State.Playing);
                if (Button("RESTART")) Restart();
                if (Button("CONTROLS")) showControls = true;
                if (Button("GRAPHICS: " + GraphicsQuality.Label)) GraphicsQuality.Cycle();
                if (!GraphicsQuality.Mobile && Button("FRAME RATE: " + GraphicsQuality.PacingLabel)) GraphicsQuality.TogglePacing();
                if (Button("QUIT")) Quit();
                break;
            default:
                if (Button("PLAY AGAIN")) Restart();
                if (Button("QUIT")) Quit();
                break;
        }
    }

    Texture2D menuGradient;
    static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    static Texture2D Gradient()
    {
        var t = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++) t.SetPixel(0, y, new Color(0, 0, 0, Mathf.Pow(1f - Mathf.Abs(y / 63f - 0.45f) * 1.6f, 2f) * 0.0f + (y < 20 ? (20 - y) / 20f * 0.5f : 0f)));
        t.Apply();
        return t;
    }

    string Stats()
    {
        int m = Mathf.FloorToInt(playTime / 60f), sec = Mathf.FloorToInt(playTime % 60f);
        return $"Zones liberated: {Zone.LiberatedCount(false)} / {Zone.All.Count}     Gang members down: {Kills}     Time: {m}:{sec:00}";
    }

    static string ControlsText()
    {
        if (Application.isMobilePlatform)
            return "LEFT side of the screen: drag to move (push far to run)\nRIGHT side: drag to look\n" +
                   "FIRE shoots · AIM zooms in · JUMP · RELOAD · SWAP changes gun\nBAT swings · FIRE throws a Molotov · SMOKE throws smoke\nUSE gets in or out of an auto-rickshaw · II pauses\n\n" +
                   "Gang members wear RED. Take down all of them in a zone to liberate it.\nCyan rings mark weapon crates.";
        return "MOVE  W A S D      LOOK  Mouse      SPRINT  Shift      JUMP  Space\n" +
               "SHOOT  Left click      AIM / ZOOM  Right click (hold)      RELOAD  R\n" +
               "WEAPONS  1 Pistol · 2 SMG · 3 Rifle · 4 Shotgun · 5 Sniper · 6 LMG  (or Q / mouse wheel)\n" +
               "STREET  F cricket bat / iron rod · G Molotov · T smoke grenade (blocks the gang's view)\n" +
               "DRIVE  E near an auto-rickshaw, then W/S drive, A/D steer, E to get out\n" +
               "PAUSE  Esc or P      GRAPHICS  F2 (Auto / Low / Medium / High)      FRAME RATE  F3 (locked / uncapped)\n\n" +
               "Gang members wear RED. Take down all of them in a zone to liberate it.\n" +
               "Cyan rings mark weapon crates. Health returns after 6 s out of fire. Watch for trains!";
    }
}
