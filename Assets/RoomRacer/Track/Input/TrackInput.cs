using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// What the track builder needs from a device. The mouse and the Quest controller each have their own version;
    /// to add another device, write one more class like those.
    /// </summary>
    public abstract class TrackInput : MonoBehaviour
    {
        /// <summary>Where the player points. False when they aren't pointing at all.</summary>
        public abstract bool TryGetRay(out Ray ray);

        /// <summary>
        /// Finds the spot the player points at. This one looks for colliders: the scanned room, or the boxes in the
        /// test room. A device that can see the real room can do better.
        /// </summary>
        public virtual bool TryHitRoom(Ray ray, float range, LayerMask layers, out Vector3 spot, out Vector3 up)
        {
            bool found = Physics.Raycast(ray, out RaycastHit hit, range, layers, QueryTriggerInteraction.Ignore);
            spot = hit.point;
            up = hit.normal;
            return found;
        }

        /// <summary>How far there is nothing real in the way (metres), for things that float in front of the player.</summary>
        public virtual float SeeAlong(Ray ray, float range, LayerMask layers)
        {
            const float Wide = 0.12f;
            return Physics.SphereCast(ray, Wide, out RaycastHit hit, range, layers, QueryTriggerInteraction.Ignore) ? hit.distance : range;
        }

        /// <summary>True only on the frame the button goes down.</summary>
        public abstract bool PlacePressed { get; }

        public abstract bool PlaceHeld { get; }

        public abstract bool UndoPressed { get; }

        public abstract bool ClearPressed { get; }

        /// <summary>What the player points with, for a sign.</summary>
        public virtual string Pointer => "it";

        /// <summary>Whether to draw the line from the device to the surface.</summary>
        public virtual bool ShowsRay => true;

        /// <summary>Called after each press: did it do something?</summary>
        public virtual void Feedback(bool accepted) { }
    }
}
