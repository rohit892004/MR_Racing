using UnityEngine;

namespace RoomRacer
{
    /// <summary>Lets you draw a track with the mouse in the Unity Editor, without a headset.</summary>
    [RequireComponent(typeof(Camera))]
    [AddComponentMenu("Room Racer/Mouse Track Input")]
    public sealed class MouseTrackInput : TrackInput
    {
        Camera eye;

        public override bool PlacePressed => DesktopControls.PlacePressed;
        public override bool PlaceHeld => DesktopControls.PlaceHeld;
        public override bool UndoPressed => DesktopControls.UndoPressed;
        public override bool ClearPressed => DesktopControls.ClearPressed;
        public override bool ShowsRay => false;
        public override string Pointer => "the mouse";

        void Awake() => eye = GetComponent<Camera>();

        public override bool TryGetRay(out Ray ray)
        {
            ray = eye.ScreenPointToRay(DesktopControls.PointerPosition);
            return !DesktopControls.LookHeld;
        }
    }
}
