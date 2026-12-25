using UnityEngine;

namespace RoomRacer
{
    /// <summary>What the player wants the car to do right now.</summary>
    public struct CarControls
    {
        /// <summary>0 to 1.</summary>
        public float gas;

        /// <summary>0 to 1. Once the car stands still, this drives it backwards.</summary>
        public float brake;

        /// <summary>-1 is left, 1 is right.</summary>
        public float steer;

        public bool boost;
        public bool handbrake;

        /// <summary>For two devices at once: the stronger of each.</summary>
        public static CarControls Combine(CarControls a, CarControls b) => new CarControls
        {
            gas = Mathf.Max(a.gas, b.gas),
            brake = Mathf.Max(a.brake, b.brake),
            steer = Mathf.Abs(a.steer) > Mathf.Abs(b.steer) ? a.steer : b.steer,
            boost = a.boost || b.boost,
            handbrake = a.handbrake || b.handbrake,
        };
    }
}
