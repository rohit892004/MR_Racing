using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>A place on the road that the car has to pass.</summary>
    public readonly struct Gate
    {
        /// <summary>Metres from the start of the road.</summary>
        public readonly float place;
        public readonly Vector3 position;
        public readonly Vector3 forward;
        public readonly Vector3 up;
        /// <summary>From the middle to the edge of the road (metres).</summary>
        public readonly float half;

        public Gate(TrackSample road)
        {
            place = road.distance;
            position = road.position;
            forward = road.forward;
            up = road.up;
            half = road.half;
        }
    }

    /// <summary>
    /// The gates on a closed road. Gate 0 is the start and finish. Passing all of them in order is a lap, so a short
    /// cut over the floor doesn't count.
    /// </summary>
    public sealed class Course
    {
        const float Spacing = 1.5f;
        const int Fewest = 3;
        const int Most = 14;

        // A car that slides through next to the road, or jumps through, still counts (metres).
        const float Beside = 0.4f;
        const float Above = 0.45f;

        readonly List<Gate> gates = new List<Gate>();

        public IReadOnlyList<Gate> Gates => gates;
        public float Length { get; private set; }

        /// <summary>Gate 0 stands this many metres from the start of the road.</summary>
        public void LayOut(TrackPath path, float first = 0f)
        {
            gates.Clear();
            Length = path.Length;
            if (!path.IsClosed) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(Length / Spacing), Fewest, Most);
            for (int i = 0; i < count; i++) gates.Add(new Gate(path.Evaluate(first + Length * i / count)));
        }

        /// <summary>Did something that moved from one spot to the other go through this gate, in the right direction?</summary>
        public bool Passes(int index, Vector3 from, Vector3 to)
        {
            Gate gate = gates[index];
            float before = Vector3.Dot(from - gate.position, gate.forward);
            float after = Vector3.Dot(to - gate.position, gate.forward);
            if (before > 0f || after <= 0f) return false;

            Vector3 crossing = Vector3.Lerp(from, to, before / (before - after)) - gate.position;
            float height = Vector3.Dot(crossing, gate.up);
            return Mathf.Abs(height) < Above && (crossing - gate.up * height).magnitude < Mathf.Max(Beside, gate.half + 0.15f);
        }

        /// <summary>How many laps come closest to this many metres.</summary>
        public int LapsFor(float metres, int fewest = 2) => Mathf.Clamp(Mathf.RoundToInt(metres / Mathf.Max(Length, 0.1f)), fewest, 12);
    }
}
