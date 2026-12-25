using UnityEngine;
#if ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RoomRacer
{
    /// <summary>
    /// Menus with any gamepad: the lower button chooses, the right one goes back, the menu button pauses. The left stick and
    /// the cross move through a list.
    /// </summary>
    [AddComponentMenu("Room Racer/Gamepad Menu Input")]
    public sealed class GamepadMenuInput : MenuInput
    {
        public override bool ConfirmPressed => Pad.WasPressed(PadUse.Choose);
        public override bool BackPressed => Pad.WasPressed(PadUse.Back);
        public override bool MenuPressed => Pad.WasPressed(PadUse.Menu);

#if ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM
        // Menus are for the stick and the cross, whatever the player steers with.
        static Vector2 Push
        {
            get
            {
                Vector2 push = Vector2.zero;
                foreach (InputDevice device in InputSystem.devices)
                {
                    Vector2 one = device is Gamepad pad ? Larger(pad.leftStick.ReadValue(), pad.dpad.ReadValue())
                        : device is Joystick joystick ? Larger(joystick.stick.ReadValue(), joystick.hatswitch != null ? joystick.hatswitch.ReadValue() : Vector2.zero) : Vector2.zero;
                    push = Larger(push, one);
                }
                return push;
            }
        }

        static Vector2 Larger(Vector2 a, Vector2 b) => a.sqrMagnitude >= b.sqrMagnitude ? a : b;

        public override float Stick => Push.y;
        public override float StickAside => Push.x;
#else
        public override float Stick => 0f;
#endif
    }
}
