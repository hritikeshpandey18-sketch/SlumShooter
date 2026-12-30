using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// On-screen phone controls: drag the left side to move, drag the right side to look,
// and tap the buttons to shoot, aim, jump, reload and switch weapons.
// Only shown on phones and tablets (or in the Editor if "Show In Editor" is ticked).
[DefaultExecutionOrder(-100)]
public class MobileControls : MonoBehaviour
{
    public static Vector2 MoveInput;
    public static Vector2 LookInput;
    public static bool FireHeld;
    public static bool FirePressed;
    public static bool AimToggled;
    public static bool AnyTapThisFrame;
    public static bool Active { get; private set; }

    static bool jumpQueued, reloadQueued, switchQueued, useQueued, pauseQueued, meleeQueued, molotovQueued, smokeQueued;
    public static bool ConsumeMelee() { bool b = meleeQueued; meleeQueued = false; return b; }
    public static bool ConsumeMolotov() { bool b = molotovQueued; molotovQueued = false; return b; }
    public static bool ConsumeSmoke() { bool b = smokeQueued; smokeQueued = false; return b; }
    public static bool ConsumeUse() { bool b = useQueued; useQueued = false; return b; }
    public static bool ConsumePause() { bool b = pauseQueued; pauseQueued = false; return b; }
    public static bool ConsumeJump() { bool b = jumpQueued; jumpQueued = false; return b; }
    public static bool ConsumeReload() { bool b = reloadQueued; reloadQueued = false; return b; }
    public static bool ConsumeSwitch() { bool b = switchQueued; switchQueued = false; return b; }

    public bool showInEditor = false;
    public float joystickRadius = 110f;
    public float lookSensitivity = 0.12f;

    struct TouchInfo { public int id; public Vector2 pos; public bool began; public bool ended; }
    readonly List<TouchInfo> touches = new List<TouchInfo>();

    int moveId = -1, lookId = -1;
    Vector2 moveStart, moveNow, lookLast;
    Rect fireR, aimR, jumpR, reloadR, switchR, useR, pauseR, meleeR, molotovR, smokeR; // screen pixels, origin bottom-left

    void Awake()
    {
        Active = Application.isMobilePlatform || (Application.isEditor && showInEditor);
        AimToggled = false;
    }

    void Layout()
    {
        float s = Mathf.Min(Screen.width, Screen.height) / 1080f * 1.6f;
        float b = 150 * s, small = 110 * s, pad = 40 * s;
        float right = Screen.width - pad;
        fireR = new Rect(right - b, pad + small + pad * 0.5f, b, b);
        aimR = new Rect(right - b - pad * 0.5f - small, pad + small + pad * 0.5f + b - small, small, small);
        jumpR = new Rect(right - small, pad, small, small);
        reloadR = new Rect(right - small * 2 - pad * 0.5f, pad, small, small);
        switchR = new Rect(right - small * 3 - pad, pad, small, small);
        useR = new Rect(right - b - pad * 0.5f - small, pad + small * 2 + pad * 1.5f + b - small, small, small);
        pauseR = new Rect(pad, Screen.height - pad - small * 0.7f, small * 0.7f, small * 0.7f);
        meleeR = new Rect(right - small * 4 - pad * 1.5f, pad, small, small);
        molotovR = new Rect(right - small * 4 - pad * 1.5f, pad * 1.5f + small, small, small);
        smokeR = new Rect(right - small * 3 - pad, pad * 1.5f + small, small, small);
    }

    void ReadTouches()
    {
        touches.Clear();
#if ENABLE_INPUT_SYSTEM
        var ts = Touchscreen.current;
        if (ts == null) return;
        foreach (var t in ts.touches)
        {
            bool began = t.press.wasPressedThisFrame;
            bool ended = t.press.wasReleasedThisFrame;
            if (!t.press.isPressed && !ended) continue;
            touches.Add(new TouchInfo { id = t.touchId.ReadValue(), pos = t.position.ReadValue(), began = began, ended = ended });
        }
#else
        foreach (var t in Input.touches)
        {
            touches.Add(new TouchInfo
            {
                id = t.fingerId,
                pos = t.position,
                began = t.phase == TouchPhase.Began,
                ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled
            });
        }
#endif
    }

