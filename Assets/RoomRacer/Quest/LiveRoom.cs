#if ROOMRACER_MRUK
using System.Collections;
using Meta.XR;
using UnityEngine;
using UnityEngine.Android;

namespace RoomRacer
{
    /// <summary>
    /// Finds real surfaces as they are right now, with the headset's depth sensors: a table that isn't in the room
    /// scan, or a box that was moved after it. Quest 3 and 3S only, and only where the player is looking.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Live Room")]
    public sealed class LiveRoom : MonoBehaviour
    {
        // The sensors also see the hand that holds the controller (metres).
        const float Nearest = 0.2f;

        // Now and then the sensors lose a surface for a moment. The last one counts for this long (seconds).
        const float RememberFor = 0.3f;

        // Starting the sensors can fail while the headset shows a permission window, and Meta's kit doesn't try
        // again by itself (seconds).
        const float RestartAfter = 3f;

        EnvironmentRaycastManager sensors;
        Plane lastSurface;
        float lastSeen = float.NegativeInfinity;
        float readyAt;

        IEnumerator Start()
        {
            // Meta's plugin only knows what this headset can do once it is running.
            while (!OVRManager.OVRManagerinitialized) yield return null;
            while (!Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission)) yield return null;
            if (!EnvironmentRaycastManager.IsSupported) yield break;

            readyAt = Time.time;
            sensors = gameObject.AddComponent<EnvironmentRaycastManager>();
        }

        /// <summary>One look along a ray. False when the sensors don't see it, or can't tell how it is tilted.</summary>
        public bool TrySee(Ray ray, float range, out Vector3 spot, out Vector3 up)
        {
            bool sees = Look(ray, range, out EnvironmentRaycastHit hit) && hit.normalConfidence > 0.5f;
            spot = hit.point;
            up = hit.normal;
            return sees;
        }

        /// <summary>For pointing: like TrySee, but it doesn't mind when the surface is gone for a moment.</summary>
        public bool TryHit(Ray ray, float range, out Vector3 spot, out Vector3 up)
        {
            spot = up = Vector3.zero;
            if (sensors == null) return false;

            if (Look(ray, range, out EnvironmentRaycastHit hit) && Vector3.Distance(ray.origin, hit.point) > Nearest)
            {
                spot = hit.point;

                // Where the angle isn't clear, it is an arm, a leg or the edge of something. Nothing can stand there.
                up = hit.normalConfidence > 0f ? hit.normal : NoGround(ray);
                lastSurface = new Plane(up, spot);
                lastSeen = Time.time;
                return true;
            }

            if (Time.time - lastSeen > RememberFor) return false;
            if (!lastSurface.Raycast(ray, out float distance) || distance > range) return false;
            spot = ray.GetPoint(distance);
            up = lastSurface.normal;
            return true;
        }

        static Vector3 NoGround(Ray ray)
        {
            Vector3 back = Vector3.ProjectOnPlane(-ray.direction, Vector3.up);
            return back.sqrMagnitude > 0.0001f ? back.normalized : Vector3.forward;
        }

        bool Look(Ray ray, float range, out EnvironmentRaycastHit hit)
        {
            hit = default;
            if (sensors == null) return false;
            bool hits = sensors.Raycast(ray, out hit, range);
            RestartWhenStuck(hit.status == EnvironmentRaycastHitStatus.NotReady);
            return hits;
        }

        void RestartWhenStuck(bool notReady)
        {
            if (!notReady) readyAt = Time.time;
            if (Time.time - readyAt < RestartAfter) return;
            readyAt = Time.time;
            sensors.enabled = false;
            sensors.enabled = true;
        }
    }
}
#endif
