using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Which button of one kind of gamepad is for what. The usual gamepads all have the same buttons in the same places. For
    /// others it makes a good guess. What the player changes stays on this headset, for this kind of gamepad only.
    /// </summary>
    public sealed class PadMap
    {
        const string Prefix = "RoomRacer.pad.";

        /// <summary>The uses that a player can change.</summary>
        public static readonly PadUse[] Changeable = { PadUse.Steer, PadUse.Gas, PadUse.Brake, PadUse.Boost, PadUse.Handbrake, PadUse.PutBack };

        static readonly Dictionary<PadUse, string[]> Usual = new Dictionary<PadUse, string[]>
        {
            [PadUse.Steer] = new[] { "leftStick/x" },
            [PadUse.Gas] = new[] { "rightTrigger" },
            [PadUse.Brake] = new[] { "leftTrigger" },
            [PadUse.Boost] = new[] { "buttonSouth" },
            [PadUse.Handbrake] = new[] { "buttonEast", "rightShoulder" },
            [PadUse.PutBack] = new[] { "buttonNorth" },
            [PadUse.Choose] = new[] { "buttonSouth" },
            [PadUse.Back] = new[] { "buttonEast" },
            [PadUse.Menu] = new[] { "start", "select" },
        };

        // For something that is no usual gamepad: what a control for this is likely to be called, best first. Buttons that are
        // still free fill the rest, in this order.
        static readonly (PadUse use, string[] names)[] Guesses =
        {
            (PadUse.Steer, new[] { "leftStick/x", "stick/x", "wheel", "x", "hat/x" }),
            (PadUse.Gas, new[] { "rightTrigger", "gas", "throttle", "accelerator", "rz", "slider" }),
            (PadUse.Brake, new[] { "leftTrigger", "brake", "z" }),
            (PadUse.Boost, new[] { "buttonSouth", "trigger", "button1" }),
            (PadUse.Handbrake, new[] { "buttonEast", "button2" }),
            (PadUse.PutBack, new[] { "buttonNorth", "button4", "button3" }),
            (PadUse.Menu, new[] { "start", "select", "button10", "button9", "button8" }),
        };

        readonly Dictionary<PadUse, string[]> paths = new Dictionary<PadUse, string[]>();
        readonly string key;
        readonly bool isUsual;
        readonly List<string> controls;

        PadMap(string key, bool isUsual, List<string> controls)
        {
            this.key = key;
            this.isUsual = isUsual;
            this.controls = controls;
        }

        /// <summary>The player has changed something.</summary>
        public bool IsChanged { get; private set; }

        /// <summary>The map for this kind of gamepad, with what the player changed earlier.</summary>
        public static PadMap For(string key, bool isUsual, List<string> controls)
        {
            var map = new PadMap(key, isUsual, controls);
            map.SetUsual();
            map.Load(PlayerPrefs.GetString(Prefix + key, ""));
            return map;
        }

        public IReadOnlyList<string> PathsFor(PadUse use) => paths.TryGetValue(use, out string[] found) ? found : Array.Empty<string>();

        void SetUsual()
        {
            paths.Clear();
            IsChanged = false;
            if (isUsual)
            {
                foreach (KeyValuePair<PadUse, string[]> one in Usual) paths[one.Key] = one.Value;
                return;
            }
            var taken = new HashSet<string>();
            foreach ((PadUse use, string[] names) in Guesses)
            {
                string found = Array.Find(names, name => controls.Contains(name) && !taken.Contains(name))
                    ?? controls.Find(path => use != PadUse.Steer && IsPlainButton(path) && !taken.Contains(path));
                if (found == null) continue;
                taken.Add(found);
                paths[use] = new[] { found };
            }

            // Menus work with the same two buttons as boost and handbrake, like on every other gamepad.
            if (paths.TryGetValue(PadUse.Boost, out string[] first)) paths[PadUse.Choose] = first;
            if (paths.TryGetValue(PadUse.Handbrake, out string[] second)) paths[PadUse.Back] = second;
        }

        static bool IsPlainButton(string path) =>
            path.IndexOf('/') < 0 && (path.StartsWith("button") || path.EndsWith("Shoulder") || path.EndsWith("rigger"));

        /// <summary>Can this control be used for that? Steering needs something that goes to both sides.</summary>
        public static bool Fits(PadUse use, string path, bool isButton)
        {
            bool isStick = path.IndexOf('/') >= 0;
            if (use == PadUse.Steer) return path.EndsWith("/x") || !isButton && !isStick;
            return !isStick || path.StartsWith("dpad/") && !path.EndsWith("/x") && !path.EndsWith("/y");
        }

        /// <summary>
        /// Gives a use another control. If something else had it, that gets the old one. A stick can't change places with a
        /// button, so then it gets a button that is free.
        /// </summary>
        public void Set(PadUse use, string path)
        {
            string[] old = paths.TryGetValue(use, out string[] found) ? found : new string[0];
            foreach (PadUse other in Changeable)
            {
                if (other == use || Array.IndexOf(PathsFor(other) as string[], path) < 0) continue;
                string[] rest = Array.FindAll((string[])PathsFor(other), one => one != path);
                paths[other] = rest.Length > 0 ? rest : other == PadUse.Steer || use == PadUse.Steer ? rest : old;
            }
            paths[use] = new[] { path };
            foreach (PadUse other in Changeable)
                if (PathsFor(other).Count == 0) paths[other] = FreeFor(other);
            IsChanged = true;
            Save();
        }

        string[] FreeFor(PadUse use)
        {
            var taken = new HashSet<string>();
            foreach (PadUse other in Changeable) taken.UnionWith(PathsFor(other));
            bool IsGood(string path) => !taken.Contains(path) && controls.Contains(path) && (use == PadUse.Steer ? path.EndsWith("/x") : IsPlainButton(path));
            string found = Array.Find(Usual[use], IsGood) ?? controls.Find(IsGood);
            return found == null ? new string[0] : new[] { found };
        }

        /// <summary>Forgets what the player changed.</summary>
        public void Reset()
        {
            SetUsual();
            PlayerPrefs.DeleteKey(Prefix + key);
            PlayerPrefs.Save();
        }

        void Save()
        {
            var parts = new List<string>();
            foreach (PadUse use in Changeable) parts.Add($"{use}={string.Join(",", PathsFor(use))}");
            PlayerPrefs.SetString(Prefix + key, string.Join(";", parts));
            PlayerPrefs.Save();
        }

        void Load(string text)
        {
            foreach (string part in text.Split(';'))
            {
                int at = part.IndexOf('=');
                if (at < 0 || !Enum.TryParse(part.Substring(0, at), out PadUse use) || Array.IndexOf(Changeable, use) < 0) continue;

                // Something that this gamepad doesn't have is left out, for example after an update of the system.
                string[] known = Array.FindAll(part.Substring(at + 1).Split(','), path => controls.Contains(path));
                if (known.Length == 0) continue;
                paths[use] = known;
                IsChanged = true;
            }
        }

        public string Label(PadUse use)
        {
            IReadOnlyList<string> found = PathsFor(use);
            return found.Count == 0 ? "-" : LabelOf(found[0]);
        }

        /// <summary>A control as it is written on a sign. The icons follow the brand of the gamepad.</summary>
        public static string LabelOf(string path)
        {
            switch (path)
            {
                case "buttonSouth": return "[A]";
                case "buttonEast": return "[B]";
                case "buttonWest": return "[X]";
                case "buttonNorth": return "[Y]";
                case "rightTrigger": return "[RT]";
                case "leftTrigger": return "[LT]";
                case "rightShoulder": return "[RB]";
                case "leftShoulder": return "[LB]";
                case "start": return "[menu]";
                case "leftStick/x": return "[stick] left";
                case "rightStick/x": return "[stick] right";
                case "leftStickPress": return "[stick] left, pressed";
                case "rightStickPress": return "[stick] right, pressed";
                case "stick/x": return "[stick]";
                case "select": return "View";
                case "dpad/x": return "Cross";
            }
            if (path.StartsWith("dpad/")) return "Cross " + path.Substring(5);
            string name = path.Replace("Stick/", " stick ").Replace("stick/", "stick ").Replace("button", "Button ");
            return name.Length > 2 ? char.ToUpperInvariant(name[0]) + name.Substring(1) : "Lever " + name.ToUpperInvariant();
        }
    }
}
