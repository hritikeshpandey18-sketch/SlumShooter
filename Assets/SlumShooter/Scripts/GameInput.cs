using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// One place that reads the keyboard, the mouse and the on-screen phone controls,
// so the rest of the game never cares which device is used.
public static class GameInput
{
    static bool MouseLocked => Cursor.lockState == CursorLockMode.Locked;

    public static Vector2 TestMove; // used only by the self-test to walk the player around

    public static Vector2 Move
    {
        get
        {
            Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1;
            }
#else
            v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            v += MobileControls.MoveInput;
            v += TestMove;
            return Vector2.ClampMagnitude(v, 1f);
        }
    }

    // Look movement this frame (mouse or right-thumb drag).
    public static Vector2 Look
    {
        get
        {
            Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m != null && MouseLocked) v = m.delta.ReadValue() * 0.1f;
#else
            if (MouseLocked) v = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
            return v + MobileControls.LookInput;
        }
    }

    public static bool FireHeld
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            bool mouse = Mouse.current != null && MouseLocked && Mouse.current.leftButton.isPressed;
#else
            bool mouse = MouseLocked && Input.GetMouseButton(0);
#endif
            return mouse || MobileControls.FireHeld;
        }
    }

    public static bool FirePressed
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            bool mouse = Mouse.current != null && MouseLocked && Mouse.current.leftButton.wasPressedThisFrame;
#else
            bool mouse = MouseLocked && Input.GetMouseButtonDown(0);
#endif
            return mouse || MobileControls.FirePressed;
        }
    }

    public static bool AimHeld
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            bool mouse = Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            bool mouse = Input.GetMouseButton(1);
#endif
            return mouse || MobileControls.AimToggled;
        }
    }

    public static bool SprintHeld
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
#else
            return Input.GetKey(KeyCode.LeftShift);
#endif
        }
    }

    public static bool JumpPressed => Key(KeyName.Jump) || MobileControls.ConsumeJump();
    public static bool ReloadPressed => Key(KeyName.Reload) || MobileControls.ConsumeReload();
    public static bool SwitchPressed => Key(KeyName.Switch) || MobileControls.ConsumeSwitch();
    public static bool PausePressed => Key(KeyName.Escape) || Key(KeyName.Pause) || MobileControls.ConsumePause();
    public static bool InteractPressed => Key(KeyName.Interact) || MobileControls.ConsumeUse();
    public static bool MeleePressed => Key(KeyName.Melee) || MobileControls.ConsumeMelee();
    public static bool MolotovPressed => Key(KeyName.Molotov) || MobileControls.ConsumeMolotov();
    public static bool SmokePressed => Key(KeyName.Smoke) || MobileControls.ConsumeSmoke();
    public static bool RestartPressed => Key(KeyName.Restart) || MobileControls.AnyTapThisFrame;

    // Returns 0..5 for number keys 1..6, or -1 when none was pressed.
    public static int WeaponSlotPressed
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return -1;
            if (k.digit1Key.wasPressedThisFrame) return 0;
            if (k.digit2Key.wasPressedThisFrame) return 1;
            if (k.digit3Key.wasPressedThisFrame) return 2;
            if (k.digit4Key.wasPressedThisFrame) return 3;
            if (k.digit5Key.wasPressedThisFrame) return 4;
            if (k.digit6Key.wasPressedThisFrame) return 5;
#else
            for (int i = 0; i < 6; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i;
#endif
            return -1;
        }
    }

    // +1 / -1 when the mouse wheel moves (next / previous weapon).
    public static int ScrollStep
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            float y = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
            float y = Input.mouseScrollDelta.y;
#endif
            return y > 0.1f ? -1 : (y < -0.1f ? 1 : 0);
        }
    }

    public static bool ClickPressed
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }
    }

    enum KeyName { Jump, Reload, Switch, Escape, Restart, Slot1, Slot2, Pause, Interact, Melee, Molotov, Smoke }

    static bool Key(KeyName name)
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return false;
        switch (name)
        {
            case KeyName.Jump: return k.spaceKey.wasPressedThisFrame;
            case KeyName.Reload: return k.rKey.wasPressedThisFrame;
            case KeyName.Switch: return k.qKey.wasPressedThisFrame;
            case KeyName.Escape: return k.escapeKey.wasPressedThisFrame;
            case KeyName.Restart: return k.enterKey.wasPressedThisFrame;
            case KeyName.Slot1: return k.digit1Key.wasPressedThisFrame;
            case KeyName.Slot2: return k.digit2Key.wasPressedThisFrame;
            case KeyName.Pause: return k.pKey.wasPressedThisFrame;
            case KeyName.Interact: return k.eKey.wasPressedThisFrame;
            case KeyName.Melee: return k.fKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame);
            case KeyName.Molotov: return k.gKey.wasPressedThisFrame;
            case KeyName.Smoke: return k.tKey.wasPressedThisFrame;
        }
        return false;
#else
        switch (name)
        {
            case KeyName.Jump: return Input.GetKeyDown(KeyCode.Space);
            case KeyName.Reload: return Input.GetKeyDown(KeyCode.R);
            case KeyName.Switch: return Input.GetKeyDown(KeyCode.Q);
            case KeyName.Escape: return Input.GetKeyDown(KeyCode.Escape);
            case KeyName.Restart: return Input.GetKeyDown(KeyCode.Return);
            case KeyName.Slot1: return Input.GetKeyDown(KeyCode.Alpha1);
            case KeyName.Slot2: return Input.GetKeyDown(KeyCode.Alpha2);
            case KeyName.Pause: return Input.GetKeyDown(KeyCode.P);
            case KeyName.Interact: return Input.GetKeyDown(KeyCode.E);
            case KeyName.Melee: return Input.GetKeyDown(KeyCode.F);
            case KeyName.Molotov: return Input.GetKeyDown(KeyCode.G);
            case KeyName.Smoke: return Input.GetKeyDown(KeyCode.T);
        }
        return false;
#endif
    }
}