    void Update()
    {
        MoveInput = Vector2.zero;
        LookInput = Vector2.zero;
        FireHeld = false;
        FirePressed = false;
        AnyTapThisFrame = false;
        if (!Active) return;

        Layout();
        ReadTouches();
        bool moving = false;

        foreach (var t in touches)
        {
            if (t.began)
            {
                AnyTapThisFrame = true;
                if (fireR.Contains(t.pos)) FirePressed = true;
                else if (aimR.Contains(t.pos)) AimToggled = !AimToggled;
                else if (jumpR.Contains(t.pos)) jumpQueued = true;
                else if (reloadR.Contains(t.pos)) reloadQueued = true;
                else if (switchR.Contains(t.pos)) switchQueued = true;
                else if (useR.Contains(t.pos)) useQueued = true;
                else if (pauseR.Contains(t.pos)) pauseQueued = true;
                else if (meleeR.Contains(t.pos)) meleeQueued = true;
                else if (molotovR.Contains(t.pos)) molotovQueued = true;
                else if (smokeR.Contains(t.pos)) smokeQueued = true;
                else if (t.pos.x < Screen.width * 0.45f && moveId == -1) { moveId = t.id; moveStart = t.pos; }
                else if (lookId == -1) { lookId = t.id; lookLast = t.pos; }
            }

            if (!t.ended && fireR.Contains(t.pos)) FireHeld = true;

            if (t.id == moveId)
            {
                if (t.ended) moveId = -1;
                else { moveNow = t.pos; moving = true; }
            }
            else if (t.id == lookId)
            {
                if (t.ended) lookId = -1;
                else { LookInput += (t.pos - lookLast) * lookSensitivity; lookLast = t.pos; }
            }
        }

        if (moving) MoveInput = Vector2.ClampMagnitude((moveNow - moveStart) / joystickRadius, 1f);
    }

    void OnGUI()
    {
        if (!Active || !GameFlow.IsPlaying) return;
        DrawButton(fireR, "FIRE", new Color(0.85f, 0.25f, 0.2f, 0.55f));
        DrawButton(aimR, "AIM", AimToggled ? new Color(0.95f, 0.75f, 0.2f, 0.7f) : new Color(1, 1, 1, 0.25f));
        DrawButton(jumpR, "JUMP", new Color(1, 1, 1, 0.25f));
        DrawButton(reloadR, "RELOAD", new Color(1, 1, 1, 0.25f));
        DrawButton(switchR, "SWAP", new Color(1, 1, 1, 0.25f));
        DrawButton(useR, "USE", new Color(0.3f, 0.7f, 0.95f, 0.4f));
        DrawButton(pauseR, "II", new Color(1, 1, 1, 0.25f));
        DrawButton(meleeR, "BAT", new Color(1, 1, 1, 0.25f));
        var sw = PlayerStreetWeapons.Instance;
        DrawButton(molotovR, "FIRE\n" + (sw != null ? sw.molotovs : 0), new Color(1f, 0.5f, 0.15f, 0.4f));
        DrawButton(smokeR, "SMOKE\n" + (sw != null ? sw.smokes : 0), new Color(0.8f, 0.8f, 0.8f, 0.3f));

        if (moveId != -1)
        {
            float r = joystickRadius;
            DrawButton(new Rect(moveStart.x - r, moveStart.y - r, r * 2, r * 2), "", new Color(1, 1, 1, 0.12f));
            Vector2 knob = moveStart + MoveInput * r;
            DrawButton(new Rect(knob.x - r * 0.35f, knob.y - r * 0.35f, r * 0.7f, r * 0.7f), "", new Color(1, 1, 1, 0.4f));
        }
    }

    static GUIStyle buttonStyle;

    static void DrawButton(Rect screenRect, string label, Color color)
    {
        // Convert bottom-left screen coordinates to top-left GUI coordinates.
        var r = new Rect(screenRect.x, Screen.height - screenRect.y - screenRect.height, screenRect.width, screenRect.height);
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, r.width * 0.5f);
        if (!string.IsNullOrEmpty(label))
        {
            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                buttonStyle.normal.textColor = Color.white;
            }
            var style = buttonStyle;
            style.fontSize = Mathf.RoundToInt(r.height * 0.2f);
            GUI.Label(r, label, style);
        }
    }
}
