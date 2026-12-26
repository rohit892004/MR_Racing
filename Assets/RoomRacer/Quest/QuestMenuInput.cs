using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Menus with the Quest controllers and with bare hands. Point at a line and pull the trigger or pinch. Without pointing,
    /// A or the right trigger chooses, B goes back, the right stick moves, and the left menu button pauses. While a road is
    /// drawn, the trigger is for that. One controller is enough: the left one alone does the same with X and Y, and with the
    /// right one alone, holding B pauses while the car stands still.
    /// </summary>
    [DefaultExecutionOrder(-55)]
    [AddComponentMenu("Room Racer/Quest Menu Input")]
    public sealed class QuestMenuInput : MenuInput
    {
        // With a gamepad in the hands, fingers look like pointing. They count for this long after a real pinch (seconds).
        const float HandsCountFor = 8f;

        // B is the handbrake too, so it only pauses when it is held this long (seconds), and not on the way (m/s).
        const float HoldForMenu = 0.7f;
        const float StandsStill = 0.25f;

        TrackBuilder builder;
        HoldInput hold;
        OVRCameraRig rig;
        Car car;
        OVRPlugin.HandState hand;
        Ray ray;
        bool isPointing;
        bool pinched;
        bool wasPinching;
        float handsCountUntil;
        float holdsBackSince = float.PositiveInfinity;
        bool heldBack;

        void Start()
        {
            builder = FindAnyObjectByType<TrackBuilder>();
            hold = FindAnyObjectByType<HoldInput>();
            rig = FindAnyObjectByType<OVRCameraRig>();
            car = FindAnyObjectByType<Car>();
            gameObject.AddComponent<HeadsetAttention>();
        }

        // The left one only does this while the right one is away.
        static bool WentDown(Func<QuestPad, bool> button) => QuestPads.IsLeftAlone ? QuestPads.LeftWentDown(button) : QuestPads.RightWentDown(button);
        static QuestPad Hand => QuestPads.IsLeftAlone ? QuestPads.Left : QuestPads.Right;

        public override bool ConfirmPressed => WentDown(pad => pad.lower) || TriggerPressed;
        public override bool BackPressed => WentDown(pad => pad.upper);
        public override bool MenuPressed => heldBack || QuestPads.LeftWentDown(pad => pad.menu) || OVRInput.GetDown(OVRInput.RawButton.Start, OVRInput.Controller.LHand);
        public override float Stick => Hand.stick.y;
        public override float StickAside => Hand.stick.x;
        public override bool PointPressed => TriggerPressed || pinched;

        bool TriggerIsFree => (builder == null || builder.IsLocked) && (hold == null || !hold.NeedsConfirmButton);
        bool TriggerPressed => TriggerIsFree && WentDown(pad => pad.TriggerPressed);

        public override bool TryGetRay(out Ray to)
        {
            to = ray;
            return isPointing;
        }

        void Update()
        {
            heldBack = HoldsBack();
            isPointing = pinched = false;
            if (!Attention.IsHere)
            {
                // The pinch that closes Meta's menu isn't for the game.
                wasPinching = true;
                return;
            }
            if (rig == null || !TriggerIsFree) return;
            if (Hand.isThere)
            {
                Transform anchor = QuestPads.IsLeftAlone ? rig.leftControllerAnchor : rig.rightControllerAnchor;
                ray = new Ray(anchor.position, anchor.forward);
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

        // True once, when B was held long enough. A press that closed the pause menu doesn't open it again.
        bool HoldsBack()
        {
            bool stands = car == null || Mathf.Abs(car.Speed) < StandsStill;
            if (!stands || !QuestPads.IsRightAlone || !QuestPads.Right.upper) holdsBackSince = float.PositiveInfinity;
            else if (QuestPads.RightWentDown(pad => pad.upper) && Time.timeScale > 0f) holdsBackSince = Time.unscaledTime;
            if (Time.unscaledTime < holdsBackSince + HoldForMenu) return false;
            holdsBackSince = float.PositiveInfinity;
            return true;
        }

        // The headset knows where a hand points, from the shoulder over the knuckles. True while it pinches.
        bool PointWith(OVRPlugin.Hand which)
        {
            if (isPointing || !OVRPlugin.GetHandState(OVRPlugin.Step.Render, which, ref hand) || (hand.Status & OVRPlugin.HandStatus.InputStateValid) == 0) return false;

            // Whoever looks into the palm and pinches wants Meta's menu.
            if ((hand.Status & OVRPlugin.HandStatus.SystemGestureInProgress) != 0) return false;
            OVRPose pose = hand.PointerPose.ToOVRPose();
            ray = new Ray(rig.trackingSpace.TransformPoint(pose.position), rig.trackingSpace.rotation * pose.orientation * Vector3.forward);
            isPointing = true;
            return (hand.Pinches & OVRPlugin.HandFingerPinch.Index) != 0;
        }
    }
}
