using System;

namespace RoomRacer.Online
{
    /// <summary>
    /// How wide the road is for this many cars, and where each car waits before the start. Place counts from 0: first the front
    /// row from left to right, then the row behind it.
    /// </summary>
    public static class StartGrid
    {
        public const int CarsInARow = 4;

        // Metres from one row to the next.
        const float RowGap = 0.5f;

        // Half a car, and the coloured edge of the road (metres).
        const float FromTheEdge = 0.12f;

        /// <summary>Cars side by side need more than one lane (metres). 0 is the usual road.</summary>
        public static float WidthFor(int cars) => cars < 2 ? 0f : cars == 2 ? 0.75f : cars == 3 ? 0.9f : 1.1f;

        /// <summary>Metres behind the start line.</summary>
        public static float Behind(int place) => Room.BehindStart + place / CarsInARow * RowGap;

        /// <summary>Metres to the right of the middle. Half is half the width of the road here.</summary>
        public static float Aside(int place, int cars, float half)
        {
            int row = place / CarsInARow;
            int inRow = Math.Max(1, Math.Min(cars - row * CarsInARow, CarsInARow));
            if (inRow == 1) return 0f;
            float widest = Math.Max(half - FromTheEdge, 0f);
            return widest * (2f * (place % CarsInARow) / (inRow - 1) - 1f);
        }
    }
}
