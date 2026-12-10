using UnityEngine;
using UnityEngine.InputSystem;

namespace TownPrototype
{
    /// <summary>
    /// Keyboard and mouse bindings for the prototype (the project uses the Input System package only).
    /// All bindings live here so they are easy to change or move into an InputActionAsset later.
    /// </summary>
    public static class InputReader
    {
        static Keyboard K => Keyboard.current;
        static Mouse M => Mouse.current;
        static TouchControlsView Touch => GameManager.Instance != null ? GameManager.Instance.TouchControls : null;
        static bool TouchPressed(TouchAction action) => Touch != null && Touch.Pressed(action);

        public static Vector2 ConsumeTouchLook() => Touch != null ? Touch.ConsumeLook() : Vector2.zero;
        public static float ConsumeTouchZoom() => Touch != null ? Touch.ConsumeZoom() : 0f;

        public static Vector2 Move()
        {
            if (Touch != null && Touch.Move != Vector2.zero) return Touch.Move;
            var v = Vector2.zero;
            var k = K;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                var stick = g.leftStick.ReadValue();
                if (stick.sqrMagnitude > 0.04f) v = stick;
            }
            return Vector2.ClampMagnitude(v, 1f);
        }

        public static bool Run() => (Touch != null && Touch.IsRunning) || (K != null && (K.leftShiftKey.isPressed || K.rightShiftKey.isPressed));

        public static bool InteractPressed() => TouchPressed(TouchAction.Interact) || (K != null && (K.eKey.wasPressedThisFrame || K.fKey.wasPressedThisFrame));

        public static bool AdvancePressed()
        {
            if (TouchPressed(TouchAction.Advance)) return true;
            if (K != null && (K.spaceKey.wasPressedThisFrame || K.enterKey.wasPressedThisFrame ||
                              K.numpadEnterKey.wasPressedThisFrame || K.eKey.wasPressedThisFrame))
                return true;
            return Touch == null && M != null && M.leftButton.wasPressedThisFrame;
        }

        public static bool CancelPressed() => TouchPressed(TouchAction.Pause) || TouchPressed(TouchAction.Cancel) || (K != null && K.escapeKey.wasPressedThisFrame);

        /// <summary>Returns 0-3 when a number key 1-4 was pressed this frame, otherwise -1.</summary>
        public static int ChoicePressed()
        {
            var k = K;
            if (k == null) return -1;
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return 0;
            if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return 1;
            if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return 2;
            if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) return 3;
            return -1;
        }

        public static bool QuestLogPressed() => TouchPressed(TouchAction.QuestLog) || (K != null && (K.jKey.wasPressedThisFrame || K.tabKey.wasPressedThisFrame));
        public static bool HelpPressed() => K != null && K.f1Key.wasPressedThisFrame;
        public static bool SavePressed() => K != null && K.f5Key.wasPressedThisFrame;
        public static bool LoadPressed() => K != null && K.f9Key.wasPressedThisFrame;
        public static bool RestartPressed() => K != null && K.f8Key.wasPressedThisFrame;
        public static bool SleepPressed() => K != null && K.nKey.wasPressedThisFrame;
        public static bool SkipHourPressed() => K != null && K.tKey.wasPressedThisFrame;

        /// <summary>-1 rotates the camera left (Z), +1 right (C).</summary>
        public static float RotateKeys()
        {
            if (K == null) return 0f;
            float r = 0f;
            if (K.zKey.isPressed) r -= 1f;
            if (K.cKey.isPressed) r += 1f;
            return r;
        }

        public static bool OrbitHeld() => M != null && M.rightButton.isPressed;
        public static bool ToggleViewPressed() => TouchPressed(TouchAction.ToggleView) || (K != null && K.vKey.wasPressedThisFrame);
        public static bool WaypointCyclePressed() => K != null && K.gKey.wasPressedThisFrame;
        public static bool NameTagsPressed() => K != null && K.hKey.wasPressedThisFrame;
        public static bool YesterdayPressed() => K != null && K.yKey.wasPressedThisFrame;
        public static bool TownBookPressed() => K != null && K.bKey.wasPressedThisFrame;
        public static bool InventoryPressed() => TouchPressed(TouchAction.Inventory) || (K != null && K.iKey.wasPressedThisFrame);
        public static bool MountPressed() => TouchPressed(TouchAction.Mount) || (K != null && K.mKey.wasPressedThisFrame);
        public static bool DodgePressed() => TouchPressed(TouchAction.Dodge) || (K != null && K.spaceKey.wasPressedThisFrame);
        public static bool AttackPressed() => TouchPressed(TouchAction.Attack) || (Touch == null && M != null && M.leftButton.wasPressedThisFrame);

        /// <summary>F6 lets a week pass, Shift+F6 a season (one life-year), Ctrl+F6 a whole year. 0 if not pressed.</summary>
        public static int FastForwardDaysPressed()
        {
            if (K == null || !K.f6Key.wasPressedThisFrame) return 0;
            if (K.leftCtrlKey.isPressed || K.rightCtrlKey.isPressed) return GameCalendar.DaysPerYear;
            if (K.leftShiftKey.isPressed || K.rightShiftKey.isPressed) return GameCalendar.DaysPerSeason;
            return GameCalendar.DaysPerWeek;
        }
        public static bool CapturePressed() => K != null && K.f12Key.wasPressedThisFrame;
        public static bool DismissPressed() => TouchPressed(TouchAction.Cancel) || (K != null && (K.enterKey.wasPressedThisFrame || K.spaceKey.wasPressedThisFrame ||
                                                             K.escapeKey.wasPressedThisFrame));
        /// <summary>Hold Left Alt to get the mouse cursor back in the third-person view.</summary>
        public static bool FreeCursorHeld() => K != null && K.leftAltKey.isPressed;
        public static bool LeftClickPressed() => M != null && M.leftButton.wasPressedThisFrame;

        public static Vector2 LookStick()
        {
            var g = Gamepad.current;
            if (g == null) return Vector2.zero;
            var v = g.rightStick.ReadValue();
            return v.sqrMagnitude > 0.04f ? v : Vector2.zero;
        }
        public static Vector2 MouseDelta() => M != null ? M.delta.ReadValue() : Vector2.zero;

        /// <summary>+1 zoom in, -1 zoom out, 0 none (wheel step, independent of platform scroll scale).</summary>
        public static int ZoomStep()
        {
            if (M == null) return 0;
            float y = M.scroll.ReadValue().y;
            if (y > 0.01f) return 1;
            if (y < -0.01f) return -1;
            return 0;
        }
    }
}
