using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Drives with any gamepad, joystick or steering wheel, on the headset over Bluetooth and on a computer. Without changes:
    /// right trigger goes, left trigger brakes and reverses, left stick steers, the lower button boosts, the right one is the
    /// handbrake, and the upper one puts the car back on the track. The player can change all of that, see Pad.
    /// </summary>
    [AddComponentMenu("Room Racer/Gamepad Car Input")]
    public sealed class GamepadCarInput : CarInput
    {
        public override CarControls Controls => new CarControls
        {
            gas = Pad.Read(PadUse.Gas),
            brake = Pad.Read(PadUse.Brake),
            steer = Pad.Read(PadUse.Steer),
            boost = Pad.IsPressed(PadUse.Boost),
            handbrake = Pad.IsPressed(PadUse.Handbrake),
        };

        public override bool PutBackPressed => Pad.WasPressed(PadUse.PutBack);
        public override InputKind Kind => Pad.IsJoystick ? InputKind.Joystick : InputKind.Gamepad;
        public override bool IsThere => Pad.IsConnected;
        public override string Name => Pad.Name;
        public override PadBrand Brand => Pad.Brand;
        public override bool IsUsed => Pad.IsNew || Pad.IsMoving;
        public override string Label(PadUse use) => Pad.Label(use);
        public override float Read(PadUse use) => Pad.Read(use);
        public override void ListAll(List<(InputKind kind, string name)> all) => Pad.ListAll(all);

#if !(ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM)
        void Start() => Debug.LogWarning("Gamepads need Unity's Input System package. Switch it on in Project Settings > Player > Active Input Handling.", this);
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        // On a Quest, the system keyboard gets to see every button press first, and it can keep it. There is nothing
        // to type in this game, so its window tells Android to leave the keyboard out.
        void Awake()
        {
            const int NoKeyboard = 0x20000;    // WindowManager.LayoutParams.FLAG_ALT_FOCUSABLE_IM

            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                using AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow");
                window.Call("addFlags", NoKeyboard);
                activity.Dispose();
            }));
        }
#endif
    }
}
