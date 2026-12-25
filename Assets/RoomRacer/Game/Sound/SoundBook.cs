using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>The short sounds of the game.</summary>
    public enum Sound
    {
        Press, Move, Point, Undo, Denied, Road,
        Count, Go, Gate, Spark, Lap, Win, Lose, LowBattery,
        Boost, Land, Bump, PutBack,
        Zap, PortalOpen, PortalClose, LightsOut, Flash,
        RadioOn, RadioOff,
        Take, Fly, Grow,
    }

    public enum Tune { None, Calm, Race, Dark, Final }

    /// <summary>Every sound of the game, in one asset. Swap a clip here and the whole game uses it.</summary>
    [CreateAssetMenu(fileName = "SoundBook", menuName = "Room Racer/Sound Book")]
    public sealed class SoundBook : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public Sound sound;

            [Tooltip("With more than one, a different one plays each time.")]
            public AudioClip[] clips = new AudioClip[0];

            [Range(0f, 1f)] public float volume = 0.7f;
        }

        [Header("Volume")]
        [Range(0f, 1f)] public float sounds = 1f;
        [Range(0f, 1f)] public float music = 0.7f;
        [Range(0f, 1f)] public float car = 1f;

        [Header("Music")]
        public AudioClip calm;
        public AudioClip race;
        public AudioClip dark;
        public AudioClip final;

        [Header("The car. These play all the time and get louder and higher")]
        public AudioClip motor;
        public AudioClip whine;
        public AudioClip roll;
        public AudioClip skid;
        public AudioClip jet;
        public AudioClip portalHum;

        public Entry[] entries = new Entry[0];

        public AudioClip Find(Tune tune)
        {
            switch (tune)
            {
                case Tune.Calm: return calm;
                case Tune.Race: return race;
                case Tune.Dark: return dark;
                case Tune.Final: return final;
                default: return null;
            }
        }
    }
}
