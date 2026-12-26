using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Drives with the Quest controllers. Each hand can do it alone: trigger goes, grip brakes and reverses, the stick steers.
    /// A or Y boosts, B is the handbrake, X puts the car back on the road, and so does pressing the right stick. While the road
    /// can still be changed, the right controller draws, and only the left one drives.
    /// </summary>
    [AddComponentMenu("Room Racer/Quest Car Input")]
    public sealed class QuestCarInput : CarInput
    {
        TrackBuilder builder;
        HoldInput hold;

        void Start()
        {
            builder = FindAnyObjectByType<TrackBuilder>();
            hold = FindAnyObjectByType<HoldInput>();
        }

        static bool HasLeft => QuestPads.Left.isThere;
        static bool HasRight => QuestPads.Right.isThere;

        // The right one also draws the road, and takes the car.
        bool RightDrives => HasRight && (builder == null || builder.IsLocked) && (hold == null || !hold.NeedsConfirmButton);

        public override InputKind Kind => InputKind.QuestControllers;
        public override bool IsThere => HasLeft || HasRight;
        public override bool HasNoHandToDraw => QuestPads.IsRightAlone;
        public override string Name => HasLeft == HasRight ? "Quest controllers" : HasLeft ? "Left Quest controller" : "Right Quest controller";
        public override PadBrand Brand => QuestPads.IsLeftAlone ? PadBrand.LeftQuest : PadBrand.None;
        public override bool IsUsed => QuestPads.Left.IsUsed || QuestPads.Right.IsUsed;
        public override bool PutBackPressed => QuestPads.LeftWentDown(pad => pad.lower) || RightDrives && QuestPads.RightWentDown(pad => pad.stickPressed);

        public override CarControls Controls
        {
            get
            {
                QuestPad left = QuestPads.Left;
                var controls = new CarControls { gas = left.trigger, brake = left.grip, steer = left.stick.x, boost = left.upper };
                if (!RightDrives) return controls;
                QuestPad right = QuestPads.Right;
                controls.gas = Mathf.Max(left.trigger, right.trigger);
                controls.brake = Mathf.Max(left.grip, right.grip);
                controls.steer = Mathf.Abs(right.stick.x) > Mathf.Abs(left.stick.x) ? right.stick.x : left.stick.x;
                controls.boost |= right.lower;
                controls.handbrake = right.upper;
                return controls;
            }
        }

        public override float Read(PadUse use)
        {
            QuestPad left = QuestPads.Left;
            QuestPad right = QuestPads.Right;
            switch (use)
            {
                case PadUse.PutBack: return left.lower || right.stickPressed ? 1f : 0f;
                case PadUse.Choose: return (HasRight ? right.lower : left.lower) ? 1f : 0f;
                case PadUse.Back: return (HasRight ? right.upper : left.upper) ? 1f : 0f;
                case PadUse.Menu: return left.menu ? 1f : 0f;
                default: return base.Read(use);
            }
        }

        public override string Label(PadUse use)
        {
            switch (use)
            {
                case PadUse.Steer: return "[stick]";
                case PadUse.Gas: return "Trigger";
                case PadUse.Brake: return "Grip";
                case PadUse.Boost: return !RightDrives ? "[Y]" : HasLeft ? "[A] or [Y]" : "[A]";
                case PadUse.Handbrake: return RightDrives ? "[B]" : "-";
                case PadUse.PutBack: return HasLeft ? "[X]" : "Press [stick]";
                case PadUse.Choose: return HasRight ? "[A]" : "[X]";
                case PadUse.Back: return HasRight ? "[B]" : "[Y]";
                case PadUse.Menu: return HasLeft ? "[menu]" : "Hold [B]";
                default: return "-";
            }
        }
    }
}
