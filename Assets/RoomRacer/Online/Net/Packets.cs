using Unity.Netcode;

namespace RoomRacer.Online
{
    /// <summary>One car on the wire.</summary>
    public struct CarPacket : INetworkSerializable
    {
        public PackedCar car;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref car.time);
            serializer.SerializeValue(ref car.way);
            serializer.SerializeValue(ref car.place);
            serializer.SerializeValue(ref car.angles);
            serializer.SerializeValue(ref car.speed);
            serializer.SerializeValue(ref car.flags);
        }
    }

    /// <summary>All cars of a room, twenty times a second. Read it right away: the next one uses the same list.</summary>
    public struct CarsPacket : INetworkSerializable
    {
        static readonly byte[] ReadSeats = new byte[Room.MostPlayers];
        static readonly PackedCar[] ReadCars = new PackedCar[Room.MostPlayers];

        public byte count;
        public byte[] seats;
        public PackedCar[] cars;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref count);
            if (serializer.IsReader)
            {
                seats = ReadSeats;
                cars = ReadCars;
                if (count > Room.MostPlayers) count = 0;
            }
            for (int i = 0; i < count; i++)
            {
                serializer.SerializeValue(ref seats[i]);
                var packet = new CarPacket { car = cars[i] };
                packet.NetworkSerialize(serializer);
                cars[i] = packet.car;
            }
        }
    }

    /// <summary>
    /// The room's sheet as a network variable. Everybody who sees the room has the newest one, also those who came in a
    /// moment ago.
    /// </summary>
    public sealed class SheetVariable : NetworkVariableBase
    {
        const int Longest = 1024;

        readonly RoomSheet sheet = new RoomSheet();
        byte[] bytes = new byte[0];

        /// <summary>What the players know about their room.</summary>
        public RoomSheet Sheet => sheet;

        /// <summary>False until the first one has arrived.</summary>
        public bool IsThere { get; private set; }

        /// <summary>Goes up with every new sheet.</summary>
        public int Version { get; private set; }

        /// <summary>Only the server does this.</summary>
        public void Send(RoomSheet from)
        {
            var to = new ByteWriter();
            from.Write(to);
            bytes = to.ToArray();
            Take(bytes);

            // A room that is just opening sends all of it anyway.
            NetworkBehaviour home = GetBehaviour();
            if (home != null && home.IsSpawned) SetDirty(true);
        }

        void Take(byte[] from)
        {
            var reader = new ByteReader(from);
            sheet.Read(reader);
            if (reader.IsBroken) return;
            IsThere = true;
            Version++;
        }

        public override void WriteField(FastBufferWriter writer) => writer.WriteValueSafe(bytes);
        public override void WriteDelta(FastBufferWriter writer) => WriteField(writer);

        public override void ReadField(FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte[] next);
            if (next == null || next.Length > Longest) return;
            bytes = next;
            Take(bytes);
        }

        public override void ReadDelta(FastBufferReader reader, bool keepDirtyDelta) => ReadField(reader);
    }
}
