using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Whether the player is with the game at this moment. Not while Meta's menu lies over it, and not while the headset is off the
    /// head. Then buttons and hands are for something else, and a car that drives on would drive without its driver. The
    /// device sets this, see Headset Attention.
    /// </summary>
    public static class Attention
    {
        public static bool IsHere { get; set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => IsHere = true;
    }
}
