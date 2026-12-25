using System;
using UnityEngine;

namespace RoomRacer
{
    public enum Speaker { Mira, Echo }

    public enum Goal
    {
        /// <summary>Just drive the laps.</summary>
        Laps,

        /// <summary>Catch every spark before the battery is empty.</summary>
        Sparks,

        /// <summary>Finish the laps before Echo does.</summary>
        Race,

        /// <summary>Every gate gives time. Don't run out of it.</summary>
        Gates,
    }

    /// <summary>One thing somebody says over the radio.</summary>
    [Serializable]
    public sealed class Line
    {
        public string name;
        public Speaker speaker;
        [TextArea] public string text;

        [Tooltip("Without a sound, the text stays long enough to read it.")]
        public AudioClip voice;

        public Line(string name, Speaker speaker, string text)
        {
            this.name = name;
            this.speaker = speaker;
            this.text = text;
        }
    }

    /// <summary>One chapter: what is said, and what the player has to do.</summary>
    [Serializable]
    public sealed class Chapter
    {
        public string title;

        [Tooltip("What to do. {0} is the number of laps, sparks or gates.")]
        public string task;

        public Goal goal;

        [Tooltip("About how far the player drives (metres). The number of laps follows from the length of the road.")]
        public float metres = 30f;

        [Tooltip("Top speed of Echo, compared to the car.")]
        [Range(0f, 1.2f)] public float rivalSpeed;

        [Tooltip("The real room goes dark.")]
        public bool night;

        [Tooltip("After a win, the way home opens at the start line.")]
        public bool portal;

        [Header("Names of the lines")]
        public string[] before = new string[0];
        public string halfway;
        public string[] won = new string[0];
        public string[] lost = new string[0];
    }

    /// <summary>The whole story. Change the words, the order or the goals here, or add chapters of your own.</summary>
    [CreateAssetMenu(fileName = "Story", menuName = "Room Racer/Story")]
    public sealed class Story : ScriptableObject
    {
        public Chapter[] chapters = new Chapter[0];
        public Line[] lines = new Line[0];

        public Line Find(string name)
        {
            foreach (Line line in lines)
                if (line.name == name) return line;
            return null;
        }
    }
}
