using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Menus with the Quest controllers and with bare hands. Point at a line and pull the trigger or pinch. Without pointing,
    /// A or the right trigger chooses, B goes back, the right stick moves, and the left menu button pauses. While a road is
    /// drawn, the trigger is for that.
    /// </summary>
    [DefaultExecutionOrder(-55)]
    [AddComponentMenu("Room Racer/Quest Menu Input")]
    public sealed class QuestMenuInput : MenuInput
    {
        const OVRInput.Controller Right = OVRInput.Controller.RTouch;
        const OVRInput.Controller Left = OVRInput.Controller.LTouch;

        // With a gamepad in the hands, fingers look like pointing. They count for this long after a real pinch (seconds).
        const float HandsCountFor = 8f;

        TrackBuilder builder;
        HoldInput hold;
        OVRCameraRig rig;
        OVRPlugin.HandState hand;
        Ray ray;
        bool isPointing;
        bool pinched;
        bool wasPinching;
        float handsCountUntil;

        void Start()
        {
            builder = FindAnyObjectByType<TrackBuilder>();
            hold = FindAnyObjectByType<HoldInput>();
            rig = FindAnyObjectByType<OVRCameraRig>();
        }

        public override bool ConfirmPressed => OVRInput.GetDown(OVRInput.RawButton.A, Right) || TriggerPressed;
        public override bool BackPressed => OVRInput.GetDown(OVRInput.RawButton.B, Right);
        public override bool MenuPressed => OVRInput.GetDown(OVRInput.RawButton.Start, Left) || OVRInput.GetDown(OVRInput.RawButton.Start, OVRInput.Controller.LHand);
        public override float Stick => OVRInput.Get(OVRInput.RawAxis2D.RThumbstick, Right).y;
        public override float StickAside => OVRInput.Get(OVRInput.RawAxis2D.RThumbstick, Right).x;
        public override bool PointPressed => TriggerPressed || pinched;

        bool TriggerIsFree => (builder == null || builder.IsLocked) && (hold == null || !hold.NeedsConfirmButton);
        bool TriggerPressed => TriggerIsFree && OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger, Right);

        public override bool TryGetRay(out Ray to)
        {
            to = ray;
            return isPointing;
        }

        void Update()
        {
            isPointing = pinched = false;
            if (rig == null || !TriggerIsFree) return;
            if (OVRInput.IsControllerConnected(Right))
            {
                ray = new Ray(rig.rightControllerAnchor.position, rig.rightControllerAnchor.forward);
                isPointing = true;
                return;
            }
            bool isPinching = PointWith(OVRPlugin.Hand.HandRight) || PointWith(OVRPlugin.Hand.HandLeft);
            if (Pad.IsInUse) handsCountUntil = 0f;
            bool isNew = isPinching && !wasPinching;
            wasPinching = isPinching;
            if (isNew) handsCountUntil = Time.unscaledTime + HandsCountFor;
            isPointing &= !Pad.IsConnected || Time.unscaledTime < handsCountUntil;
            pinched = isNew && isPointing;
        }

        // The headset knows where a hand points, from the shoulder over the knuckles. True while it pinches.
        bool PointWith(OVRPlugin.Hand which)
        {
            if (isPointing || !OVRPlugin.GetHandState(OVRPlugin.Step.Render, which, ref hand) || (hand.Status & OVRPlugin.HandStatus.InputStateValid) == 0) return false;
            OVRPose pose = hand.PointerPose.ToOVRPose();
            ray = new Ray(rig.trackingSpace.TransformPoint(pose.position), rig.trackingSpace.rotation * pose.orientation * Vector3.forward);
            isPointing = true;
            return (hand.Pinches & OVRPlugin.HandFingerPinch.Index) != 0;
        }
    }
}
