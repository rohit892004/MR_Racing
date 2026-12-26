using UnityEngine;
#if ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RoomRacer
{
    /// <summary>Mouse and keyboard for the test room. Works with Unity's new Input System and with the old one.</summary>
    static class DesktopControls
    {
#if ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM
        static bool Ready => Mouse.current != null && Keyboard.current != null;

        public static bool HasKeyboard => Ready;

        public static Vector2 PointerPosition => Ready ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static Vector2 LookDelta => Ready ? Mouse.current.delta.ReadValue() : Vector2.zero;
        public static bool PlacePressed => Ready && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool PlaceHeld => Ready && Mouse.current.leftButton.isPressed;
        public static bool LookHeld => Ready && Mouse.current.rightButton.isPressed;
        public static bool UndoPressed => Pressed(Key.Z) || Pressed(Key.Backspace);
        public static bool ClearPressed => Pressed(Key.C);
        public static bool ExamplePressed => Pressed(Key.L);
        public static bool FastHeld => Held(Key.LeftShift);
        public static bool BoostHeld => Held(Key.Space);
        public static bool HandbrakeHeld => Held(Key.RightShift);
        public static bool PutBackPressed => Pressed(Key.R);
        public static bool FollowPressed => Pressed(Key.F);
        public static bool HoldPressed => Pressed(Key.G);
        public static bool HoldHeld => Held(Key.G);
        public static bool RobotPressed => Pressed(Key.T);
        public static bool ConfirmPressed => Pressed(Key.Enter) || Pressed(Key.NumpadEnter);
        public static bool BackPressed => Pressed(Key.Escape);
        public static bool MenuPressed => Pressed(Key.Tab);

        public static Vector2 Arrows => new Vector2(Axis(Key.RightArrow, Key.LeftArrow), Axis(Key.UpArrow, Key.DownArrow));

        public static Vector3 Move => new Vector3(
            Axis(Key.D, Key.A), Axis(Key.E, Key.Q), Axis(Key.W, Key.S));

        static float Axis(Key positive, Key negative) => (Held(positive) ? 1f : 0f) - (Held(negative) ? 1f : 0f);
        static bool Pressed(Key key) => Ready && Keyboard.current[key].wasPressedThisFrame;
        static bool Held(Key key) => Ready && Keyboard.current[key].isPressed;
#else
        // The old system reports mouse movement in its own units; this brings it close to pixels.
        const float PixelsPerUnit = 20f;

        public static bool HasKeyboard => true;

        public static Vector2 PointerPosition => Input.mousePosition;
        public static Vector2 LookDelta => new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * PixelsPerUnit;
        public static bool PlacePressed => Input.GetMouseButtonDown(0);
        public static bool PlaceHeld => Input.GetMouseButton(0);
        public static bool LookHeld => Input.GetMouseButton(1);
        public static bool UndoPressed => Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Backspace);
        public static bool ClearPressed => Input.GetKeyDown(KeyCode.C);
        public static bool ExamplePressed => Input.GetKeyDown(KeyCode.L);
        public static bool FastHeld => Input.GetKey(KeyCode.LeftShift);
        public static bool BoostHeld => Input.GetKey(KeyCode.Space);
        public static bool HandbrakeHeld => Input.GetKey(KeyCode.RightShift);
        public static bool PutBackPressed => Input.GetKeyDown(KeyCode.R);
        public static bool FollowPressed => Input.GetKeyDown(KeyCode.F);
        public static bool HoldPressed => Input.GetKeyDown(KeyCode.G);
        public static bool HoldHeld => Input.GetKey(KeyCode.G);
        public static bool RobotPressed => Input.GetKeyDown(KeyCode.T);
        public static bool ConfirmPressed => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        public static bool BackPressed => Input.GetKeyDown(KeyCode.Escape);
        public static bool MenuPressed => Input.GetKeyDown(KeyCode.Tab);

        public static Vector2 Arrows => new Vector2(
            Axis(KeyCode.RightArrow, KeyCode.LeftArrow), Axis(KeyCode.UpArrow, KeyCode.DownArrow));

        public static Vector3 Move => new Vector3(
            Axis(KeyCode.D, KeyCode.A), Axis(KeyCode.E, KeyCode.Q), Axis(KeyCode.W, KeyCode.S));

        static float Axis(KeyCode positive, KeyCode negative) =>
            (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);
#endif
    }
}
