using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The pages about the player's gamepad: which one it is, a page to try every button, and one to change what they do.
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

        /// <summary>In a few words, for the settings.</summary>
        public static string Status => Pad.IsConnected ? $"[pad] {Short(Pad.Name)}" : "[pad] not connected";

        /// <summary>For a gamepad that went away while the player was driving with it.</summary>
        public static string Missing => $"{Short(Pad.Name)} is gone. Switch it on, or take the left Quest controller.";
        public static string Found => $"<good>[check]<> {Short(Pad.Name)} is back.";

        static string Short(string name) => name.Length <= 24 ? name : name.Substring(0, 23) + "...";

        public IEnumerator Show(Stage stage)
        {
            var page = new CardPage { title = "Controller", footer = "[B] Back" };
            stage.Card.Show(page);
            yield return null;
            for (;;)
            {
                bool isThere = Pad.IsConnected;
                page.text = isThere ? $"<good>[check]<> {Pad.Name}\n{Keys()}"
                    : "No gamepad is connected. Switch it on. The first time, pair it in the headset: Settings > Devices > Gamepad.\nThe left Quest controller works too: trigger, grip and stick.";
                page.items = isThere ? new[] { "Try it out", "Change the buttons", "Use the usual buttons" } : new[] { "OK" };
                page.details = isThere ? new[] { null, null, Pad.Map.IsChanged ? null : "[check]" } : null;
                page.selected = Mathf.Min(page.selected, page.items.Length - 1);
                bool pressed = stage.MoveThrough(page);
                if (stage.Buttons.Back || pressed && !isThere) break;
                yield return null;
                if (!pressed) continue;
                if (page.selected == 0) yield return TryOut(stage);
                else if (page.selected == 1) yield return Change(stage);
                else Pad.Map.Reset();
                stage.Card.Show(page);
                yield return null;
            }
            Sounds.Play(Sound.Undo);
        }

        /// <summary>The most important buttons, in two lines.</summary>
        public static string Keys() => $"{Pad.Label(PadUse.Gas)} Go   {Pad.Label(PadUse.Brake)} Brake   {Pad.Label(PadUse.Steer)} Steer\n{Pad.Label(PadUse.Boost)} Boost   {Pad.Label(PadUse.PutBack)} Back on the road";

        // Everything moves on the card while the player pushes it.
        IEnumerator TryOut(Stage stage)
        {
            var page = new CardPage { title = "Try it out" };
            stage.Card.Show(page);
            float held = 0f;
            yield return null;
            while (held < HoldToLeave && Pad.IsConnected)
            {
                Pad.ListPushed(pushed);
                page.small = $"<good>[check]<> {Pad.Name}";
                page.text = pushed.Count == 0 ? "Press something" : string.Join("   ", pushed);
                page.rows = Rows();
                held = Pad.IsPressed(PadUse.Back) ? held + Time.unscaledDeltaTime : 0f;
                page.footer = held > 0f ? "Keep holding..." : "Hold [B] to go back";
                yield return null;
                if (stage.Buttons.Back && !Pad.IsPressed(PadUse.Back)) break;
            }
            Sounds.Play(Sound.Undo);
            while (Pad.IsPressed(PadUse.Back)) yield return null;
        }

        static CardRow[] Rows()
        {
            var rows = new CardRow[Uses.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                PadUse use = Uses[i].use;
                float level = Pad.Read(use);
                rows[i] = new CardRow { left = Uses[i].name, right = Pad.Label(use), level = level, goesBothWays = use == PadUse.Steer, isMine = Mathf.Abs(level) > Pad.Pressed };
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
