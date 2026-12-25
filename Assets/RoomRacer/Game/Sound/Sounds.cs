using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Plays short sounds from anywhere: Sounds.Play(Sound.Gate). With a place in the room, the sound comes from there.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Sounds")]
    public sealed class Sounds : MonoBehaviour
    {
        const int Players = 14;

        // After the player has put the headset on (seconds).
        const float OpenAgainAfter = 1f;

        static Sounds current;

        [SerializeField] SoundBook sounds;

        readonly Dictionary<Sound, SoundBook.Entry> entries = new Dictionary<Sound, SoundBook.Entry>();
        AudioSource[] players;
        int next;
        bool startedAsleep;

        /// <summary>Plays a sound in both ears.</summary>
        public static void Play(Sound sound, float pitch = 1f, float volume = 1f)
        {
            if (current != null) current.Play(sound, null, pitch, volume);
        }

        /// <summary>Plays a sound somewhere in the room.</summary>
        public static void PlayAt(Sound sound, Vector3 spot, float pitch = 1f, float volume = 1f)
        {
            if (current != null) current.Play(sound, spot, pitch, volume);
        }

        /// <summary>Makes a source that sounds like it stands in the room.</summary>
        public static AudioSource AddSource(GameObject to, AudioClip loop)
        {
            var source = to.AddComponent<AudioSource>();
            source.playOnAwake = false;
            PutInRoom(source, true);
            source.clip = loop;
            source.loop = true;
            source.volume = 0f;
            return source;
        }

        static void PutInRoom(AudioSource source, bool inRoom)
        {
            source.spatialBlend = inRoom ? 1f : 0f;
            source.spatialize = inRoom && !string.IsNullOrEmpty(AudioSettings.GetSpatializerPluginName());
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1.2f;
            source.maxDistance = 15f;
            source.dopplerLevel = 0f;
        }

        void Awake()
        {
            current = this;
            foreach (SoundBook.Entry entry in sounds.entries) entries[entry.sound] = entry;

            players = new AudioSource[Players];
            for (int i = 0; i < Players; i++)
            {
                var holder = new GameObject("Sound Player");
                holder.transform.SetParent(transform, false);
                players[i] = holder.AddComponent<AudioSource>();
                players[i].playOnAwake = false;
            }
        }

        // With Build And Run, the game often starts while nobody wears the headset. The headset then mutes it, and it
        // stays silent also when it is worn. Opening the sound output again repairs that.
        void OnApplicationPause(bool paused)
        {
            if (paused && Time.timeSinceLevelLoad < 1f) startedAsleep = true;
            if (!paused && startedAsleep) Invoke(nameof(OpenAgain), OpenAgainAfter);
        }

        void OpenAgain() => AudioSettings.Reset(AudioSettings.GetConfiguration());

        void Play(Sound sound, Vector3? spot, float pitch, float volume)
        {
            if (!entries.TryGetValue(sound, out SoundBook.Entry entry) || entry.clips.Length == 0) return;
            AudioClip clip = entry.clips[Random.Range(0, entry.clips.Length)];
            if (clip == null) return;

            AudioSource player = NextPlayer();
            player.transform.position = spot ?? transform.position;
            PutInRoom(player, spot.HasValue);

            // Menu sounds also play while the game is paused.
            player.ignoreListenerPause = !spot.HasValue;
            player.clip = clip;
            player.pitch = pitch;
            player.volume = entry.volume * volume * sounds.sounds * Volumes.Effects;
            player.Play();
        }

        // A free one, or else the one that has been playing the longest.
        AudioSource NextPlayer()
        {
            for (int i = 0; i < Players; i++)
            {
                next = (next + 1) % Players;
                if (!players[next].isPlaying) return players[next];
            }
            next = (next + 1) % Players;
            return players[next];
        }
    }
}
