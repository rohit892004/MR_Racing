using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// What the player drives with. The game finds it by itself: any gamepad, a joystick or a wheel, the Quest controllers, or
    /// a keyboard. All of them work at the same time, and nobody has to choose. The one that was used last counts for the
    /// signs, so they always show the buttons that the player has in the hands.
    /// </summary>
    public static class InHands
    {
        static readonly List<CarInput> there = new List<CarInput>();
        static readonly List<CarInput> usedBefore = new List<CarInput>();
        static CarInput now;

        /// <summary>Null while nothing is there to drive with.</summary>
        public static CarInput Now => now != null ? now : null;

        /// <summary>Everything that is switched on.</summary>
        public static IReadOnlyList<CarInput> There => there;

        public static InputKind Kind => Now == null ? InputKind.None : now.Kind;

        /// <summary>Whose buttons the signs show.</summary>
        public static PadBrand Brand => Now == null ? PadBrand.None : now.Brand;

        /// <summary>Car Driver calls this once each frame, with everything that could drive the car.</summary>
        public static void Look(List<CarInput> inputs)
        {
            there.Clear();
            foreach (CarInput input in inputs)
                if (input.isActiveAndEnabled && input.Kind != InputKind.None && input.IsThere) there.Add(input);

            // Whoever is in use stays, also when another one is touched for a moment.
            if (Now != null && there.Contains(now) && now.IsUsed)
            {
                Remember(now);
                return;
            }
            foreach (CarInput input in there)
            {
                if (!input.IsUsed) continue;
                now = input;
                Remember(input);
                return;
            }
            if (Now != null && there.Contains(now)) return;

            // The last one is gone. Back to the one before it, or to the first that is there.
            now = null;
            for (int i = usedBefore.Count - 1; i >= 0 && now == null; i--)
                if (there.Contains(usedBefore[i])) now = usedBefore[i];
            if (now == null && there.Count > 0) now = there[0];
        }

        static void Remember(CarInput input)
        {
            if (usedBefore.Count > 0 && usedBefore[usedBefore.Count - 1] == input) return;
            usedBefore.Remove(input);
            usedBefore.Add(input);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget()
        {
            there.Clear();
            usedBefore.Clear();
            now = null;
        }
    }
}
