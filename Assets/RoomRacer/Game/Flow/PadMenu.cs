using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The pages about what the player drives with: everything the game has found, a page to try every button, and one to
    /// change what the buttons of a gamepad do.
    /// </summary>
    public sealed class PadMenu
    {
        const float HoldToLeave = 0.9f;
        const float LongestWait = 8f;

        static readonly (PadUse use, string name)[] Uses =
        {
            (PadUse.Steer, "Steer"), (PadUse.Gas, "Gas"), (PadUse.Brake, "Brake and reverse"), (PadUse.Boost, "Boost"),
            (PadUse.Handbrake, "Handbrake"), (PadUse.PutBack, "Back on the road"),
        };

        readonly List<string> pushed = new List<string>();
        readonly List<(InputKind kind, string name)> devices = new List<(InputKind, string)>();
        readonly List<CardRow> found = new List<CardRow>();

        /// <summary>In a few words, for the settings.</summary>
        public static string Status => InHands.Now == null ? "none yet" : $"{Icon(InHands.Kind)} {Short(InHands.Now.Name)}";

        /// <summary>The gamepad went away while the player was driving with it, or there is nothing at all to drive with.</summary>
        public static bool IsMissing => Pad.IsMissing || InHands.Now == null;

        public static string Missing => !Pad.IsMissing ? "Nothing to drive with. Take your Quest controllers, or switch on a gamepad or a joystick."
            : $"{Short(Pad.Name)} is gone. Switch it on, or {(InHands.Now == null ? "take another controller." : $"go on with this one:\n{Icon(InHands.Kind)} {InHands.Now.Name}")}";
        public static string Found => InHands.Now == null ? null : $"<good>[check]<> Go on with {Icon(InHands.Kind)} {InHands.Now.Name}";

        public static string Icon(InputKind kind)
        {
            switch (kind)
            {
                case InputKind.Joystick: return "[stick]";
                case InputKind.QuestControllers: return "[quest]";
                case InputKind.Keyboard: return "[keys]";
                default: return "[pad]";
            }
        }

        static string Short(string name) => name.Length <= 24 ? name : name.Substring(0, 23) + "...";

        public IEnumerator Show(Stage stage)
        {
            var page = new CardPage { title = "Controllers" };
            stage.Card.Show(page);
            PadSign.IsQuiet = true;
            yield return null;
            for (;;)
            {
                CarInput now = InHands.Now;
                bool isPad = now is GamepadCarInput;
                page.text = now == null ? "Nothing yet. Switch on a gamepad or a joystick, or take your Quest controllers. The game finds them by itself."
                    : Keys();
                page.footer = now == null ? "The first time, pair a gamepad in the headset: Settings > Devices > Gamepad" : "To change to another one, just use it.     [B] Back";
                page.rows = Everything(now);
                page.items = isPad ? new[] { "Try it out", "Change the buttons", "Use the usual buttons" } : now != null ? new[] { "Try it out" } : new[] { "OK" };
                page.details = isPad ? new[] { null, null, Pad.Map == null || Pad.Map.IsChanged ? null : "[check]" } : null;
                page.selected = Mathf.Min(page.selected, page.items.Length - 1);
                bool pressed = stage.MoveThrough(page);
                if (stage.Buttons.Back || pressed && now == null) break;
                yield return null;
                if (!pressed) continue;
                if (page.selected == 0) yield return TryOut(stage);
                else if (page.selected == 1) yield return Change(stage);
                else Pad.Map?.Reset();
                stage.Card.Show(page);
                yield return null;
            }
            PadSign.IsQuiet = false;
            Sounds.Play(Sound.Undo);
        }

        // One line for each controller that is switched on.
        CardRow[] Everything(CarInput now)
        {
            found.Clear();
            foreach (CarInput input in InHands.There)
            {
                devices.Clear();
                input.ListAll(devices);
                for (int i = 0; i < devices.Count; i++)
                {
                    bool isNow = input == now && i == 0;
                    found.Add(new CardRow { left = $"{Icon(devices[i].kind)} {Short(devices[i].name)}", right = isNow ? "<good>[check] in use<>" : "ready", isMine = isNow });
                }
            }
            return found.ToArray();
        }

        /// <summary>How to open the pause menu with what the player has in the hands.</summary>
        public static string MenuButton => InHands.Now == null ? "[menu]" : InHands.Now.Label(PadUse.Menu);

        /// <summary>The most important buttons of what the player has in the hands, in two lines.</summary>
        public static string Keys()
        {
            CarInput now = InHands.Now;
            return now == null ? "Take a gamepad, a joystick or your Quest controllers"
                : $"{now.Label(PadUse.Gas)} Go   {now.Label(PadUse.Brake)} Brake   {now.Label(PadUse.Steer)} Steer\n{now.Label(PadUse.Boost)} Boost   {now.Label(PadUse.PutBack)} Reset car   {now.Label(PadUse.Menu)} Pause";
        }

        // Everything moves on the card while the player pushes it. Another controller can be tried right after this one.
        IEnumerator TryOut(Stage stage)
        {
            var page = new CardPage { title = "Try it out" };
            stage.Card.Show(page);
            float held = 0f;
            yield return null;
            while (held < HoldToLeave && InHands.Now != null)
            {
                CarInput now = InHands.Now;
                pushed.Clear();
                if (now is GamepadCarInput) Pad.ListPushed(pushed);
                page.small = $"<good>[check]<> {Icon(now.Kind)} {now.Name}";
                page.text = pushed.Count > 0 ? string.Join("   ", pushed) : "Press something";
                page.rows = Rows(now);
                held = now.Read(PadUse.Back) > Pad.Pressed ? held + Time.unscaledDeltaTime : 0f;
                page.footer = held > 0f ? "Keep holding..." : $"Hold {now.Label(PadUse.Back)} to go back";
                yield return null;
                if (stage.Buttons.Back && now.Read(PadUse.Back) <= Pad.Pressed) break;
            }
            Sounds.Play(Sound.Undo);
            while (InHands.Now != null && InHands.Now.Read(PadUse.Back) > Pad.Pressed) yield return null;
        }

        static CardRow[] Rows(CarInput now)
        {
            var rows = new CardRow[Uses.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                PadUse use = Uses[i].use;
                float level = now.Read(use);
                rows[i] = new CardRow { left = Uses[i].name, right = now.Label(use), level = level, goesBothWays = use == PadUse.Steer, isMine = Mathf.Abs(level) > Pad.Pressed };
            }
            return rows;
        }

        IEnumerator Change(Stage stage)
        {
            var page = new CardPage { title = "Change the buttons", footer = "[B] Back" };
            stage.Card.Show(page);
            yield return null;
            for (;;)
            {
                page.items = new string[Uses.Length];
                page.details = new string[Uses.Length];
                for (int i = 0; i < Uses.Length; i++)
                {
                    page.items[i] = Uses[i].name;
                    page.details[i] = Pad.Label(Uses[i].use);
                }
                bool pressed = stage.MoveThrough(page);
                if (stage.Buttons.Back || !Pad.IsConnected) yield break;
                yield return null;
                if (!pressed) continue;
                yield return Ask(stage, Uses[page.selected].use, Uses[page.selected].name);
                stage.Card.Show(page);
                yield return null;
            }
        }

        // Waits for one push. After a while without one, everything stays as it is.
        static IEnumerator Ask(Stage stage, PadUse use, string name)
        {
            string wanted = use == PadUse.Steer ? "Push a stick or the cross to the side" : "Press the button you want";
            var page = new CardPage { title = name };
            stage.Card.Show(page);
            Pad.Listen(use, true);
            string found = null;
            for (float left = LongestWait; left > 0f && found == null && Pad.IsConnected; left -= Time.unscaledDeltaTime)
            {
                page.text = $"{wanted}.\nNow it is {Pad.Label(use)}";
                page.footer = $"It stays like this in {Mathf.CeilToInt(left)}";
                yield return null;
                found = Pad.Listen(use);
            }
            if (found == null) yield break;
            Pad.Map.Set(use, found);
            Sounds.Play(Sound.Point);
            page.text = $"<good>[check]<> {name} is now {Pad.Label(use)}";
            page.footer = null;
            for (float wait = 0.7f; wait > 0f || Mathf.Abs(Pad.Read(use)) > Pad.Pressed; wait -= Time.unscaledDeltaTime) yield return null;
        }
    }
}
