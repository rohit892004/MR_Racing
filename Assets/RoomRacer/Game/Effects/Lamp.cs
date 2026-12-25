using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// A light that shines on the road and on the real room. Room Light passes the lamps on to the shaders. It is not
    /// a Unity light, so it costs very little on a headset.
    /// </summary>
    [AddComponentMenu("Room Racer/Lamp")]
    public sealed class Lamp : MonoBehaviour
    {
        public static readonly List<Lamp> All = new List<Lamp>();

        public Color color = Color.white;

        [Tooltip("How far it shines (metres).")]
        public float range = 1f;

        [Tooltip("Half of the angle it shines in (degrees). 180 shines all around.")]
        public float angle = 180f;

        [Tooltip("How bright it is.")]
        public float brightness = 1f;

        [Tooltip("How much of the darkness it takes away. The real room shows up in its light.")]
        public float clears = 0.5f;

        /// <summary>For flickering and fading. 1 is normal.</summary>
        public float Strength { get; set; } = 1f;

        public static Lamp Add(GameObject to, string name, Color color, float range, float brightness, float clears)
        {
            var thing = new GameObject(name);
            thing.transform.SetParent(to.transform, false);
            var lamp = thing.AddComponent<Lamp>();
            lamp.color = color;
            lamp.range = range;
            lamp.brightness = brightness;
            lamp.clears = clears;
            return lamp;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
    }
}
