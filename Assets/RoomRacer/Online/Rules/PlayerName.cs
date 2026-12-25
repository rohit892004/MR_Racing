using System;

namespace RoomRacer.Online
{
    /// <summary>
    /// A player's name is two words from these lists. So nobody has to type in a headset, nobody gives away their real
    /// name, and nobody can write something nasty.
    /// </summary>
    public readonly struct PlayerName : IEquatable<PlayerName>
    {
        public static readonly string[] First =
        {
            "Turbo", "Tiny", "Lucky", "Rocket", "Sunny", "Sneaky", "Mighty", "Cosmic", "Funky", "Brave", "Speedy", "Sleepy",
            "Crazy", "Golden", "Silent", "Dizzy", "Happy", "Clever", "Wild", "Neon", "Super", "Jolly", "Magic", "Rusty",
        };

        public static readonly string[] Second =
        {
            "Fox", "Panda", "Tiger", "Gecko", "Otter", "Falcon", "Badger", "Koala", "Rhino", "Lemur", "Penguin", "Cobra",
            "Mango", "Pickle", "Comet", "Biscuit", "Noodle", "Wombat", "Beaver", "Raccoon", "Dragon", "Yak", "Moose", "Hamster",
        };

        readonly byte first;
        readonly byte second;

        public PlayerName(int first, int second)
        {
            this.first = (byte)Wrap(first, First.Length);
            this.second = (byte)Wrap(second, Second.Length);
        }

        /// <summary>Both words in one number.</summary>
        public ushort Number => (ushort)(first | second << 8);

        public int FirstWord => first;
        public int SecondWord => second;

        public static PlayerName FromNumber(int number) => new PlayerName(number & 255, number >> 8 & 255);

        public static PlayerName Random(Random dice) => new PlayerName(dice.Next(First.Length), dice.Next(Second.Length));

        static int Wrap(int value, int count) => (value % count + count) % count;

        public bool Equals(PlayerName other) => Number == other.Number;
        public override bool Equals(object other) => other is PlayerName name && Equals(name);
        public override int GetHashCode() => Number;
        public override string ToString() => First[first] + " " + Second[second];
    }
}
