using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>The curve maths. No Unity objects in here, so it is easy to test.</summary>
    static class TrackCurve
    {
        const int MeasureSteps = 32;

        static readonly float[] LengthAt = new float[MeasureSteps + 1];

        /// <summary>
        /// Adds evenly spaced spots from b up to, but not including, c. Seen from above they follow a smooth
        /// curve, and the points before (a) and after (d) decide how it bends. The height changes in a straight line.
        /// </summary>
        public static void AddSpots(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float spacing, List<Vector3> spots)
        {
            Vector2 a2 = FromAbove(a);
            Vector2 b2 = FromAbove(b);
            Vector2 c2 = FromAbove(c);
            Vector2 d2 = FromAbove(d);

            // Equal steps in t are not equal steps along the curve, so measure it first.
            Vector2 last = b2;
            for (int i = 1; i <= MeasureSteps; i++)
            {
                Vector2 next = Evaluate(a2, b2, c2, d2, (float)i / MeasureSteps);
                LengthAt[i] = LengthAt[i - 1] + Vector2.Distance(last, next);
                last = next;
            }

            float length = LengthAt[MeasureSteps];
            int count = Mathf.Max(1, Mathf.RoundToInt(length / spacing));
            int step = 0;
            for (int i = 0; i < count; i++)
            {
                float part = (float)i / count;
                float target = length * part;
                while (step < MeasureSteps - 1 && LengthAt[step + 1] < target) step++;
                float within = Mathf.InverseLerp(LengthAt[step], LengthAt[step + 1], target);
                Vector2 spot = Evaluate(a2, b2, c2, d2, (step + within) / MeasureSteps);
                spots.Add(new Vector3(spot.x, Mathf.Lerp(b.y, c.y, part), spot.y));
            }
        }

        public static Vector2 FromAbove(Vector3 point) => new Vector2(point.x, point.z);

        // Centripetal Catmull-Rom: it passes through every point, and unlike the plain version it never makes a
        // little loop when the points are unevenly spaced.
        static Vector2 Evaluate(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float tb = Knot(a, b);
            float tc = tb + Knot(b, c);
            float td = tc + Knot(c, d);
            float at = Mathf.Lerp(tb, tc, t);

            Vector2 ab = Mix(a, b, 0f, tb, at);
            Vector2 bc = Mix(b, c, tb, tc, at);
            Vector2 cd = Mix(c, d, tc, td, at);
            Vector2 abc = Mix(ab, bc, 0f, tc, at);
            Vector2 bcd = Mix(bc, cd, tb, td, at);
            return Mix(abc, bcd, tb, tc, at);
        }

        static float Knot(Vector2 from, Vector2 to) => Mathf.Max(Mathf.Sqrt(Vector2.Distance(from, to)), 0.001f);

        static Vector2 Mix(Vector2 from, Vector2 to, float tFrom, float tTo, float t) =>
            Vector2.LerpUnclamped(from, to, (t - tFrom) / (tTo - tFrom));
    }
}
