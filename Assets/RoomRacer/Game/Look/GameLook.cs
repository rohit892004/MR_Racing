using UnityEngine;

namespace RoomRacer
{
    /// <summary>Every colour and material of the game, in one asset. Change a colour here and it changes everywhere.</summary>
    [CreateAssetMenu(fileName = "GameLook", menuName = "Room Racer/Game Look")]
    public sealed class GameLook : ScriptableObject
    {
        [Header("Colours")]
        [Tooltip("Good things: sparks, gates, the player.")]
        public Color good = new Color(0.18f, 0.90f, 0.84f);

        [Tooltip("Speed: boost, buttons, the edges of the road.")]
        public Color warm = new Color(1f, 0.52f, 0.10f);

        [Tooltip("Text and headlights.")]
        public Color light = new Color(1f, 0.93f, 0.78f);

        [Tooltip("Echo.")]
        public Color rival = new Color(0.80f, 0.28f, 1f);

        public Color danger = new Color(1f, 0.23f, 0.19f);
        public Color portal = new Color(0.25f, 0.62f, 1f);
        public Color panel = new Color(0.035f, 0.05f, 0.14f, 0.9f);
        public Color panelLight = new Color(0.13f, 0.17f, 0.38f, 0.9f);

        [Tooltip("What a dark room looks like. Alpha is how dark it gets.")]
        public Color night = new Color(0.012f, 0.02f, 0.07f, 0.8f);

        [Header("Materials")]
        public Material glow;
        public Material star;
        public Material beam;
        public Material smoke;
        public Material neon;
        public Material hologram;
        public Material portalDisc;
        public Material skidMark;
        public SignFont letters;

        /// <summary>Unity converts the colours of materials by itself, but not those that are stored in a mesh.</summary>
        public static Color ForMesh(Color color) => QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
    }
}
