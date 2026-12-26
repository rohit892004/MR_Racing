using System;
using System.Collections.Generic;

namespace RoomRacer.Online
{
    /// <summary>All rooms of one server. A headset has one room, a server on the internet has many.</summary>
    public sealed class RoomHouse
    {
        /// <summary>Every server has a digit, and the codes of its rooms start with it. So a code also says where to go.</summary>
        public const int CodesPerServer = 100000;

        readonly Dictionary<ulong, Room> rooms = new Dictionary<ulong, Room>();
        readonly List<Room> over = new List<Room>();
        readonly Random dice = new Random();
        readonly CarLimits limits;
        readonly int digit;

        /// <summary>Digit is 1 to 9 for servers on the internet, and 0 for everything at home.</summary>
        public RoomHouse(int digit, int mostRooms, CarLimits limits)
        {
            this.digit = Math.Max(0, Math.Min(digit, 9));
            MostRooms = mostRooms;
            this.limits = limits;
        }

        public int MostRooms { get; }

        public IReadOnlyCollection<Room> Rooms => rooms.Values;

        public event Action<Room> Opened;
        public event Action<Room> Closed;

        /// <summary>The digit of the server that made this code.</summary>
        public static int DigitOf(int code) => code / CodesPerServer;

        public Room Find(ulong id) => rooms.TryGetValue(id, out Room room) ? room : null;

        public Room FindCode(int code)
        {
            foreach (Room room in rooms.Values)
                if (room.Sheet.code == code) return room;
            return null;
        }

        /// <summary>The room's own clock. Clock is the server's.</summary>
        public static double TimeIn(Room room, double clock) => clock - room.Zero;

        public Refusal Open(ulong id, RoomPlan plan, double clock, out Room room)
        {
            // The same player asks twice when the first answer got lost.
            room = Find(id);
            if (room != null) return Refusal.None;
            if (id == 0) return Refusal.NotAllowed;
            if (rooms.Count >= MostRooms) return Refusal.ServerIsFull;
            int code;
            do code = digit * CodesPerServer + dice.Next(CodesPerServer);
            while (FindCode(code) != null || code == 0);
            room = new Room(id, code, plan, limits, 0.0) { Zero = clock };
            Add(room);
            return Refusal.None;
        }

        /// <summary>
        /// Takes over a room from a server that is gone. False when the same one or a newer one is here already, or when there is no
        /// place.
        /// </summary>
        public bool Adopt(Room room, double now, double clock)
        {
            room.Zero = clock - now;
            Room here = Find(room.Sheet.id);
            if (here != null)
            {
                // A copy counts one more than the room it was made from. A player who lost the way for a moment brings a copy of
                // this very room, and the others are still in it.
                if (here.Sheet.epoch + 1 >= room.Sheet.epoch) return false;
                Close(here);
            }
            if (rooms.Count >= MostRooms) return false;
            Add(room);
            return true;
        }

        void Add(Room room)
        {
            rooms.Add(room.Sheet.id, room);
            Opened?.Invoke(room);
        }

        public void Close(Room room)
        {
            if (rooms.Remove(room.Sheet.id)) Closed?.Invoke(room);
        }

        public void Tick(double clock)
        {
            foreach (Room room in rooms.Values)
            {
                room.Tick(TimeIn(room, clock));
                if (room.IsOver) over.Add(room);
            }
            foreach (Room room in over) Close(room);
            over.Clear();
        }
    }
}
