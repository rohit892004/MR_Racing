using System.Collections.Generic;

namespace RoomRacer.Online
{
    /// <summary>What everybody in the room knows about one player.</summary>
    public struct SeatSheet
    {
        /// <summary>0 to 7. Also decides the colour of the car.</summary>
        public byte number;
        public PlayerName name;
        /// <summary>Two players with the same name: the second one is number 2.</summary>
        public byte twin;
        public PadKind pad;
        public bool isReady;
        public bool isConnected;
        /// <summary>The car stands on the start line.</summary>
        public bool isSet;
        /// <summary>Takes part in this race. Who comes in later watches it first.</summary>
        public bool races;
        /// <summary>There and back to the server (milliseconds).</summary>
        public ushort ping;
        /// <summary>Seconds since GO, or 0 while on the way.</summary>
        public float finishedAt;
        /// <summary>1 is the winner, 0 means not there yet.</summary>
        public byte place;
        /// <summary>
        /// Where the car waits before GO: 0 to 3 is the front row from left to right, 4 to 7 the row behind it. Who won the last
        /// race starts last.
        /// </summary>
        public byte grid;

        public string Label => twin > 1 ? $"{name} {twin}" : name.ToString();

        public void Write(ByteWriter to)
        {
            to.Byte(number);
            to.UShort(name.Number);
            to.Byte(twin);
            to.Byte((byte)pad);
            to.Byte((isReady ? 1 : 0) | (isConnected ? 2 : 0) | (isSet ? 4 : 0) | (races ? 8 : 0));
            to.UShort(ping);
            to.Float(finishedAt);
            to.Byte(place | grid << 4);
        }

        public static SeatSheet Read(ByteReader from)
        {
            var seat = new SeatSheet { number = (byte)(from.Byte() % Room.MostPlayers), name = PlayerName.FromNumber(from.UShort()), twin = (byte)from.Byte(), pad = (PadKind)from.Byte() };
            int flags = from.Byte();
            seat.isReady = (flags & 1) != 0;
            seat.isConnected = (flags & 2) != 0;
            seat.isSet = (flags & 4) != 0;
            seat.races = (flags & 8) != 0;
            seat.ping = (ushort)from.UShort();
            seat.finishedAt = from.Float();
            int places = from.Byte();
            seat.place = (byte)(places & 15);
            seat.grid = (byte)(places >> 4 & 7);
            return seat;
        }
    }

    /// <summary>
    /// Everything about a room that all its players know. Who comes in later gets the whole sheet, so nobody has to have
    /// heard what happened before.
    /// </summary>
    public sealed class RoomSheet
    {
        public ulong id;
        /// <summary>Six digits, for friends.</summary>
        public int code;
        /// <summary>Goes up when another device takes over the room. The higher one is right.</summary>
        public ushort epoch;
        public RoomPlan plan;
        public CarLimits limits;
        public RoomPhase phase;
        /// <summary>The room's clock when this phase ends by itself, or 0.</summary>
        public double phaseEndsAt;
        /// <summary>The room's clock at GO.</summary>
        public double startsAt;
        /// <summary>The seat that chooses the plan.</summary>
        public byte leader;
        public readonly List<SeatSheet> seats = new List<SeatSheet>();

        public static string Spell(int code) => code.ToString("000 000");

        public bool Find(int number, out SeatSheet seat)
        {
            foreach (SeatSheet one in seats)
            {
                if (one.number != number) continue;
                seat = one;
                return true;
            }
            seat = default;
            return false;
        }

        public void Write(ByteWriter to)
        {
            to.ULong(id);
            to.Int(code);
            to.UShort(epoch);
            plan.Write(to);
            to.Float(limits.topSpeed);
            to.Float(limits.boostSpeed);
            to.Float(limits.boostLasts);
            to.Float(limits.boostFillsIn);
            to.Float(limits.sparkFills);
            to.Byte((byte)phase);
            to.Double(phaseEndsAt);
            to.Double(startsAt);
            to.Byte(leader);
            to.Byte(seats.Count);
            foreach (SeatSheet seat in seats) seat.Write(to);
        }

        public void Read(ByteReader from)
        {
            id = from.ULong();
            code = from.Int();
            epoch = (ushort)from.UShort();
            plan = RoomPlan.Read(from);
            limits = new CarLimits { topSpeed = from.Float(), boostSpeed = from.Float(), boostLasts = from.Float(), boostFillsIn = from.Float(), sparkFills = from.Float() };
            phase = (RoomPhase)from.Byte();
            phaseEndsAt = from.Double();
            startsAt = from.Double();
            leader = (byte)from.Byte();
            seats.Clear();
            int count = from.Byte();
            for (int i = 0; i < count && i < Room.MostPlayers; i++) seats.Add(SeatSheet.Read(from));
        }
    }
}
