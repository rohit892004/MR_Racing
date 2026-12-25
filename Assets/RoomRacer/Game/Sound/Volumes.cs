using UnityEngine;

namespace RoomRacer
{
    /// <summary>How loud the player wants to hear things, 0 to 1. It stays on the headset.</summary>
    public static class Volumes
    {
        const int Steps = 5;

        static float music = -1f;
        static float sounds = -1f;
        static float voices = -1f;

        public static float Music
        {
            get => Read("volume.music", ref music);
            set => Write("volume.music", ref music, value);
        }

        /// <summary>The car, the gates, the buttons and everything else that is short.</summary>
        public static float Effects
        {
            get => Read("volume.sounds", ref sounds);
            set => Write("volume.sounds", ref sounds, value);
        }

        public static float Voices
        {
            get => Read("volume.voices", ref voices);
            set => Write("volume.voices", ref voices, value);
        }

        /// <summary>The next louder step, and after the loudest one silence.</summary>
        public static float Next(float volume, int step = 1)
        {
            int now = Mathf.RoundToInt(volume * Steps) + step;
            return (float)(now > Steps ? 0 : now < 0 ? Steps : now) / Steps;
        }

        /// <summary>For a menu, like 60%.</summary>
        public static string Show(float volume) => volume <= 0f ? "off" : $"{Mathf.RoundToInt(volume * 100f)}%";

        static float Read(string name, ref float value)
        {
            if (value < 0f) value = Mathf.Clamp01(PlayerPrefs.GetFloat("RoomRacer." + name, 1f));
            return value;
        }

        static void Write(string name, ref float value, float to)
        {
            value = Mathf.Clamp01(to);
            PlayerPrefs.SetFloat("RoomRacer." + name, value);
            PlayerPrefs.Save();
        }
    }
}
