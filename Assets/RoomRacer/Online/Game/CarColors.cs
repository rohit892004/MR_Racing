using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>One colour for every seat. They stay apart for people who see red and green alike, too.</summary>
    public static class CarColors
    {
        static readonly Color[] colors =
        {
            new Color(1.00f, 0.52f, 0.10f), // orange
            new Color(0.20f, 0.72f, 1.00f), // sky blue
            new Color(1.00f, 0.86f, 0.16f), // yellow
            new Color(0.86f, 0.36f, 0.92f), // purple
            new Color(0.20f, 0.88f, 0.56f), // green
            new Color(1.00f, 0.32f, 0.36f), // red
            new Color(0.95f, 0.96f, 1.00f), // white
            new Color(0.38f, 0.44f, 1.00f), // blue
        };

        public static Color Of(int seat) => colors[((seat % colors.Length) + colors.Length) % colors.Length];
    }
}
