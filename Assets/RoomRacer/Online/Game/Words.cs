namespace RoomRacer.Online
{
    /// <summary>What the signs say about players, rooms and connections.</summary>
    static class Words
    {
        public static string Place(int place)
        {
            switch (place)
            {
                case 1: return "1st";
                case 2: return "2nd";
                case 3: return "3rd";
                default: return place + "th";
            }
        }

        /// <summary>The icon for the way to the server: three bars are good, one is slow.</summary>
        public static string Bars(double ping, bool isConnected = true) => !isConnected ? "[bars0]" : ping < 0.08 ? "[bars3]" : ping < 0.18 ? "[bars2]" : "[bars1]";

        public static string Pad(PadKind pad)
        {
            switch (pad)
            {
                case PadKind.Xbox: return "[pad] Xbox";
                case PadKind.PlayStation: return "[pad] PlayStation";
                case PadKind.Nintendo: return "[pad] Nintendo";
                case PadKind.Other: return "[pad] Gamepad";
                case PadKind.Joystick: return "[stick] Joystick";
                case PadKind.QuestControllers: return "[quest] Quest";
                case PadKind.Keyboard: return "[keys] Keyboard";
                case PadKind.Robot: return "[robot] Robot";
                default: return "[pad] none yet";
            }
        }

        public static string Plan(RoomPlan plan) => $"{plan.metres} m{(plan.hasSparks ? "  [spark]" : "")}{(plan.isNight ? "  [moon]" : "")}{(plan.isPrivate ? "  [lock]" : "")}";

        /// <summary>Why the player is not in the room any more, or never got in: a title and what to do.</summary>
        public static (string title, string text) Why(Refusal problem, bool wasLost, bool wasIn)
        {
            switch (problem)
            {
                case Refusal.OtherVersion: return ("Update needed", "This room uses another version of the game. Everybody needs the newest one.");
                case Refusal.NoSuchRoom: return wasIn ? ("The room is closed", "Everybody has left. Open a new one, or join another.") : ("That room is gone", "It closed a moment ago. Try another one, or open your own.");
                case Refusal.RoomIsFull: return ("The room is full", "Four cars are already there. Try another room, or open your own.");
                case Refusal.ServerIsFull: return ("The server is full", "Too many players right now. Try again in a moment.");
                case Refusal.TooManyTries: return ("Slow down", "Too many codes were wrong. Wait a moment, and then try again.");
                case Refusal.PlayingSomewhereElse: return ("You are already playing", "You went into this room again from somewhere else, so this one stopped.");
                case Refusal.ServerCloses: return ("The server is closing", "It will be back soon. Another server may be open.");
                case Refusal.NoCloud: return ("No way out", "The rooms on the internet can't be reached. Check the internet, or open a room for this Wi-Fi.");
                case Refusal.NotAllowed: return ("That didn't work", "The server did not accept it. Please try again.");
                default:
                    return wasIn
                        ? ("Connection lost", "The Wi-Fi or the internet was gone for too long. Your progress in the story is safe.")
                        : ("No connection", "The server doesn't answer. Is the Wi-Fi on? Then try again.");
            }
        }
    }
}
