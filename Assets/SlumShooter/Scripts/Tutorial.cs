using UnityEngine;

// Step-by-step tutorial shown the first time you play (and from the TUTORIAL button on the
// title screen). Each step names the keys (or phone buttons) and waits until you have
// actually done it: moved, looked around, jumped, aimed, fired, reloaded, switched guns.
// The gang holds fire while the tutorial runs. ENTER skips a step, F1 skips the tutorial.
public class Tutorial : MonoBehaviour
{
    public static bool Active { get; private set; }
    public static bool Calm => Active;          // enemies wait until the tutorial is over
    public static bool Disabled;                // set by the self-test
    public static bool ForceNextStart;          // the TUTORIAL button on the title screen

    const string DoneKey = "tutorialDone";

    struct Step
    {
        public string title, pcKeys, phoneKeys, text;
        public float minTime;   // seconds before an automatic step completes
        public System.Func<Tutorial, bool> done;
    }

    Step[] steps;
    int index;
    float stepStart, startedAt, flash;
    bool started;

    PlayerController player;
    PlayerShooter shooter;
    ThirdPersonCamera cam;
    Vector3 stepPos;
    float stepYaw, yawTravel;
    int stepAmmo;
    Gun stepGun;
    bool sawJump;

    GUIStyle titleStyle, textStyle, keyStyle, smallStyle;

    static bool Phone => Application.isMobilePlatform;

    void Awake()
    {
        steps = new[]
        {
            new Step { title = "MOVE", pcKeys = "W A S D", phoneKeys = "Drag LEFT side",
                text = "Walk around. Your character moves the way the camera faces.",
                done = t => t.Moved(4f) },
            new Step { title = "LOOK AROUND", pcKeys = "MOUSE", phoneKeys = "Drag RIGHT side",
                text = "Turn the camera to look down the lanes.",
                done = t => t.yawTravel > 100f },
            new Step { title = "SPRINT & JUMP", pcKeys = "SHIFT + W   ·   SPACE", phoneKeys = "Push stick far   ·   JUMP",
                text = "Hold Shift while moving to run. Space jumps onto low walls and crates.",
                done = t => t.sawJump || t.SpeedOver(5.5f) },
            new Step { title = "AIM", pcKeys = "HOLD RIGHT MOUSE", phoneKeys = "Hold AIM",
                text = "The camera zooms over your shoulder for accurate shots.",
                done = t => t.cam != null && t.cam.IsAiming },
            new Step { title = "SHOOT", pcKeys = "LEFT MOUSE", phoneKeys = "FIRE",
                text = "Fire at a wall or the ground. Gang members all wear RED (bandana, cap or armband). Don't shoot civilians.",
                done = t => t.Fired() },
            new Step { title = "RELOAD", pcKeys = "R", phoneKeys = "RELOAD",
                text = "Top up your magazine. Ammo is shown bottom-right: magazine / reserve.",
                done = t => t.shooter != null && t.shooter.Current != null && t.shooter.Current.IsReloading },
            new Step { title = "WEAPONS", pcKeys = "1 - 6   ·   Q   ·   MOUSE WHEEL", phoneKeys = "SWAP",
                text = "You start with a pistol. Walk over crates with a glowing CYAN ring to pick up the SMG, rifle, shotgun, sniper and LMG. Gang members drop guns too.",
                minTime = 7f },
            new Step { title = "STREET WEAPONS", pcKeys = "F bat   ·   G Molotov   ·   T smoke", phoneKeys = "BAT · FIRE · SMOKE",
                text = "Swing your cricket bat up close (silent). A Molotov leaves a pool of fire. Smoke blocks the gang's view so you can move or flank. Ammo boxes refill them.",
                done = t => t.UsedStreetWeapon() },
            new Step { title = "DRIVE AN AUTO", pcKeys = "E near an auto-rickshaw", phoneKeys = "USE near an auto",
                text = "Get in, then W/S drive and A/D steer. Press E again to get out. Great for crossing the slum fast.",
                minTime = 7f },
            new Step { title = "YOUR GOAL", pcKeys = "MAP: top-right", phoneKeys = "MAP: top-right",
                text = "Take down every gang member in a zone to LIBERATE it. Red dots on the map are the gang. Free all six zones; the Tower Site opens last.",
                minTime = 8f },
            new Step { title = "STAY ALIVE", pcKeys = "ESC = pause   ·   F2 = graphics", phoneKeys = "II = pause",
                text = "Use cover. Health comes back if you avoid fire for 6 seconds. Pick up green first-aid kits and ammo boxes. Good luck!",
                minTime = 7f },
        };
    }

