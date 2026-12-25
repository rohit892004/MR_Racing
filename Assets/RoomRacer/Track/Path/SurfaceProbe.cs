using UnityEngine;

namespace RoomRacer
{
    /// <summary>Answers questions about the room. The path only talks to this, so tests can use a made-up room.</summary>
    public interface ISurfaceProbe
    {
        /// <summary>Finds the first surface below a spot, starting <paramref name="above"/> metres over it.</summary>
        bool TryGetHeight(Vector3 spot, float above, float below, out float height);

        /// <summary>True when something hangs less than <paramref name="clearance"/> metres over a spot.</summary>
        bool HasCeiling(Vector3 spot, float clearance);

        /// <summary>True when a ball of this size would touch something.</summary>
        bool IsBlocked(Vector3 centre, float radius);
    }

    /// <summary>Looks at the colliders in the scene: the scanned room on Quest, or the boxes in the test room.</summary>
    public sealed class PhysicsSurfaceProbe : ISurfaceProbe
    {
        readonly TrackSettings settings;

        public PhysicsSurfaceProbe(TrackSettings settings) => this.settings = settings;

        public bool TryGetHeight(Vector3 spot, float above, float below, out float height)
        {
            bool found = Physics.Raycast(spot + Vector3.up * above, Vector3.down, out RaycastHit hit,
                above + below, settings.roomLayers, QueryTriggerInteraction.Ignore);
            height = found ? hit.point.y : 0f;
            return found;
        }

        public bool HasCeiling(Vector3 spot, float clearance) =>
            Physics.Raycast(spot, Vector3.up, clearance, settings.roomLayers, QueryTriggerInteraction.Ignore);

        public bool IsBlocked(Vector3 centre, float radius) =>
            Physics.CheckSphere(centre, radius, settings.roomLayers, QueryTriggerInteraction.Ignore);
    }
}
