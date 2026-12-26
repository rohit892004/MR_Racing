using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>What a player does with one Quest controller at this moment.</summary>
    public struct QuestPad
    {
        /// <summary>It is awake, and in a hand.</summary>
        public bool isThere;
        public float trigger;
        public float grip;
        public Vector2 stick;
        public bool stickPressed;

        /// <summary>A on the right one, X on the left one.</summary>
        public bool lower;

        /// <summary>B on the right one, Y on the left one.</summary>
        public bool upper;

        /// <summary>Only the left one has this button.</summary>
        public bool menu;

        public bool TriggerPressed => trigger > 0.5f;
        public bool IsUsed => isThere && (trigger > 0.15f || grip > 0.15f || stick.magnitude > 0.3f || stickPressed || lower || upper || menu);
    }

    /// <summary>Reads both Quest controllers, once in each frame. For a test, others can take their place.</summary>
    public static class QuestPads
    {
        static int frame = -1;
        static bool wasHere = true;
        static QuestPad left, leftBefore, right, rightBefore;

        /// <summary>Gives the left controller for true, and the right one for false.</summary>
        public static Func<bool, QuestPad> Source { get; set; } = Read;

        public static QuestPad Left
        {
            get
            {
                Refresh();
                return left;
            }
        }

        public static QuestPad Right
        {
            get
            {
                Refresh();
                return right;
            }
        }

        /// <summary>The other one lies somewhere else, or sleeps.</summary>
        public static bool IsLeftAlone => Left.isThere && !Right.isThere;
        public static bool IsRightAlone => Right.isThere && !Left.isThere;

        /// <summary>True only in the frame in which this button of the left controller goes down.</summary>
        public static bool LeftWentDown(Func<QuestPad, bool> button) => button(Left) && !button(leftBefore);
        public static bool RightWentDown(Func<QuestPad, bool> button) => button(Right) && !button(rightBefore);

        /// <summary>Reads the real ones again, after a test.</summary>
        public static void UseReal() => Source = Read;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            Source = Read;
            left = leftBefore = right = rightBefore = default;
            frame = -1;
            wasHere = true;
        }

        static void Refresh()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            leftBefore = left;
            rightBefore = right;
            bool isHere = Attention.IsHere;
            left = isHere ? Source(true) : default;
            right = isHere ? Source(false) : default;

            // The press that closes Meta's menu is still down when the player is back. It isn't for the game.
            if (isHere && !wasHere)
            {
                leftBefore = left;
                rightBefore = right;
            }
            wasHere = isHere;
        }

        static QuestPad Read(bool isLeft)
        {
            const OVRInput.Controller Left = OVRInput.Controller.LTouch;
            const OVRInput.Controller Right = OVRInput.Controller.RTouch;
            if (!OVRInput.IsControllerConnected(isLeft ? Left : Right)) return default;
            if (isLeft)
                return new QuestPad
                {
                    isThere = true, trigger = OVRInput.Get(OVRInput.RawAxis1D.LIndexTrigger, Left), grip = OVRInput.Get(OVRInput.RawAxis1D.LHandTrigger, Left),
                    stick = OVRInput.Get(OVRInput.RawAxis2D.LThumbstick, Left), stickPressed = OVRInput.Get(OVRInput.RawButton.LThumbstick, Left),
                    lower = OVRInput.Get(OVRInput.RawButton.X, Left), upper = OVRInput.Get(OVRInput.RawButton.Y, Left), menu = OVRInput.Get(OVRInput.RawButton.Start, Left),
                };
            return new QuestPad
            {
                isThere = true, trigger = OVRInput.Get(OVRInput.RawAxis1D.RIndexTrigger, Right), grip = OVRInput.Get(OVRInput.RawAxis1D.RHandTrigger, Right),
                stick = OVRInput.Get(OVRInput.RawAxis2D.RThumbstick, Right), stickPressed = OVRInput.Get(OVRInput.RawButton.RThumbstick, Right),
                lower = OVRInput.Get(OVRInput.RawButton.A, Right), upper = OVRInput.Get(OVRInput.RawButton.B, Right),
            };
        }
    }
}
