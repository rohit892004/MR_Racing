using UnityEngine;

namespace RoomRacer
{
    /// <summary>Drives the car with the arrow keys. Space boosts, Right Shift is the handbrake, R puts the car back.</summary>
    [AddComponentMenu("Room Racer/Keyboard Car Input")]
    public sealed class KeyboardCarInput : CarInput
    {
        public override bool PutBackPressed => DesktopControls.PutBackPressed;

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
