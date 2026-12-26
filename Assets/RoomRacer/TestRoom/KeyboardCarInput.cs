using UnityEngine;

namespace RoomRacer
{
    /// <summary>Drives the car with the arrow keys. Space boosts, Right Shift is the handbrake, R puts the car back.</summary>
    [AddComponentMenu("Room Racer/Keyboard Car Input")]
    public sealed class KeyboardCarInput : CarInput
    {
        public override bool PutBackPressed => DesktopControls.PutBackPressed;
        public override InputKind Kind => InputKind.Keyboard;
        public override bool IsThere => DesktopControls.HasKeyboard;
        public override string Name => "Keyboard";
        public override bool IsUsed => DesktopControls.Arrows != Vector2.zero || DesktopControls.BoostHeld || DesktopControls.HandbrakeHeld || DesktopControls.PutBackPressed;

        public override string Label(PadUse use)
        {
            switch (use)
            {
                case PadUse.Steer: return "Left and right";
                case PadUse.Gas: return "Up";
                case PadUse.Brake: return "Down";
                case PadUse.Boost: return "Space";
                case PadUse.Handbrake: return "Right Shift";
                case PadUse.PutBack: return "R";
                case PadUse.Choose: return "Enter";
                case PadUse.Back: return "Esc";
                case PadUse.Menu: return "Tab";
                default: return "-";
            }
        }

        public override CarControls Controls
        {
            get
            {
                Vector2 arrows = DesktopControls.Arrows;
                return new CarControls
                {
                    gas = Mathf.Max(arrows.y, 0f),
                    brake = Mathf.Max(-arrows.y, 0f),
                    steer = arrows.x,
                    boost = DesktopControls.BoostHeld,
                    handbrake = DesktopControls.HandbrakeHeld,
                };
            }
        }
    }
}
