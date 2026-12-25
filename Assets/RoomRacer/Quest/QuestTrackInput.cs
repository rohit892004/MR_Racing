using System.Collections;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Right Quest controller: trigger places or drags a point, B undoes, holding B for a second clears the track.
    /// Only compiled when the Meta XR Core SDK is in the project.
    /// </summary>
    [AddComponentMenu("Room Racer/Quest Track Input")]
    public sealed class QuestTrackInput : TrackInput
    {
        const OVRInput.Controller Hand = OVRInput.Controller.RTouch;
        const float HoldToClear = 1f;

        [Tooltip("Where the ray starts. Leave empty to use the right controller of the camera rig in the scene.")]
        [SerializeField] Transform aim;

        float undoHeldFor;
        bool clearNow;
        Coroutine buzz;

        // Asking for this controller by name leaves out hand tracking. Fingers around an Xbox controller can look like
        // a pinch, and Meta's kit reports that as a button.
        public override bool PlacePressed => OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger, Hand);
        public override bool PlaceHeld => OVRInput.Get(OVRInput.RawButton.RIndexTrigger, Hand);
        public override bool UndoPressed => OVRInput.GetDown(OVRInput.RawButton.B, Hand);
        public override bool ClearPressed => clearNow;

        void Start()
        {
#if ROOMRACER_MRUK
            live = gameObject.AddComponent<LiveRoom>();
#endif
            if (aim != null) return;
            OVRCameraRig rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig != null) aim = rig.rightControllerAnchor;
        }

        void Update()
        {
            float heldBefore = undoHeldFor;
            undoHeldFor = OVRInput.Get(OVRInput.RawButton.B, Hand) ? undoHeldFor + Time.deltaTime : 0f;
            clearNow = heldBefore < HoldToClear && undoHeldFor >= HoldToClear;
        }

        void OnDisable() => OVRInput.SetControllerVibration(0f, 0f, Hand);

        public override bool TryGetRay(out Ray ray)
        {
            bool pointing = aim != null && OVRInput.IsControllerConnected(Hand);
            ray = pointing ? new Ray(aim.position, aim.forward) : default;
            return pointing;
        }

#if ROOMRACER_MRUK
        // The live view is a few centimetres off, mostly too low. Only past these heights over or under the scan
        // is it a different surface (metres).
        const float HigherThanScan = 0.05f;
        const float LowerThanScan = 0.15f;

        LiveRoom live;

        public override bool TryHitRoom(Ray ray, float range, LayerMask layers, out Vector3 spot, out Vector3 up)
        {
            bool scanned = base.TryHitRoom(ray, range, layers, out spot, out up);
            if (live == null || !live.TryHit(ray, range, out Vector3 seen, out Vector3 seenUp)) return scanned;

            // Where both find the same surface, the scan is steadier. But it is bumpy, and the sensors know better how flat a table is.
            float height = Vector3.Dot(seen - spot, up);
            if (scanned && height < HigherThanScan && height > -LowerThanScan)
            {
                if (seenUp.y > up.y) up = seenUp;
                return true;
            }

            spot = seen;
            up = seenUp;
            return true;
        }

        public override float SeeAlong(Ray ray, float range, LayerMask layers)
        {
            float far = base.SeeAlong(ray, range, layers);
            return live != null && live.TrySee(ray, far, out Vector3 spot, out _) ? Vector3.Distance(ray.origin, spot) : far;
        }
#endif

        public override void Feedback(bool accepted)
        {
            if (buzz != null) StopCoroutine(buzz);
            buzz = StartCoroutine(Buzz(accepted ? 0.4f : 1f, accepted ? 0.04f : 0.15f));
        }

        static IEnumerator Buzz(float strength, float seconds)
        {
            OVRInput.SetControllerVibration(1f, strength, Hand);
            yield return new WaitForSeconds(seconds);
            OVRInput.SetControllerVibration(0f, 0f, Hand);
        }
    }
}
