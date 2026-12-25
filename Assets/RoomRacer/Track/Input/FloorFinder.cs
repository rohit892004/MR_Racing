using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Works out how high the real floor is from many looks at it. The floor is the lowest flat thing that is seen
    /// often enough: tables are higher, and a wrong measurement now and then is not seen often.
    /// </summary>
    public sealed class FloorFinder
    {
        const int MostLooks = 300;
        const int LeastLooks = 40;

        // Two looks at the same floor can differ this much (metres).
        const float SameFloor = 0.07f;

        // At least this part of all looks has to agree.
        const float Often = 0.12f;

        readonly List<float> looks = new List<float>();
        readonly List<float> sorted = new List<float>();
        int oldest;

        public void Add(float height)
        {
            if (looks.Count < MostLooks)
            {
                looks.Add(height);
                return;
            }
            looks[oldest] = height;
            oldest = (oldest + 1) % MostLooks;
        }

        public void Forget()
        {
            looks.Clear();
            oldest = 0;
        }

        /// <summary>False as long as there are too few looks to be sure.</summary>
        public bool TryGetHeight(out float height)
        {
            height = 0f;
            if (looks.Count < LeastLooks) return false;
            sorted.Clear();
            sorted.AddRange(looks);
            sorted.Sort();

            int enough = Mathf.Max(LeastLooks / 2, Mathf.CeilToInt(sorted.Count * Often));
            int most = 0;
            float lowest = float.PositiveInfinity;
            for (int first = 0, end = 0; first < sorted.Count; first++)
            {
                // The first group that is big enough is the floor. The one with the most looks right above its
                // start gives the best height.
                if (sorted[first] > lowest + SameFloor) break;
                while (end < sorted.Count && sorted[end] - sorted[first] <= SameFloor) end++;
                int agree = end - first;
                if (agree < enough || agree <= most) continue;
                if (most == 0) lowest = sorted[first];
                most = agree;
                height = sorted[first + agree / 2];
            }
            return most > 0;
        }
    }
}
