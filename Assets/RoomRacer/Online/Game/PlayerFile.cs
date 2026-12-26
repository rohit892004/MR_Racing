using System;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// What this headset remembers for playing together. The secret proves that a player who comes back is the same one. It is
    /// made up by the headset, belongs to nothing else, and is never sent.
    /// </summary>
    static class PlayerFile
    {
        const string Prefix = "RoomRacer.online.";

        /// <summary>Forgets who this was. The next time there is a new secret and a new name, and the game asks again.</summary>
        public static void StartOver()
        {
            foreach (string one in new[] { "key", "name", "agreed" }) PlayerPrefs.DeleteKey(Prefix + one);
            PlayerPrefs.Save();
        }

        public static PlayerKey Key
        {
            get
            {
                try
                {
                    return new PlayerKey(Convert.FromBase64String(PlayerPrefs.GetString(Prefix + "key", "")));
                }
                catch (Exception)
                {
                    // The first time, or the text is broken.
                    byte[] secret = PlayerKey.NewSecret();
                    PlayerPrefs.SetString(Prefix + "key", Convert.ToBase64String(secret));
                    PlayerPrefs.Save();
                    return new PlayerKey(secret);
                }
            }
        }

        public static PlayerName Name
        {
            get
            {
                if (!PlayerPrefs.HasKey(Prefix + "name")) Name = PlayerName.Random(new System.Random());
                return PlayerName.FromNumber(PlayerPrefs.GetInt(Prefix + "name"));
            }
            set
            {
                PlayerPrefs.SetInt(Prefix + "name", value.Number);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The player knows what goes out of the headset, and said yes.</summary>
        public static bool HasAgreed
        {
            get => PlayerPrefs.GetInt(Prefix + "agreed", 0) != 0;
            set
            {
                PlayerPrefs.SetInt(Prefix + "agreed", value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The player opens rooms for the whole internet, and not only for the own Wi-Fi.</summary>
        public static bool IsForAll
        {
            get => PlayerPrefs.GetInt(Prefix + "forall", 1) != 0;
            set
            {
                PlayerPrefs.SetInt(Prefix + "forall", value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The race this player opened last.</summary>
        public static RoomPlan Plan
        {
            get
            {
                RoomPlan usual = RoomPlan.Usual;
                int flags = PlayerPrefs.GetInt(Prefix + "plan", usual.hasSparks ? 1 : 0);
                return new RoomPlan
                {
                    metres = (ushort)PlayerPrefs.GetInt(Prefix + "metres", usual.metres), hasSparks = (flags & 1) != 0, isNight = (flags & 2) != 0, isPrivate = (flags & 4) != 0,
                }.Checked();
            }
            set
            {
                PlayerPrefs.SetInt(Prefix + "metres", value.metres);
                PlayerPrefs.SetInt(Prefix + "plan", (value.hasSparks ? 1 : 0) | (value.isNight ? 2 : 0) | (value.isPrivate ? 4 : 0));
                PlayerPrefs.Save();
            }
        }
    }
}
