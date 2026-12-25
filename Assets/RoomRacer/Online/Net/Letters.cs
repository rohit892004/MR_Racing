namespace RoomRacer.Online
{
    /// <summary>What a player says at the desk: open a room, or let me into this one.</summary>
    public sealed class EnterLetter
    {
        /// <summary>The room, or 0 when only the code is known.</summary>
        public ulong room;
        public int code;
        public bool opens;
        public RoomPlan plan;
        public PlayerName name;
        public PadKind pad;

        /// <summary>For a room that lost its server: what the last one saved, its seal, and how many seconds ago that was.</summary>
        public byte[] saved;
        public byte[] seal;
        public float savedAgo;

        /// <summary>The digit of the server that saved it, or 0 at home.</summary>
        public byte savedBy;

        /// <summary>The proof belongs to one room. With only a code the server first says which room it is.</summary>
        public byte[] proof;

        public byte[] Write()
        {
            var to = new ByteWriter();
            to.ULong(room);
            to.Int(code);
            to.Bool(opens);
            plan.Write(to);
            to.UShort(name.Number);
            to.Byte((byte)pad);
            to.Block(proof);
            to.Float(savedAgo);
            to.Byte(savedBy);
            WriteLong(to, saved);
            to.Block(seal);
            return to.ToArray();
        }

        /// <summary>Null if it makes no sense.</summary>
        public static EnterLetter Read(byte[] bytes)
        {
            var from = new ByteReader(bytes);
            var letter = new EnterLetter
            {
                room = from.ULong(), code = from.Int(), opens = from.Bool(), plan = RoomPlan.Read(from), name = PlayerName.FromNumber(from.UShort()),
                pad = (PadKind)from.Byte(), proof = from.Block(), savedAgo = from.Float(), savedBy = (byte)from.Byte(), saved = ReadLong(from), seal = from.Block(),
            };
            return from.IsBroken ? null : letter;
        }

        static void WriteLong(ByteWriter to, byte[] bytes)
        {
            int count = bytes == null ? 0 : bytes.Length;
            to.UShort(count);
            for (int i = 0; i < count; i++) to.Byte(bytes[i]);
        }

        static byte[] ReadLong(ByteReader from)
        {
            int count = from.UShort();
            if (count == 0 || count > from.Left) return null;
            var bytes = new byte[count];
            for (int i = 0; i < count; i++) bytes[i] = (byte)from.Byte();
            return bytes;
        }
    }

    /// <summary>
    /// The room as the server saved it. Every player keeps the newest one. If the server disappears, it says where to go
    /// on.
    /// </summary>
    public sealed class SavedRoom
    {
        public byte[] room;

        /// <summary>Only servers that know the same secret can make this seal. Empty at home.</summary>
        public byte[] seal;

        /// <summary>The seat of the player whose headset is the server, or -1.</summary>
        public int hostSeat = -1;

        /// <summary>The digits of the servers that take over, one after the other.</summary>
        public byte[] next;

        /// <summary>The digit of the server that saved it, or 0 at home.</summary>
        public byte by;

        /// <summary>
        /// The other headsets on the same Wi-Fi. One of them may be the next server, and some networks don't let anybody call out
        /// for it. Empty when the players are in different places: nobody learns where somebody else is.
        /// </summary>
        public string[] homes = new string[0];

        public byte[] Write()
        {
            var to = new ByteWriter();
            to.Byte(hostSeat + 1);
            to.Byte(by);
            to.Byte(homes.Length);
            foreach (string home in homes) to.Text(home, 40);
            to.Block(next);
            to.Block(seal);
            to.UShort(room.Length);
            foreach (byte one in room) to.Byte(one);
            return to.ToArray();
        }

        public static SavedRoom Read(byte[] bytes)
        {
            var from = new ByteReader(bytes);
            var saved = new SavedRoom { hostSeat = from.Byte() - 1, by = (byte)from.Byte() };
            saved.homes = new string[from.Byte() & 15];
            for (int i = 0; i < saved.homes.Length; i++) saved.homes[i] = from.Text();
            saved.next = from.Block();
            saved.seal = from.Block();
            int count = from.UShort();
            if (count > from.Left) return null;
            saved.room = new byte[count];
            for (int i = 0; i < count; i++) saved.room[i] = (byte)from.Byte();
            return from.IsBroken ? null : saved;
        }
    }
}
