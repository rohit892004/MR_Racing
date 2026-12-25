using UnityEngine;

namespace RoomRacer
{
    /// <summary>Menus with the keyboard: Enter chooses, Escape goes back, Tab pauses, the arrow keys move.</summary>
    [AddComponentMenu("Room Racer/Keyboard Menu Input")]
    public sealed class KeyboardMenuInput : MenuInput
    {
        public override bool ConfirmPressed => DesktopControls.ConfirmPressed;
        public override bool BackPressed => DesktopControls.BackPressed;
        public override bool MenuPressed => DesktopControls.MenuPressed;
        public override float Stick => DesktopControls.Arrows.y;
    }
}
