using System;

namespace RoomRacer.Online
{
    /// <summary>What a room is doing right now.</summary>
    public enum RoomPhase : byte
    {
        /// <summary>Everybody drives around and waits until all are ready.</summary>
        Lobby,
        /// <summary>The cars go to the start line.</summary>
        ToTheStart,
        CountDown,
        Racing,
        Results,
    }

    /// <summary>Why a server says no.</summary>
    public enum Refusal : byte
    {
        None,
        OtherVersion,
        NoSuchRoom,
        RoomIsFull,
        ServerIsFull,
        TooManyTries,
        NotAllowed,
        PlayingSomewhereElse,
        ServerCloses,
        /// <summary>The relay or the list of rooms in the cloud can't be reached.</summary>
        NoCloud,
    }

    /// <summary>What a player steers with. The others see it in the lobby.</summary>
    public enum PadKind : byte { None, Xbox, PlayStation, Nintendo, Other, QuestControllers, Keyboard, Robot, Joystick }

    /// <summary>What the players of a room race for. The leader of the room chooses it.</summary>
    public struct RoomPlan : IEquatable<RoomPlan>
    {
        public static readonly int[] Distances = { 20, 40, 60, 100, 150 };

        /// <summary>Everybody drives this far, on whatever road they have at home.</summary>
        public ushort metres;
        public bool hasSparks;
        public bool isNight;
        /// <summary>A private room is in no list. Friends come in with the code.</summary>
        public bool isPrivate;
        /// <summary>All players stand in the same real room and race on one road.</summary>
        public bool sharesRoad;

        public static RoomPlan Usual => new RoomPlan { metres = 40, hasSparks = true };

        /// <summary>The nearest plan that makes sense, whatever came over the network.</summary>
        public RoomPlan Checked()
        {
            RoomPlan plan = this;
            int nearest = Distances[0];
            foreach (int distance in Distances)
                if (Math.Abs(distance - metres) < Math.Abs(nearest - metres)) nearest = distance;
            plan.metres = (ushort)nearest;
            return plan;
        }

        public void Write(ByteWriter to)
        {
            to.UShort(metres);
            to.Byte((hasSparks ? 1 : 0) | (isNight ? 2 : 0) | (isPrivate ? 4 : 0) | (sharesRoad ? 8 : 0));
        }

        public static RoomPlan Read(ByteReader from)
        {
            var plan = new RoomPlan { metres = (ushort)from.UShort() };
            int flags = from.Byte();
            plan.hasSparks = (flags & 1) != 0;
            plan.isNight = (flags & 2) != 0;
            plan.isPrivate = (flags & 4) != 0;
            plan.sharesRoad = (flags & 8) != 0;
            return plan.Checked();
        }

        public bool Equals(RoomPlan other) =>
            metres == other.metres && hasSparks == other.hasSparks && isNight == other.isNight && isPrivate == other.isPrivate && sharesRoad == other.sharesRoad;
        public override bool Equals(object other) => other is RoomPlan plan && Equals(plan);
        public override int GetHashCode() => metres * 16 + (hasSparks ? 1 : 0) + (isNight ? 2 : 0) + (isPrivate ? 4 : 0) + (sharesRoad ? 8 : 0);
    }

    /// <summary>What the server allows a car to do. Everybody drives with the same numbers, or it wouldn't be fair.</summary>
    [Serializable]
    public struct CarLimits
    {
        /// <summary>Metres per second.</summary>
        public float topSpeed;
        public float boostSpeed;
        /// <summary>A full boost tank lasts this long (seconds).</summary>
        public float boostLasts;
        /// <summary>An empty tank fills itself in this time (seconds).</summary>
        public float boostFillsIn;
        /// <summary>How much of the tank a spark fills, 0 to 1.</summary>
        public float sparkFills;

        public static CarLimits Usual => new CarLimits { topSpeed = 2f, boostSpeed = 3.5f, boostLasts = 2.6f, boostFillsIn = 24f, sparkFills = 0.25f };
    }
}
