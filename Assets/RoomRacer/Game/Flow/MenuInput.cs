using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// What the menus need from a device. The Xbox controller, the keyboard and the Quest controllers each have their
    /// own version. To add another device, write one more class like those and put it next to Menu Buttons.
    /// </summary>
    public abstract class MenuInput : MonoBehaviour
    {
        /// <summary>True only on the frame the button goes down. The same goes for the other two.</summary>
        public abstract bool ConfirmPressed { get; }

        public abstract bool BackPressed { get; }

        /// <summary>Opens the menu in the middle of a race.</summary>
        public abstract bool MenuPressed { get; }

        /// <summary>1 is up, -1 is down.</summary>
        public abstract float Stick { get; }

        /// <summary>1 is right, -1 is left. For a line with a value, like a volume.</summary>
        public virtual float StickAside => 0f;

        /// <summary>Where a hand or a controller points. False when it can't point, or nobody holds it.</summary>
        public virtual bool TryGetRay(out Ray ray)
        {
            ray = default;
            return false;
        }

        /// <summary>True only on the frame of a pinch or a pull on the trigger. It chooses what the ray points at.</summary>
        public virtual bool PointPressed => false;
    }
}
