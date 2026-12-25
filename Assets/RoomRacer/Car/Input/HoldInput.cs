using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// What it takes to pick the car up with a device. The Quest's hands and controllers have a version, and so has the
    /// mouse in the test room. To add another device, write one more class like those: it calls Take and LetGo on Car
    /// In Hand, and moves the car in between.
    /// </summary>
    public abstract class HoldInput : MonoBehaviour
    {
        /// <summary>One line that tells the player how to take the car.</summary>
        public abstract string HowTo { get; }

        /// <summary>True while the button that confirms things in a menu is needed to take the car.</summary>
        public virtual bool NeedsConfirmButton => false;
    }
}
