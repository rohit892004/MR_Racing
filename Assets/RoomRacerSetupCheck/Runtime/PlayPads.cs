// Temporary. Written by Claude to try the pages about gamepads, with pretended gamepads of different makers. What they do goes
// the same way as with real ones, through Unity's Input System.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;

namespace RoomRacer
{
    public sealed class PlayPads : MonoBehaviour
    {
        readonly List<InputDevice> made = new List<InputDevice>();
        readonly List<InputDevice> resting = new List<InputDevice>();
        InputSettings.BackgroundBehavior before;
        InputSettings.EditorInputBehaviorInPlayMode editorBefore;
        Game game;
        AutoButtons buttons;
        CarOnTrack racer;
        Func<string, IEnumerator> snap;
        int wrong;

        public void Begin(Game game, CarOnTrack racer, AutoButtons buttons, Func<string, IEnumerator> snap, Action makeRoad, Action<bool> look, Action done)
        {
            this.game = game;
            this.racer = racer;
            this.buttons = buttons;
            this.snap = snap;
            buttons.rests = true;
            StartCoroutine(Show.Guard(Play(makeRoad, look, done), done));
        }

        CardPage Page() => game.Stage?.Card.Page;
        string Title() => Page() == null ? "" : Page().title ?? "";

        void Check(bool isRight, string what)
        {
            if (!isRight) wrong++;
            Show.Say($"{(isRight ? "ok" : "!! WRONG")}: {what}");
        }

        static void Push(InputDevice device, string path, float value)
        {
            using (StateEvent.From(device, out InputEventPtr news))
            {
                ((AxisControl)device.GetChildControl(path)).WriteValueIntoEvent(value, news);
                InputSystem.QueueEvent(news);
            }
        }

