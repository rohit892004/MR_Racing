using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Drives with the left Quest controller, for when there is no Xbox controller around. Trigger goes, grip brakes
    /// and reverses, the stick steers, Y boosts, X puts the car back. The right controller keeps drawing.
    /// </summary>
    [AddComponentMenu("Room Racer/Quest Car Input")]
    public sealed class QuestCarInput : CarInput
    {
        const OVRInput.Controller Hand = OVRInput.Controller.LTouch;

        public override bool PutBackPressed => OVRInput.GetDown(OVRInput.RawButton.X, Hand);

        public override CarControls Controls => new CarControls
        {
            gas = OVRInput.Get(OVRInput.RawAxis1D.LIndexTrigger, Hand),
            brake = OVRInput.Get(OVRInput.RawAxis1D.LHandTrigger, Hand),
            steer = OVRInput.Get(OVRInput.RawAxis2D.LThumbstick, Hand).x,
            boost = OVRInput.Get(OVRInput.RawButton.Y, Hand),
        };
    }
}