    void Update()
    {
        if (!started)
        {
            if (!GameFlow.IsPlaying || GameFlow.Instance == null) return;
            started = true;
            bool wanted = ForceNextStart || PlayerPrefs.GetInt(DoneKey, 0) == 0;
            ForceNextStart = false;
            if (Disabled || !wanted) { enabled = false; return; }
            player = FindAnyObjectByType<PlayerController>();
            shooter = player != null ? player.GetComponent<PlayerShooter>() : null;
            cam = FindAnyObjectByType<ThirdPersonCamera>();
            Active = true;
            startedAt = Time.unscaledTime;
            Begin(0);
        }
        if (!Active) return;
        if (!GameFlow.IsPlaying) return;

        // Track what the player is doing.
        if (cam != null)
        {
            float yaw = cam.transform.eulerAngles.y;
            yawTravel += Mathf.Abs(Mathf.DeltaAngle(stepYaw, yaw));
            stepYaw = yaw;
        }
        if (player != null)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null && cc.velocity.y > 2f) sawJump = true;
        }

        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.f1Key.wasPressedThisFrame) { Finish(); return; }
        bool skip = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);

        var s = steps[index];
        float t = Time.time - stepStart;
        bool complete = s.done != null ? (t > 0.6f && s.done(this)) : t > s.minTime;
        if (complete || skip)
        {
            if (index + 1 >= steps.Length) Finish();
            else { if (!skip) GameHUD.Notify("Done: " + s.title); Begin(index + 1); }
        }
        // Safety: never keep the gang frozen for more than 3 minutes.
        if (Active && Time.unscaledTime - startedAt > 180f) Finish();
    }

    void Begin(int i)
    {
        index = i;
        stepStart = Time.time;
        flash = 1f;
        if (player != null) stepPos = player.transform.position;
        if (cam != null) stepYaw = cam.transform.eulerAngles.y;
        yawTravel = 0f;
        sawJump = false;
        stepGun = shooter != null ? shooter.Current : null;
        stepAmmo = stepGun != null ? stepGun.InMagazine : 0;
    }

    void Finish()
    {
        Active = false;
        enabled = false;
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();
        GameHUD.Notify("Tutorial complete. The gang knows you're here!");
    }

    int streetStart = -1;
    bool UsedStreetWeapon()
    {
        var sw = PlayerStreetWeapons.Instance;
        if (sw == null) return Time.time - stepStart > 6f;
        int now = sw.molotovs + sw.smokes;
        if (streetStart < 0) streetStart = now;
        return now < streetStart || GameInput_MeleeSeen || Time.time - stepStart > 14f;
    }
    static bool GameInput_MeleeSeen
    {
        get
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.fKey.isPressed;
        }
    }

    bool Moved(float metres)
    {
        if (player == null) return true;
        Vector3 d = player.transform.position - stepPos; d.y = 0;
        return d.magnitude > metres;
    }

    bool SpeedOver(float v)
    {
        if (player == null) return true;
        var cc = player.GetComponent<CharacterController>();
        if (cc == null) return true;
        Vector3 vel = cc.velocity; vel.y = 0;
        return vel.magnitude > v;
    }

    bool Fired()
    {
        if (shooter == null || shooter.Current == null) return true;
        if (shooter.Current != stepGun) { stepGun = shooter.Current; stepAmmo = stepGun.InMagazine; return false; }
        return stepGun.InMagazine < stepAmmo;
    }

    void OnGUI()
    {
        if (!Active || GameFlow.Current != GameFlow.State.Playing) return;
        float sc = Screen.height / 1080f;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
            keyStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
        }
        titleStyle.fontSize = Mathf.RoundToInt(40 * sc);
        textStyle.fontSize = Mathf.RoundToInt(25 * sc);
        keyStyle.fontSize = Mathf.RoundToInt(28 * sc);
        smallStyle.fontSize = Mathf.RoundToInt(20 * sc);
        titleStyle.normal.textColor = new Color(1f, 0.8f, 0.35f);
        textStyle.normal.textColor = new Color(0.95f, 0.94f, 0.9f);
        keyStyle.normal.textColor = Color.white;
        smallStyle.normal.textColor = new Color(0.8f, 0.8f, 0.78f);

        var s = steps[index];
        float w = 900 * sc, h = 230 * sc;
        var r = new Rect((Screen.width - w) / 2f, Screen.height * 0.58f, w, h);
        flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 2f);
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.05f, 0.05f, 0.06f, 0.78f), 0, 12 * sc);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 6 * sc), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
            Color.Lerp(new Color(1f, 0.7f, 0.2f), Color.white, flash), 0, 0);

        float pad = 26 * sc;
        GUI.Label(new Rect(r.x + pad, r.y + 14 * sc, w - 2 * pad, 50 * sc), s.title, titleStyle);
        GUI.Label(new Rect(r.x + pad, r.y + 14 * sc, w - 2 * pad, 50 * sc), $"TUTORIAL  {index + 1} / {steps.Length}", smallStyle);

        string keys = Phone ? s.phoneKeys : s.pcKeys;
        var keySize = keyStyle.CalcSize(new GUIContent(keys));
        var kr = new Rect(r.x + pad, r.y + 70 * sc, keySize.x + 40 * sc, 52 * sc);
        GUI.DrawTexture(kr, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1f, 1f, 1f, 0.16f), 2 * sc, 8 * sc);
        GUI.Label(kr, keys, keyStyle);

        GUI.Label(new Rect(r.x + pad, r.y + 132 * sc, w - 2 * pad, 70 * sc), s.text, textStyle);

        if (Phone)
        {
            if (GUI.Button(new Rect(r.xMax - 360 * sc, r.yMax - 52 * sc, 160 * sc, 42 * sc), "NEXT")) { if (index + 1 >= steps.Length) Finish(); else Begin(index + 1); }
            if (GUI.Button(new Rect(r.xMax - 190 * sc, r.yMax - 52 * sc, 170 * sc, 42 * sc), "SKIP ALL")) Finish();
        }
        else
        {
            string hint = s.done != null ? "Do it to continue   ·   ENTER skip step   ·   F1 skip tutorial" : "ENTER next   ·   F1 skip tutorial";
            GUI.Label(new Rect(r.x + pad, r.yMax - 40 * sc, w - 2 * pad, 30 * sc), hint, smallStyle);
        }
    }
}
