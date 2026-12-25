using UnityEngine;

namespace RoomRacer
{
    /// <summary>What the player has done so far. It stays on the headset when the game is closed.</summary>
    public static class Progress
    {
        const string Prefix = "RoomRacer.";

        /// <summary>The first time, the game starts with Mira's arrival.</summary>
        public static bool HasMetMira
        {
            get => PlayerPrefs.GetInt(Prefix + "met", 0) == 1;
            set => Save("met", value ? 1 : 0);
        }

        /// <summary>How many chapters are open. The first one always is.</summary>
        public static int OpenChapters
        {
            get => Mathf.Max(1, PlayerPrefs.GetInt(Prefix + "open", 1));
            set => Save("open", value);
        }

        public static bool HasFinished
        {
            get => PlayerPrefs.GetInt(Prefix + "finished", 0) == 1;
            set => Save("finished", value ? 1 : 0);
        }

        public static bool WantsHelp
        {
            get => PlayerPrefs.GetInt(Prefix + "help", 1) == 1;
            set => Save("help", value ? 1 : 0);
        }

        public static int Stars(int chapter) => PlayerPrefs.GetInt(Prefix + "stars" + chapter, 0);

        public static void SetStars(int chapter, int stars)
        {
            if (stars > Stars(chapter)) Save("stars" + chapter, stars);
        }

        /// <summary>Best lap on one road, in seconds. 0 when there is none yet.</summary>
        public static float BestLap(string road) => PlayerPrefs.GetFloat(Prefix + "lap." + road, 0f);

        public static void SetBestLap(string road, float seconds)
        {
            PlayerPrefs.SetFloat(Prefix + "lap." + road, seconds);
            PlayerPrefs.Save();
        }

        public static string Road(string room) => PlayerPrefs.GetString(Prefix + "road." + room, "");

        public static void SetRoad(string room, string road)
        {
            PlayerPrefs.SetString(Prefix + "road." + room, road);
            PlayerPrefs.Save();
        }

        /// <summary>Starts the story from the beginning. Best laps and roads stay.</summary>
        public static void ForgetStory()
        {
            foreach (string name in new[] { "met", "open", "finished" }) PlayerPrefs.DeleteKey(Prefix + name);
            for (int i = 0; i < 20; i++) PlayerPrefs.DeleteKey(Prefix + "stars" + i);
            PlayerPrefs.Save();
        }

        static void Save(string name, int value)
        {
            PlayerPrefs.SetInt(Prefix + name, value);
            PlayerPrefs.Save();
        }
    }
}
