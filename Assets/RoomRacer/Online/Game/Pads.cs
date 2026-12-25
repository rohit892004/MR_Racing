using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>What this player steers with, for the others to see.</summary>
    static class Pads
    {
        public static PadKind Kind
        {
            get
            {
                if (!Pad.IsConnected) return Application.isMobilePlatform ? PadKind.QuestControllers : PadKind.Keyboard;
                switch (Pad.Brand)
                {
                    case PadBrand.Xbox: return PadKind.Xbox;
                    case PadBrand.PlayStation: return PadKind.PlayStation;
                    case PadBrand.Nintendo: return PadKind.Nintendo;
                    default: return PadKind.Other;
                }
            }
        }
    }
}
