using UnityEngine;

namespace RoomRacer
{
    /// <summary>How wide the player wants the road. It stays on the headset, because every room is another size.</summary>
    public static class RoadSize
    {
        const string Saved = "RoomRacer.road.size";

        static readonly (string name, float times)[] Sizes = { ("normal", 1f), ("wide", 1.35f), ("very wide", 1.7f) };

        static int At
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(Saved, 0), 0, Sizes.Length - 1);
            set
            {
                PlayerPrefs.SetInt(Saved, value);
                PlayerPrefs.Save();
            }
        }

        public static string Name => Sizes[At].name;

        public static void Next(int step) => At = (At + step + Sizes.Length) % Sizes.Length;

        /// <summary>Usual is the width for one car, or for several side by side (metres).</summary>
        public static float For(float usual) => usual * Sizes[At].times;
    }
}