        static IEnumerator Tap(InputDevice device, string path, float value = 1f)
        {
            Push(device, path, value);
            yield return new WaitForSecondsRealtime(0.15f);
            Push(device, path, 0f);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        InputDevice Add(string layout)
        {
            InputDevice device = InputSystem.AddDevice(layout);
            made.Add(device);
            return device;
        }

        // An old gamepad from a maker nobody knows. Unity only learns from its description what it has.
        InputDevice AddStrange()
        {
            var elements = new List<HID.HIDElementDescriptor>();
            void Axis(HID.GenericDesktop usage, int at) => elements.Add(new HID.HIDElementDescriptor
            {
                usage = (int)usage, usagePage = HID.UsagePage.GenericDesktop, reportType = HID.HIDReportType.Input, reportId = 1, reportSizeInBits = 8, reportOffsetInBits = 8 + at * 8,
                logicalMin = 0, logicalMax = 255,
            });
            Axis(HID.GenericDesktop.X, 0);
            Axis(HID.GenericDesktop.Y, 1);
            Axis(HID.GenericDesktop.Z, 2);
            Axis(HID.GenericDesktop.Rz, 3);
            for (int i = 0; i < 10; i++)
                elements.Add(new HID.HIDElementDescriptor
                {
                    usage = i + 1, usagePage = HID.UsagePage.Button, reportType = HID.HIDReportType.Input, reportId = 1, reportSizeInBits = 1, reportOffsetInBits = 40 + i, logicalMin = 0, logicalMax = 1,
                });
            InputDevice device = InputSystem.AddDevice(new InputDeviceDescription
            {
                interfaceName = "HID", manufacturer = "Nobody", product = "USB Gamepad 2000",
                capabilities = new HID.HIDDeviceDescriptor
                {
                    vendorId = 0x1234, productId = 0x4321, usage = (int)HID.GenericDesktop.Joystick, usagePage = HID.UsagePage.GenericDesktop, inputReportSize = 8, elements = elements.ToArray(),
                }.ToJson(),
            });
            made.Add(device);
            return device;
        }

        void Remove(InputDevice device)
        {
            made.Remove(device);
            InputSystem.RemoveDevice(device);
        }

        IEnumerator Until(Func<bool> ready, float most, string why)
        {
            // The first frames are slow, and they should not count as much as they take.
            for (float t = 0f; t < most && !ready(); t += Mathf.Min(Time.unscaledDeltaTime, 0.1f)) yield return null;
            Check(ready(), why);
        }

        IEnumerator Choose(string item)
        {
            CardPage page = Page();
            int at = page == null ? -1 : Array.FindIndex(page.items, one => one.Contains(item));
            if (at < 0)
            {
                Check(false, $"there is '{item}' on {Title()}");
                yield break;
            }
            for (int i = 0; i < 12 && Page() == page && page.selected != at; i++)
            {
                buttons.Do(page.selected < at ? "down" : "up");
                yield return new WaitForSecondsRealtime(0.2f);
            }
            buttons.Do("ok");
            yield return new WaitForSecondsRealtime(0.35f);
        }

        IEnumerator Play(Action makeRoad, Action<bool> look, Action done)
        {
            Progress.HasMetMira = true;
            before = InputSystem.settings.backgroundBehavior;
            editorBefore = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            // OpenXR has a layout with nearly the same name, and in the Editor it takes the place of the one all gamepads need.
            if (InputSystem.LoadLayout("Dpad") is InputControlLayout cross && cross.isDeviceLayout)
            {
                Show.Say("the Dpad layout was OpenXR's");
                InputSystem.RegisterLayout<DpadControl>("Dpad");
            }

            // A real one that is plugged in would mix in.
            foreach (InputDevice one in InputSystem.devices)
                if ((one is Gamepad || one is Joystick) && one.enabled) resting.Add(one);
            foreach (InputDevice one in resting) InputSystem.DisableDevice(one);
            yield return Until(() => Title() == "ROOM RACER", 20f, "the main menu is there");
            yield return Choose("Settings");
            Check(!Pad.IsConnected, $"no gamepad yet, in hands: {InHands.Kind}");
            yield return snap("01_none");

            InputDevice xbox = Add("XInputControllerWindows");
            yield return new WaitForSecondsRealtime(0.3f);
            Check(Pad.Brand == PadBrand.Xbox, $"Xbox: {Pad.Name}, {Pad.Brand}, gas {Pad.Label(PadUse.Gas)}");
            Check(InHands.Kind == InputKind.Gamepad && InHands.Brand == PadBrand.Xbox, $"it counts without a push: {InHands.Now?.Name}");
            Pad.Map.Reset();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return snap("01b_found");
            yield return Choose("Controller");
            yield return snap("02_xbox");
            yield return Choose("Try it out");
            Push(xbox, "rightTrigger", 0.7f);
            yield return null;
            Push(xbox, "leftStick/x", -0.6f);
            yield return null;
            Push(xbox, "buttonSouth", 1f);
            yield return new WaitForSecondsRealtime(0.4f);
            Check(Mathf.Abs(Pad.Read(PadUse.Gas) - 0.7f) < 0.1f && Pad.Read(PadUse.Steer) < -0.4f && Pad.IsPressed(PadUse.Boost), $"gas {Pad.Read(PadUse.Gas):0.00}, steer {Pad.Read(PadUse.Steer):0.00}, boost {Pad.Read(PadUse.Boost):0.00}");
            yield return snap("03_try");
            foreach (string path in new[] { "rightTrigger", "leftStick/x", "buttonSouth" })
            {
                Push(xbox, path, 0f);
                yield return null;
            }
            Push(xbox, "buttonEast", 1f);
            yield return new WaitForSecondsRealtime(1.3f);
            Push(xbox, "buttonEast", 0f);
            yield return new WaitForSecondsRealtime(0.4f);
            Check(Title() == "Controllers", $"holding B goes back, now {Title()}");

            yield return Choose("Change the buttons");
            yield return snap("04_change");
            yield return Choose("Gas");
            yield return snap("05_ask");
            yield return Tap(xbox, "buttonWest");
            yield return snap("06_changed");
            yield return new WaitForSecondsRealtime(1f);
            Check(Pad.Map.PathsFor(PadUse.Gas)[0] == "buttonWest", $"gas is now {Pad.Label(PadUse.Gas)}");
            yield return snap("07_change");
            buttons.Do("back");
            yield return new WaitForSecondsRealtime(0.4f);

            InputDevice sony = Add("DualSenseGamepadHID");
            yield return Tap(sony, "buttonNorth");
            Check(Pad.Brand == PadBrand.PlayStation, $"PlayStation: {Pad.Name}, {Pad.Brand}, gas {Pad.Label(PadUse.Gas)}");
            Check(Pad.Map.PathsFor(PadUse.Gas)[0] == "rightTrigger", "the PlayStation gamepad keeps its own buttons");
            yield return snap("08_playstation");

            InputDevice nintendo = Add("SwitchProControllerHID");
            yield return Tap(nintendo, "buttonNorth");
            Check(Pad.Brand == PadBrand.Nintendo, $"Nintendo: {Pad.Name}, {Pad.Brand}");
            yield return snap("09_nintendo");

            // The stick of the pretended Nintendo gamepad stays at the side. That must not keep another one out.
            InputDevice strange = AddStrange();
            yield return new WaitForSecondsRealtime(3.3f);
            yield return Tap(strange, "button4");
            Check(Pad.Brand == PadBrand.Other, $"unknown: {Pad.Name}, {Pad.Brand}, layout {strange.layout}");
            Check(InHands.Kind == InputKind.Joystick, $"it is a joystick: {InHands.Kind}, {InHands.There.Count} kinds are there");
            foreach (PadUse use in PadMap.Changeable) Show.Say($"   {use}: {string.Join(", ", Pad.Map.PathsFor(use))} = {Pad.Label(use)}");
            Check(Pad.Map.PathsFor(PadUse.Gas).Count > 0 && Pad.Map.PathsFor(PadUse.Boost).Count > 0, "the unknown gamepad has buttons for gas and boost");
            yield return snap("10_unknown");
            yield return Choose("Try it out");
            Push(strange, "stick/x", 0.9f);
            yield return new WaitForSecondsRealtime(0.3f);
            Check(Pad.Read(PadUse.Steer) > 0.5f, $"the unknown gamepad steers: {Pad.Read(PadUse.Steer):0.00}");
            yield return snap("11_unknowntry");
            Push(strange, "stick/x", 0f);
            yield return new WaitForSecondsRealtime(0.2f);
            buttons.Do("back");
            yield return new WaitForSecondsRealtime(0.5f);

            Remove(strange);
            yield return new WaitForSecondsRealtime(0.3f);
            Check(Pad.IsConnected, $"another one goes on: {Pad.Name}");
            Remove(nintendo);
            Remove(sony);
            Remove(xbox);
            yield return new WaitForSecondsRealtime(0.4f);
            Check(!Pad.IsConnected && InHands.Kind == InputKind.Keyboard, $"all are gone, back to {InHands.Kind}");
            yield return snap("12_gone");
            xbox = Add("XInputControllerWindows");
            yield return Tap(xbox, "buttonNorth");
            Check(Pad.Map.PathsFor(PadUse.Gas)[0] == "buttonWest", $"plugged in again, it still has gas on {Pad.Label(PadUse.Gas)}");
            yield return Choose("Use the usual buttons");
            Check(Pad.Map.PathsFor(PadUse.Gas)[0] == "rightTrigger", $"the usual buttons are back: {Pad.Label(PadUse.Gas)}");
            buttons.Do("back", "back");
            yield return new WaitForSecondsRealtime(0.8f);

            // In the main menu: the sign for a joystick, and for the gamepad when it comes again.
            strange = AddStrange();
            yield return Tap(strange, "button4");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return snap("13_joystick");
            Remove(strange);

            // Driving, and then the battery is empty.
            if (game.Stage.Builder.Layout.Points.Count == 0) makeRoad();
            yield return new WaitForSecondsRealtime(0.6f);
            look(true);
            var steps = (Steps)typeof(Game).GetField("steps", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
            steps.Run((IEnumerator)typeof(Game).GetMethod("FreeDrive", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null));
            yield return Until(() => Title() == "Take the car", 10f, "the car can be taken");
            yield return new WaitForSecondsRealtime(0.6f);
            buttons.Do("ok");
            yield return Until(() => game.Stage.Seat.Driver == Driver.Player, 10f, "free driving has begun");
            Push(xbox, "rightTrigger", 1f);
            yield return new WaitForSecondsRealtime(1.2f);
            Check(racer.Car.Speed > 0.3f, $"the gamepad drives the car: {racer.Car.Speed:0.0} m/s");
            yield return snap("20_drive");
            Remove(xbox);
            yield return new WaitForSecondsRealtime(0.5f);
            Check(game.IsPaused, "the game waits when the gamepad is gone");
            yield return snap("21_lost");
            xbox = Add("XInputControllerWindows");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return snap("22_back");
            yield return Tap(xbox, "buttonSouth");
            Check(!game.IsPaused, "and goes on with A");
            Push(xbox, "rightTrigger", 1f);
            yield return new WaitForSecondsRealtime(1f);
            Check(racer.Car.Speed > 0.3f, $"it drives again: {racer.Car.Speed:0.0} m/s");
            yield return snap("23_drive");
            Show.Say($"pads finished, {wrong} wrong");
            TidyUp();
            done();
        }

        void TidyUp()
        {
            foreach (InputDevice one in made) InputSystem.RemoveDevice(one);
            made.Clear();
            foreach (InputDevice one in resting) InputSystem.EnableDevice(one);
            if (resting.Count > 0 || game != null)
            {
                InputSystem.settings.backgroundBehavior = before;
                InputSystem.settings.editorInputBehaviorInPlayMode = editorBefore;
            }
            resting.Clear();
            game = null;
        }

        void OnDestroy()
        {
            if (game != null) TidyUp();
        }
    }
}
#endif
