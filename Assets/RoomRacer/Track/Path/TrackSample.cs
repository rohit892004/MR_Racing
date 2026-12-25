using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Reasons a car can't drive a stretch of track.</summary>
    [Flags]
    public enum TrackIssue
    {
        None = 0,
        TooSteep = 1,
        TurnTooTight = 2,
        NotEnoughHeadroom = 4,
        SomethingInTheWay = 8,
    }

    /// <summary>One slice of the road.</summary>
    public struct TrackSample
    {
        public Vector3 position;
        public Vector3 forward;
        public Vector3 right;
        public Vector3 up;

        /// <summary>Metres from the start of the track.</summary>
        public float distance;

        /// <summary>How sharply the road turns: 1 / radius in metres. Positive turns right, 0 is straight.</summary>
        public float bend;

        /// <summary>From the middle to the edge of the road (metres).</summary>
        public float half;

        /// <summary>Index of the point this slice comes after.</summary>
        public int segment;

        /// <summary>1 where the road joins another part of itself, fading to 0 next to that.</summary>
        public float joint;

        public TrackIssue issues;
    }
}
