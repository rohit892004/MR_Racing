using System;
using System.Collections;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Right Quest controller: a pull of the trigger places a ball, holding it pulls the road along or drags a ball. B undoes, and
    /// holding B for a second clears the track. The left controller does the same with Y while the right one is away.
    /// Only compiled when the Meta XR Core SDK is in the project.
    /// </summary>
    [AddComponentMenu("Room Racer/Quest Track Input")]
    public sealed class QuestTrackInput : TrackInput
    {
        const float HoldToClear = 1f;

        // Once pulled, the trigger holds until the finger is nearly off it. On the way around the room nobody presses evenly.
        const float LetGo = 0.25f;

        [Tooltip("Where the ray of the right hand starts. Leave empty to use the right controller of the camera rig in the scene.")]
        [SerializeField] Transform aim;

        OVRCameraRig rig;
        float undoHeldFor;
        bool clearNow;
        Coroutine buzz;

        // Quest Pads only looks at the controllers, never at hands. Fingers around an Xbox controller can look like a pinch, and
        // Meta's kit reports that as a button.
        static QuestPad Hand => QuestPads.IsLeftAlone ? QuestPads.Left : QuestPads.Right;
        static OVRInput.Controller Buzzer => QuestPads.IsLeftAlone ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        static bool WentDown(Func<QuestPad, bool> button) => QuestPads.IsLeftAlone ? QuestPads.LeftWentDown(button) : QuestPads.RightWentDown(button);

        public override bool PlacePressed => WentDown(pad => pad.TriggerPressed);
        public override bool PlaceHeld => Hand.trigger > LetGo;
        public override bool UndoPressed => WentDown(pad => pad.upper);
        public override bool ClearPressed => clearNow;
        public override string Pointer => QuestPads.Left.isThere && QuestPads.Right.isThere ? "the right Quest controller" : "the Quest controller";

        void Start()
        {
#if ROOMRACER_MRUK
            live = gameObject.AddComponent<LiveRoom>();
#endif
            rig = FindAnyObjectByType<OVRCameraRig>();
            if (aim == null && rig != null) aim = rig.rightControllerAnchor;
        }

        void Update()
        {
            float heldBefore = undoHeldFor;
            undoHeldFor = Hand.upper ? undoHeldFor + Time.deltaTime : 0f;
            clearNow = heldBefore < HoldToClear && undoHeldFor >= HoldToClear;
        }

        void OnDisable()
        {
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        }

        public override bool TryGetRay(out Ray ray)
        {
            Transform from = QuestPads.IsLeftAlone && rig != null ? rig.leftControllerAnchor : aim;
            bool pointing = from != null && Hand.isThere;
            ray = pointing ? new Ray(from.position, from.forward) : default;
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
            OVRInput.Controller hand = Buzzer;
            OVRInput.SetControllerVibration(1f, strength, hand);
            yield return new WaitForSeconds(seconds);
            OVRInput.SetControllerVibration(0f, 0f, hand);
        }
    }
}
