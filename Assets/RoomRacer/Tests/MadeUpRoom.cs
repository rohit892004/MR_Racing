using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>A flat floor with a 1 m long ramp from z = 1 to z = 2, then a box. Can have a wall too.</summary>
    sealed class MadeUpRoom : ISurfaceProbe
    {
        public float boxHeight = 0.5f;
        public float wallAtZ = float.PositiveInfinity;

        public float HeightAt(float z) => Mathf.Clamp01(z - 1f) * boxHeight;

        public bool TryGetHeight(Vector3 spot, float above, float below, out float height)
        {
            height = HeightAt(spot.z);
            return height <= spot.y + above && height >= spot.y - below;
        }

        public bool HasCeiling(Vector3 spot, float clearance) => false;

        public bool IsBlocked(Vector3 centre, float radius) => Mathf.Abs(centre.z - wallAtZ) < radius;
    }
}
