using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Every number that shapes a track, in one asset. Change it while the game runs and the track updates.
    /// Colours and arrows are on the Track material instead.
    /// </summary>
    [CreateAssetMenu(fileName = "TrackSettings", menuName = "Room Racer/Track Settings")]
    public sealed class TrackSettings : ScriptableObject
    {
        [Header("Shape (metres)")]
        [Range(0.2f, 1f)] public float width = 0.45f;

        [Tooltip("Distance between samples along the track. Smaller is smoother and costs more.")]
        [Range(0.02f, 0.2f)] public float sampleStep = 0.05f;

        [Tooltip("How far the track sits above the real surface, so the two don't flicker.")]
        [Range(0f, 0.05f)] public float lift = 0.015f;

        [Tooltip("How softly the track bends where a ramp starts and ends. More also floats it higher there.")]
        [Range(0f, 0.3f)] public float rampRounding = 0.1f;

        [Tooltip("The road starts to climb so early that no ramp is steeper than this (degrees).")]
        [Range(5f, 60f)] public float easySlope = 32f;

        [Tooltip("Keep the track on top of the room between points. Turn off for a track that only touches its points.")]
        public bool followRoom = true;

        [Header("Placing points (metres)")]
        [Range(0.05f, 1f)] public float minPointGap = 0.25f;

        [Tooltip("Point this close to the first ball and the loop closes. The width of the track always counts as close.")]
        [Range(0.05f, 1f)] public float closeDistance = 0.45f;

        [Range(1f, 20f)] public float pointerRange = 8f;

        [Tooltip("Surfaces steeper than this (degrees) count as walls, so you can't place a point on them.")]
        [Range(10f, 89f)] public float steepestSurface = 42f;

        [Header("Limits: the track turns red past these")]
        [Tooltip("Degrees.")]
        [Range(5f, 80f)] public float maxSlope = 45f;

        [Tooltip("Smallest bend the car can take, measured along the middle of the track (metres).")]
        [Range(0.1f, 2f)] public float minTurnRadius = 0.35f;

        [Tooltip("Free height the car needs under a bridge or a table (metres).")]
        [Range(0.21f, 1f)] public float minHeadroom = 0.25f;

        [Header("Room")]
        [Tooltip("Layers the pointer can hit. Leave the Track layer out, or the ray stops on the track itself.")]
        public LayerMask roomLayers = ~(1 << 2);

        /// <summary>Raised when a value changes in the Inspector.</summary>
        public event Action Changed;

        void OnValidate() => Changed?.Invoke();
    }
}
