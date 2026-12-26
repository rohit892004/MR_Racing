namespace RoomRacer.Online
{
    /// <summary>What this player steers with, for the others to see.</summary>
    static class Pads
    {
        public static PadKind Kind
        {
            get
            {
                switch (InHands.Kind)
                {
                    case InputKind.None: return PadKind.None;
                    case InputKind.QuestControllers: return PadKind.QuestControllers;
                    case InputKind.Keyboard: return PadKind.Keyboard;
                    case InputKind.Joystick: return PadKind.Joystick;
                }
                switch (InHands.Brand)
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
