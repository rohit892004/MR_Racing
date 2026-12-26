using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace RoomRacer
{
    /// <summary>Whose buttons a controller has. The left Quest controller has X and Y where the right one has A and B.</summary>
    public enum PadBrand { None, Xbox, PlayStation, Nintendo, Other, LeftQuest }

    /// <summary>What a button or a stick can be for.</summary>
    public enum PadUse { Steer, Gas, Brake, Boost, Handbrake, PutBack, Choose, Back, Menu }

    /// <summary>
    /// The gamepad in the player's hands, whatever it is. The game asks for Gas or Boost, and never for a button. Which button
    /// that is stands in a Pad Map, one for every kind of gamepad, and the player can change it. With several gamepads, the one
    /// that was used last counts. They can come and go at any time.
    /// </summary>
    public static class Pad
    {
        /// <summary>A button counts as pressed from here on.</summary>
        public const float Pressed = 0.5f;

        const float InHands = 0.15f;

        // Whoever didn't touch it for this long doesn't drive with it (seconds).
        const float StillInUse = 8f;

        // A stick that never comes back to the middle must not keep the other gamepads out: hands move, worn out sticks don't
        // (seconds).
        const float Stuck = 3f;

        // Whoever switches a gamepad on wants to use it, also before the first button (seconds).
        const float New = 0.5f;
        static readonly int Uses = Enum.GetValues(typeof(PadUse)).Length;

        static readonly float[] now = new float[Uses];
        static readonly float[] before = new float[Uses];
        static int frame = -1;
        static bool wasThere;
        static bool wasHere = true;
        static bool isMissing;
        static bool isMoving;
        static float usedAt = float.NegativeInfinity;
        static float foundAt = float.NegativeInfinity;

        public static bool IsConnected
        {
            get
            {
                Refresh();
                return Brand != PadBrand.None;
            }
        }

        /// <summary>None while no gamepad is there.</summary>
        public static PadBrand Brand { get; private set; }

        /// <summary>Its own name, like Xbox Wireless Controller. Stays after it is gone, to say what is missing.</summary>
        public static string Name { get; private set; } = "";

        /// <summary>It is a joystick or a steering wheel, and not a gamepad.</summary>
        public static bool IsJoystick { get; private set; }

        /// <summary>It was switched on, or taken instead of another one, a moment ago.</summary>
        public static bool IsNew
        {
            get
            {
                Refresh();
                return Brand != PadBrand.None && Time.unscaledTime < foundAt + New;
            }
        }

        /// <summary>What its buttons are for, or null.</summary>
        public static PadMap Map { get; private set; }

        /// <summary>
        /// The gamepad went away in the middle of the game: its battery is empty, or it was switched off. True until one is
        /// there again. A gamepad that nobody used doesn't count.
        /// </summary>
        public static bool IsMissing
        {
            get
            {
                Refresh();
                return isMissing;
            }
        }

        /// <summary>True while the player pushes a stick or a button, so while there are hands around it.</summary>
        public static bool IsInUse { get; private set; }

        /// <summary>Like In Use, but a worn out stick that never comes back to the middle doesn't count.</summary>
        public static bool IsMoving
        {
            get
            {
                Refresh();
                return isMoving;
            }
        }

        /// <summary>0 to 1, and -1 to 1 for steering.</summary>
        public static float Read(PadUse use)
        {
            Refresh();
            return now[(int)use];
        }

        public static bool IsPressed(PadUse use) => Read(use) > Pressed;

        /// <summary>True only on the frame it goes down.</summary>
        public static bool WasPressed(PadUse use) => Read(use) > Pressed && before[(int)use] <= Pressed;

        /// <summary>How to write a use on a sign, like [RT] or Left Stick.</summary>
        public static string Label(PadUse use)
        {
            Refresh();
            return Map == null ? "-" : Map.Label(use);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            frame = -1;
            wasHere = true;
            wasThere = isMissing = isMoving = IsInUse = false;
            usedAt = foundAt = float.NegativeInfinity;
            Brand = PadBrand.None;
            IsJoystick = false;
            Map = null;
            Name = "";
            Array.Clear(now, 0, Uses);
#if ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM
            device = null;
            movements.Clear();
#endif
        }

        // Whoever asks first in a frame brings it up to date.
        static void Refresh()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            Array.Copy(now, before, Uses);
            Find();
            bool isThere = Brand != PadBrand.None;
            if (isThere) isMissing = false;
            else if (wasThere) isMissing = Time.unscaledTime < usedAt + StillInUse;
            if (IsInUse) usedAt = Time.unscaledTime;
            wasThere = isThere;

            // The press that closes Meta's menu is still down when the player is back. It isn't for the game.
            bool isHere = Attention.IsHere;
            for (int i = 0; i < Uses; i++) now[i] = Map == null || !wasThere || !isHere ? 0f : Measure(Map, (PadUse)i);
            if (isHere && !wasHere) Array.Copy(now, before, Uses);
            wasHere = isHere;
        }

#if ENABLE_INPUT_SYSTEM && ROOMRACER_INPUT_SYSTEM
        static InputDevice device;
        static readonly Dictionary<string, float> atRest = new Dictionary<string, float>();
        static readonly Dictionary<int, Movement> movements = new Dictionary<int, Movement>();

        struct Movement
        {
            public float sum;
            public float changedAt;
        }

        static bool IsPad(InputDevice one) => (one is Gamepad || one is Joystick && !IsPartOfHeadset(one)) && one.added && one.enabled;

        // The Quest shows its own controllers a second time, as a joystick from Meta that nobody holds.
        static bool IsPartOfHeadset(InputDevice one) => one.description.capabilities != null && one.description.capabilities.Contains("\"vendorId\":10291");

        static void Find()
        {
            InputDevice next = device != null && IsPad(device) ? device : null;
            bool nextIsHeld = next != null && IsHeld(next);
            foreach (InputDevice one in InputSystem.devices)
            {
                if (!IsPad(one) || one == next) continue;
                bool isHeld = IsHeld(one);

                // Somebody took another one in the hands.
                if (next != null && (!isHeld || nextIsHeld)) continue;
                next = one;
                nextIsHeld = isHeld;
            }
            IsInUse = next != null && IsPushed(next);
            isMoving = nextIsHeld;
            if (next == device && Map != null) return;
            device = next;
            if (device == null)
            {
                Brand = PadBrand.None;
                Map = null;
                return;
            }
            foundAt = Time.unscaledTime;
            Name = NiceName(device);
            Brand = BrandOf(device);
            IsJoystick = !(device is Gamepad);
            Map = PadMap.For(KeyOf(device), device is Gamepad, Paths(device));
        }

        /// <summary>All gamepads and joysticks that are switched on. The one that counts comes first.</summary>
        public static void ListAll(List<(InputKind kind, string name)> all)
        {
            Refresh();
            if (device == null) return;
            all.Add((KindOf(device), Name));
            foreach (InputDevice one in InputSystem.devices)
                if (one != device && IsPad(one)) all.Add((KindOf(one), NiceName(one)));
        }

        static InputKind KindOf(InputDevice one) => one is Joystick ? InputKind.Joystick : InputKind.Gamepad;

        static bool IsHeld(InputDevice one)
        {
            float sum = 0f;
            int number = 1;
            foreach (InputControl control in one.allControls)
                if (control is AxisControl axis && !control.noisy && !control.synthetic) sum += axis.ReadValue() * number++;
            if (!movements.TryGetValue(one.deviceId, out Movement movement) || Mathf.Abs(sum - movement.sum) > 0.001f)
            {
                movement.sum = sum;
                movement.changedAt = Time.unscaledTime;
                movements[one.deviceId] = movement;
            }
            return Time.unscaledTime < movement.changedAt + Stuck && IsPushed(one);
        }

        static bool IsPushed(InputDevice one)
        {
            if (one is Gamepad pad)
                return pad.leftStick.ReadValue().magnitude > InHands || pad.rightStick.ReadValue().magnitude > InHands || pad.rightTrigger.ReadValue() > InHands
                    || pad.leftTrigger.ReadValue() > InHands || pad.dpad.ReadValue().sqrMagnitude > 0f || pad.buttonSouth.isPressed || pad.buttonEast.isPressed
                    || pad.buttonWest.isPressed || pad.buttonNorth.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed
                    || pad.startButton.isPressed || pad.selectButton.isPressed;
            foreach (InputControl control in one.allControls)
                if (control is ButtonControl button && !button.synthetic && !button.noisy && button.isPressed) return true;
            return one is Joystick joystick && joystick.stick.ReadValue().magnitude > InHands * 2f;
        }

        static string NiceName(InputDevice one)
        {
            string name = one.description.product;
            if (string.IsNullOrEmpty(name)) name = one.displayName;
            return string.IsNullOrEmpty(name) ? "Gamepad" : name.Trim();
        }

        // The numbers of the maker stand in the description on Android and for USB devices. The name helps with all others.
        static PadBrand BrandOf(InputDevice one)
        {
            string all = $"{one.layout} {one.description.manufacturer} {one.description.product} {one.description.interfaceName} {one.description.capabilities}".ToLowerInvariant();
            bool Has(params string[] words) => Array.Exists(words, word => all.Contains(word));
            if (Has("xbox", "xinput", "microsoft", "\"vendorid\":1118")) return PadBrand.Xbox;
            if (Has("dualshock", "dualsense", "playstation", "sony", "\"vendorid\":1356")) return PadBrand.PlayStation;
            if (Has("nintendo", "switch", "joy-con", "\"vendorid\":1406")) return PadBrand.Nintendo;
            return PadBrand.Other;
        }

        // Two gamepads of the same kind share a map.
        static string KeyOf(InputDevice one) => $"{one.layout}|{one.description.product}";

        static List<string> Paths(InputDevice one)
        {
            var paths = new List<string>();
            foreach (InputControl control in one.allControls)
                if (control is AxisControl && !control.noisy) paths.Add(PathOf(control));
            return paths;
        }

        static string PathOf(InputControl control) => control.path.Substring(control.device.path.Length + 1);

        static float Measure(PadMap map, PadUse use)
        {
            float most = 0f;
            foreach (string path in map.PathsFor(use))
            {
                float value = Value(path);
                if (use != PadUse.Steer) value = Mathf.Max(0f, value);
                if (Mathf.Abs(value) > Mathf.Abs(most)) most = value;
            }
            return Mathf.Clamp(most, -1f, 1f);
        }

        static float Value(string path) => device.TryGetChildControl(path) is AxisControl axis ? axis.ReadValue() : 0f;

        /// <summary>
        /// For choosing a button: gives what the player pushes, or null. Call Listen once with true to begin, and then every
        /// frame. A trigger that isn't quite at zero by itself doesn't count.
        /// </summary>
        public static string Listen(PadUse use, bool begins = false)
        {
            Refresh();
            if (device == null) return null;
            if (begins) atRest.Clear();
            foreach (InputControl control in device.allControls)
            {
                if (!(control is AxisControl axis) || control.noisy) continue;
                string path = PathOf(control);
                float value = axis.ReadValue();
                if (!atRest.TryGetValue(path, out float rest))
                {
                    atRest[path] = value;
                    continue;
                }

                // Something that was held down at the beginning can be used after it was let go.
                if (Mathf.Abs(value) < Mathf.Abs(rest)) atRest[path] = rest = value;
                if (PadMap.Fits(use, path, control is ButtonControl) && Mathf.Abs(value - rest) > 0.55f) return path;
            }
            return null;
        }

        /// <summary>What the player pushes at this moment, for the page to try things out: names and how far.</summary>
        public static void ListPushed(List<string> names)
        {
            names.Clear();
            Refresh();
            if (device == null) return;
            foreach (InputControl control in device.allControls)
            {
                if (!(control is AxisControl axis) || control.noisy || control.synthetic) continue;
                string path = PathOf(control);
                if (path.EndsWith("/up") || path.EndsWith("/down") || path.EndsWith("/left") || path.EndsWith("/right")) continue;
                float value = axis.ReadValue();
                if (Mathf.Abs(value) > InHands) names.Add(control is ButtonControl && value > 0.99f ? PadMap.LabelOf(path) : $"{PadMap.LabelOf(path)} {value:0.0}");
            }
        }
#else
        static void Find()
        {
        }

        static float Measure(PadMap map, PadUse use) => 0f;
        public static void ListAll(List<(InputKind kind, string name)> all)
        {
        }

        public static string Listen(PadUse use, bool begins = false) => null;
        public static void ListPushed(List<string> names) => names.Clear();
#endif
    }
}
