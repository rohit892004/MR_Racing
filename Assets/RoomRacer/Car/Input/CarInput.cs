using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// What the car needs from a device. The Xbox controller, the keyboard and the Quest controller each have their
    /// own version; to add another device, write one more class like those and put it next to Car Driver.
    /// </summary>
    public abstract class CarInput : MonoBehaviour
    {
        public abstract CarControls Controls { get; }

        /// <summary>True only on the frame the button goes down.</summary>
        public abstract bool PutBackPressed { get; }
    }
}
