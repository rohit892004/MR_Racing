using UnityEngine;

namespace RoomRacer
{
    /// <summary>Every number that decides how the car drives, in one asset. You can change it while playing.</summary>
    [CreateAssetMenu(fileName = "CarSettings", menuName = "Room Racer/Car Settings")]
    public sealed class CarSettings : ScriptableObject
    {
        [Header("Speed (metres per second)")]
        [Range(0.5f, 6f)] public float topSpeed = 2f;
        [Range(0.5f, 8f)] public float boostSpeed = 3.5f;
        [Range(0.2f, 3f)] public float reverseSpeed = 0.8f;

        [Header("Engine and brakes (metres per second, every second)")]
        [Tooltip("A 45 degree ramp pulls the car back with 7, so it needs more than that to climb one.")]
        [Range(2f, 20f)] public float push = 10f;
        [Range(2f, 20f)] public float brakes = 11f;

        [Tooltip("How fast the car slows down when you let go of the gas.")]
        [Range(0f, 10f)] public float rollingDrag = 2.5f;

        [Header("Steering")]
        [Tooltip("Degrees at low speed. The faster the car goes, the less it steers, so it doesn't spin.")]
        [Range(10f, 45f)] public float steerAngle = 32f;

        [Tooltip("Degrees per second.")]
        [Range(60f, 720f)] public float steerSpeed = 260f;

        [Header("Tyres")]
        [Tooltip("At 1 the tyres hold as much as the car weighs. More corners faster, less slides sooner.")]
        [Range(0.3f, 3f)] public float grip = 1.4f;

        [Tooltip("How much of that the back wheels keep while the handbrake is on.")]
        [Range(0.05f, 1f)] public float handbrakeGrip = 0.4f;

        [Header("Suspension")]
        [Tooltip("Bounces per second. Lower is softer.")]
        [Range(3f, 10f)] public float springs = 6f;

        [Tooltip("1 stops a bounce right away. Close to 0 the car keeps bouncing.")]
        [Range(0.1f, 1.2f)] public float dampers = 0.6f;

        [Tooltip("How far a wheel can move up into the body (metres).")]
        [Range(0.002f, 0.05f)] public float travel = 0.01f;

        [Header("In the air")]
        [Tooltip("How strongly the car turns level, so it lands on its wheels. 0 leaves it alone.")]
        [Range(0f, 1f)] public float levelInAir = 0.5f;

        /// <summary>How far the springs give under the weight of the car (metres).</summary>
        public float Sag => Physics.gravity.magnitude / SpringForce;

        /// <summary>Push of a spring for each metre, for each kilogram it carries.</summary>
        public float SpringForce
        {
            get
            {
                float turns = springs * 2f * Mathf.PI;
                return turns * turns;
            }
        }

        /// <summary>Push of a damper for each metre per second, for each kilogram it carries.</summary>
        public float DamperForce => 2f * dampers * springs * 2f * Mathf.PI;
    }
}
