using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Plays the voices. Signs read from here what is being said, to show it as text.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Radio")]
    public sealed class Radio : MonoBehaviour
    {
        const float SecondsPerLetter = 0.06f;
        const float PauseAfterLine = 0.35f;

        // Mira doesn't comment on everything. At least this long between two remarks (seconds).
        const float QuietBetweenRemarks = 5f;

        [SerializeField] Story story;
        [Range(0f, 1f)] [SerializeField] float volume = 1f;

        readonly HashSet<string> missing = new HashSet<string>();
        readonly float[] samples = new float[128];
        AudioSource voice;
        float lineStart;
        float lineLength;
        float nextRemark;
        bool isRemark;

        public Story Story => story;

        /// <summary>What is being said right now, or null.</summary>
        public Line Current { get; private set; }

        /// <summary>How much of the line has been said, 0 to 1.</summary>
        public float Progress => Current == null ? 1f : Mathf.Clamp01((Time.time - lineStart) / Mathf.Max(lineLength, 0.1f));

        /// <summary>How loud the voice is at this moment, 0 to 1.</summary>
        public float Loudness { get; private set; }

        void Awake()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.priority = 0;
        }

        void Update()
        {
            if (Current != null && isRemark && Time.time > lineStart + lineLength + PauseAfterLine) Stop();

            float sum = 0f;
            if (voice.isPlaying)
            {
                voice.GetOutputData(samples, 0);
                foreach (float sample in samples) sum += sample * sample;
            }
            Loudness = Mathf.Lerp(Loudness, Mathf.Clamp01(Mathf.Sqrt(sum / samples.Length) * 5f), 1f - Mathf.Exp(-25f * Time.deltaTime));
        }

        /// <summary>Says lines one after another and waits until they are over. A press on a button skips to the next.</summary>
        public IEnumerator Say(MenuButtons buttons, params string[] names)
        {
            foreach (string name in names)
            {
                if (!Begin(name, false)) continue;

                // The button that brought us here doesn't count.
                yield return null;
                while (Time.time < lineStart + lineLength + PauseAfterLine)
                {
                    if (buttons != null && (buttons.Confirm || buttons.Back))
                    {
                        Sounds.Play(Sound.Move);
                        break;
                    }
                    yield return null;
                }
            }
            Stop();
        }

        /// <summary>A short remark while the game goes on. Nothing happens when somebody is already talking.</summary>
        public void Remark(string name, bool important = false)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (Current != null && !(important && isRemark)) return;
            if (Time.time < nextRemark && !important) return;
            if (Begin(name, true)) nextRemark = Time.time + lineLength + QuietBetweenRemarks;
        }

        public void Stop()
        {
            if (Current != null) Sounds.Play(Sound.RadioOff);
            Current = null;
            voice.Stop();
        }

        bool Begin(string name, bool remark)
        {
            Line line = story.Find(name);
            if (line == null)
            {
                if (missing.Add(name)) Debug.LogWarning($"The story has no line with the name \"{name}\".", story);
                return false;
            }
            Current = line;
            isRemark = remark;
            lineStart = Time.time;
            lineLength = line.voice != null ? line.voice.length : line.text.Length * SecondsPerLetter + 0.8f;
            Sounds.Play(Sound.RadioOn);
            voice.Stop();
            voice.clip = line.voice;
            voice.volume = volume * Volumes.Voices;
            if (line.voice != null) voice.PlayDelayed(0.08f);
            return true;
        }
    }
}
