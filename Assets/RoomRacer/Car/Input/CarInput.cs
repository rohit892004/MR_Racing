using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    public enum InputKind { None, Gamepad, Joystick, QuestControllers, Keyboard }

    /// <summary>
    /// What the car needs from a device. Gamepads and joysticks, the keyboard and the Quest controllers each have their
    /// own version; to add another device, write one more class like those and put it next to Car Driver. In Hands finds
    /// out by itself which one the player uses.
    /// </summary>
    public abstract class CarInput : MonoBehaviour
    {
        public abstract CarControls Controls { get; }

        /// <summary>True only on the frame the button goes down.</summary>
        public abstract bool PutBackPressed { get; }

        /// <summary>None for something that no player holds, like the robot.</summary>
        public virtual InputKind Kind => InputKind.None;

        /// <summary>It is switched on and ready.</summary>
        public virtual bool IsThere => false;

        /// <summary>Its name for a sign, like Xbox Wireless Controller.</summary>
        public virtual string Name => "";

        /// <summary>Whose buttons it has, so that the signs show the right ones.</summary>
        public virtual PadBrand Brand => PadBrand.None;

        /// <summary>The player moves something on it at this moment, or has just switched it on.</summary>
        public virtual bool IsUsed => false;

        /// <summary>The player drives with the one hand that also draws the road. Only one of the two works at a time.</summary>
        public virtual bool HasNoHandToDraw => false;

        /// <summary>How to write a use on a sign, like [RT] or Trigger.</summary>
        public virtual string Label(PadUse use) => "-";

        /// <summary>How far a use is pushed: 0 to 1, and -1 to 1 for steering.</summary>
        public virtual float Read(PadUse use)
        {
            CarControls all = Controls;
            switch (use)
            {
                case PadUse.Steer: return all.steer;
                case PadUse.Gas: return all.gas;
                case PadUse.Brake: return all.brake;
                case PadUse.Boost: return all.boost ? 1f : 0f;
                case PadUse.Handbrake: return all.handbrake ? 1f : 0f;
                default: return 0f;
            }
        }

        /// <summary>Everything it knows that is switched on, for a list. The one that counts comes first.</summary>
        public virtual void ListAll(List<(InputKind kind, string name)> all)
        {
            if (IsThere) all.Add((Kind, Name));
        }
    }
}
