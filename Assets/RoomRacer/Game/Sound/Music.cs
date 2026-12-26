using UnityEngine;

namespace RoomRacer
{
    /// <summary>Background music. Tunes fade into each other, and get quieter while somebody talks.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Radio))]
    [AddComponentMenu("Room Racer/Music")]
    public sealed class Music : MonoBehaviour
    {
        const float FadeTime = 1.4f;
        const float WhileTalking = 0.45f;

        [SerializeField] SoundBook sounds;

        Radio radio;
        AudioSource[] players;
        int playing;
        float room = 1f;

        public Tune Current { get; private set; }

        void Awake()
        {
            radio = GetComponent<Radio>();
            players = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                players[i] = gameObject.AddComponent<AudioSource>();
                players[i].playOnAwake = false;
                players[i].loop = true;
                players[i].spatialBlend = 0f;
                players[i].volume = 0f;
                players[i].priority = 10;
                players[i].ignoreListenerPause = true;
            }
        }

        public void Play(Tune tune)
        {
            if (tune == Current) return;
            Current = tune;
            playing = 1 - playing;
            players[playing].clip = sounds.Find(tune);
            players[playing].volume = 0f;
            players[playing].pitch = 1f;
            if (players[playing].clip != null) players[playing].Play();
        }

        /// <summary>A little faster and higher, for the last lap.</summary>
        public void Hurry(bool hurry) => players[playing].pitch = hurry ? 1.045f : 1f;

        void Update()
        {
            float time = Time.unscaledDeltaTime;
            float wanted = !Attention.IsHere ? 0f : Time.timeScale == 0f ? 0.35f : radio.Current != null ? WhileTalking : 1f;
            room = Mathf.MoveTowards(room, wanted, time * 2f);
            for (int i = 0; i < 2; i++)
            {
                float volume = i == playing ? sounds.music * room * Volumes.Music : 0f;
                players[i].volume = Mathf.MoveTowards(players[i].volume, volume, time / FadeTime);
                if (i != playing && players[i].volume <= 0f && players[i].isPlaying) players[i].Stop();
            }

            // All sound stops when the output is opened again.
            if (players[playing].clip != null && !players[playing].isPlaying) players[playing].Play();
        }
    }
}
