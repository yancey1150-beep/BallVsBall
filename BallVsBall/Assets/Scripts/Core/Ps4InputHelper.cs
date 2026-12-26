using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public static class Ps4InputHelper
{
    private const float StickDeadzone = 0.22f;
    private const float TriggerPressThreshold = 0.45f;
    private const float TriggerReleaseThreshold = 0.25f;
    private const float MenuInitialRepeatDelay = 0.34f;
    private const float MenuRepeatInterval = 0.14f;

    private static int lastUpdatedFrame = -1;
    private static int consumedUntilFrame = -1;
    private static bool l2Held;
    private static bool r2Held;
    private static bool l2PressedThisFrame;
    private static bool r2PressedThisFrame;
    private static bool usingGamepad;
    private static bool initializedDeviceMode;

    private static Vector2Int lastMenuDir;
    private static float nextMenuRepeatTime;
    private static Vector2Int menuStepThisFrame;
    private static Vector2Int lastDPadDir;
    private static float nextDPadRepeatTime;
    private static Vector2Int dpadStepThisFrame;

    public static Gamepad CurrentGamepad => Gamepad.current;
    public static bool IsGamepadConnected => Gamepad.current != null;
    public static bool IsInputConsumedThisFrame => Time.frameCount <= consumedUntilFrame;

    public static bool IsUsingGamepad
    {
        get
        {
            PollFrameState();
            return usingGamepad;
        }
    }

    public static string ConnectedControllerLabel
    {
        get
        {
            Gamepad pad = CurrentGamepad;
            if (pad == null)
            {
                return "NO CONTROLLER DETECTED  (CONNECT PS4 VIA USB / BLUETOOTH)";
            }

            string raw = !string.IsNullOrEmpty(pad.displayName) ? pad.displayName : pad.name;
            string upper = raw.ToUpperInvariant();
            if (upper.Contains("DUALSHOCK") || upper.Contains("WIRELESS CONTROLLER") || upper.Contains("PLAYSTATION") || upper.Contains("DUALSENSE"))
            {
                return $"PS4 CONTROLLER CONNECTED  ({raw})";
            }

            return $"CONTROLLER CONNECTED  ({raw})";
        }
    }

    public static void ConsumeInputForCurrentFrame()
    {
        consumedUntilFrame = Time.frameCount;
    }

    public static bool WasAnyStartButtonPressedThisFrame()
    {
        PollFrameState();

        Gamepad pad = CurrentGamepad;
        if (pad != null)
        {
            if (pad.buttonSouth.wasPressedThisFrame
                || pad.buttonEast.wasPressedThisFrame
                || pad.buttonWest.wasPressedThisFrame
                || pad.buttonNorth.wasPressedThisFrame
                || pad.leftShoulder.wasPressedThisFrame
                || pad.rightShoulder.wasPressedThisFrame
                || pad.startButton.wasPressedThisFrame
                || pad.selectButton.wasPressedThisFrame
                || pad.leftStickButton.wasPressedThisFrame
                || pad.rightStickButton.wasPressedThisFrame
                || pad.dpad.up.wasPressedThisFrame
                || pad.dpad.down.wasPressedThisFrame
                || pad.dpad.left.wasPressedThisFrame
                || pad.dpad.right.wasPressedThisFrame
                || l2PressedThisFrame
                || r2PressedThisFrame)
            {
                usingGamepad = true;
                return true;
            }
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
        {
            usingGamepad = false;
            return true;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
        {
            usingGamepad = false;
            return true;
        }

        return false;
    }

    public static Vector2 GetMoveVector()
    {
        PollFrameState();
        Gamepad pad = CurrentGamepad;
        if (pad == null)
        {
            return Vector2.zero;
        }

        Vector2 stick = ApplyDeadzone(pad.leftStick.ReadValue());
        if (stick.sqrMagnitude > 1f)
        {
            stick.Normalize();
        }

        return stick;
    }

    public static Vector2 GetCameraOrbitVector()
    {
        PollFrameState();
        Gamepad pad = CurrentGamepad;
        if (pad == null)
        {
            return Vector2.zero;
        }

        return ApplyDeadzone(pad.rightStick.ReadValue());
    }

    public static float GetZoomAxis()
    {
        PollFrameState();
        Gamepad pad = CurrentGamepad;
        if (pad == null)
        {
            return 0f;
        }

        float zoomIn = pad.rightTrigger.ReadValue();
        float zoomOut = pad.leftTrigger.ReadValue();
        float delta = zoomIn - zoomOut;
        return Mathf.Abs(delta) > 0.12f ? delta : 0f;
    }

    public static Vector2 GetAimStickVector()
    {
        PollFrameState();
        Gamepad pad = CurrentGamepad;
        if (pad == null)
        {
            return Vector2.zero;
        }

        Vector2 left = ApplyDeadzone(pad.leftStick.ReadValue());
        if (left.sqrMagnitude > 0.001f)
        {
            return left;
        }

        return ApplyDeadzone(pad.rightStick.ReadValue());
    }

    public static Vector2Int GetMenuNavigationStep()
    {
        PollFrameState();
        return IsInputConsumedThisFrame ? Vector2Int.zero : menuStepThisFrame;
    }

    public static Vector2Int GetDPadStep()
    {
        PollFrameState();
        return IsInputConsumedThisFrame ? Vector2Int.zero : dpadStepThisFrame;
    }

    public static bool WasCrossPressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.buttonSouth);
    }

    public static bool WasCirclePressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.buttonEast);
    }

    public static bool WasSquarePressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.buttonWest);
    }

    public static bool WasTrianglePressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.buttonNorth);
    }

    public static bool WasL1Pressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.leftShoulder);
    }

    public static bool WasR1Pressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.rightShoulder);
    }

    public static bool WasL2Pressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && l2PressedThisFrame;
    }

    public static bool WasR2Pressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && r2PressedThisFrame;
    }

    public static bool WasOptionsPressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.startButton);
    }

    public static bool WasSharePressed()
    {
        PollFrameState();
        return !IsInputConsumedThisFrame && IsPressed(CurrentGamepad?.selectButton);
    }

    private static bool IsPressed(ButtonControl control)
    {
        return control != null && control.wasPressedThisFrame;
    }

    private static Vector2 ApplyDeadzone(Vector2 raw)
    {
        float mag = raw.magnitude;
        if (mag < StickDeadzone)
        {
            return Vector2.zero;
        }

        float scaled = Mathf.InverseLerp(StickDeadzone, 1f, Mathf.Min(1f, mag));
        return raw.normalized * scaled;
    }

    private static void PollFrameState()
    {
        if (lastUpdatedFrame == Time.frameCount)
        {
            return;
        }

        lastUpdatedFrame = Time.frameCount;
        l2PressedThisFrame = false;
        r2PressedThisFrame = false;
        menuStepThisFrame = Vector2Int.zero;
        dpadStepThisFrame = Vector2Int.zero;

        Gamepad pad = CurrentGamepad;
        if (!initializedDeviceMode)
        {
            initializedDeviceMode = true;
            usingGamepad = pad != null;
        }

        if (pad != null)
        {
            float l2Val = pad.leftTrigger.ReadValue();
            if (!l2Held && l2Val >= TriggerPressThreshold)
            {
                l2Held = true;
                l2PressedThisFrame = true;
            }
            else if (l2Held && l2Val <= TriggerReleaseThreshold)
            {
                l2Held = false;
            }

            float r2Val = pad.rightTrigger.ReadValue();
            if (!r2Held && r2Val >= TriggerPressThreshold)
            {
                r2Held = true;
                r2PressedThisFrame = true;
            }
            else if (r2Held && r2Val <= TriggerReleaseThreshold)
            {
                r2Held = false;
            }

            if (HasAnyGamepadActivity(pad))
            {
                usingGamepad = true;
            }

            UpdateMenuNavigation(pad);
            UpdateDPadNavigation(pad);
        }
        else
        {
            l2Held = false;
            r2Held = false;
            lastMenuDir = Vector2Int.zero;
            lastDPadDir = Vector2Int.zero;
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame)
        {
            usingGamepad = false;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
        {
            usingGamepad = false;
        }
    }

    private static void UpdateMenuNavigation(Gamepad pad)
    {
        Vector2 dpad = pad.dpad.ReadValue();
        Vector2 stick = pad.leftStick.ReadValue();

        int x = 0;
        int y = 0;

        if (Mathf.Abs(dpad.x) > 0.5f)
        {
            x = dpad.x > 0f ? 1 : -1;
        }
        else if (Mathf.Abs(stick.x) > 0.55f)
        {
            x = stick.x > 0f ? 1 : -1;
        }

        if (Mathf.Abs(dpad.y) > 0.5f)
        {
            y = dpad.y > 0f ? 1 : -1;
        }
        else if (Mathf.Abs(stick.y) > 0.55f)
        {
            y = stick.y > 0f ? 1 : -1;
        }

        Vector2Int dir = new Vector2Int(x, y);
        if (dir == Vector2Int.zero)
        {
            lastMenuDir = Vector2Int.zero;
            return;
        }

        if (dir != lastMenuDir)
        {
            lastMenuDir = dir;
            menuStepThisFrame = dir;
            nextMenuRepeatTime = Time.unscaledTime + MenuInitialRepeatDelay;
        }
        else if (Time.unscaledTime >= nextMenuRepeatTime)
        {
            menuStepThisFrame = dir;
            nextMenuRepeatTime = Time.unscaledTime + MenuRepeatInterval;
        }
    }

    private static void UpdateDPadNavigation(Gamepad pad)
    {
        Vector2 dpad = pad.dpad.ReadValue();
        int x = Mathf.Abs(dpad.x) > 0.5f ? (dpad.x > 0f ? 1 : -1) : 0;
        int y = Mathf.Abs(dpad.y) > 0.5f ? (dpad.y > 0f ? 1 : -1) : 0;
        Vector2Int dir = new Vector2Int(x, y);

        if (dir == Vector2Int.zero)
        {
            lastDPadDir = Vector2Int.zero;
            return;
        }

        if (dir != lastDPadDir)
        {
            lastDPadDir = dir;
            dpadStepThisFrame = dir;
            nextDPadRepeatTime = Time.unscaledTime + MenuInitialRepeatDelay;
        }
        else if (Time.unscaledTime >= nextDPadRepeatTime)
        {
            dpadStepThisFrame = dir;
            nextDPadRepeatTime = Time.unscaledTime + MenuRepeatInterval;
        }
    }

    private static bool HasAnyGamepadActivity(Gamepad pad)
    {
        return pad.buttonSouth.wasPressedThisFrame
            || pad.buttonEast.wasPressedThisFrame
            || pad.buttonWest.wasPressedThisFrame
            || pad.buttonNorth.wasPressedThisFrame
            || pad.leftShoulder.wasPressedThisFrame
            || pad.rightShoulder.wasPressedThisFrame
            || pad.startButton.wasPressedThisFrame
            || pad.selectButton.wasPressedThisFrame
            || pad.dpad.ReadValue().sqrMagnitude > 0.25f
            || pad.leftStick.ReadValue().sqrMagnitude > StickDeadzone * StickDeadzone
            || pad.rightStick.ReadValue().sqrMagnitude > StickDeadzone * StickDeadzone
            || l2PressedThisFrame
            || r2PressedThisFrame;
    }
}
