using System;

namespace RoomRacer.Online
{
    [Flags]
    public enum CarFlags : byte
    {
        None = 0,
        Boosts = 1,
        Brakes = 2,
        /// <summary>Its wheels touch the ground.</summary>
        OnGround = 4,
        /// <summary>
        /// It drives around for fun, not in a race. Then the way is counted in laps of its own road, so the others see it
        /// at the same part of theirs.
        /// </summary>
        IsFree = 8,
        /// <summary>The player holds it in the hand, or it is not on a road.</summary>
        IsAway = 16,
    }

    /// <summary>
    /// Where a car is, measured along the road and not in the room. Every player has another room and another road, and this
    /// fits on all of them.
    /// </summary>
    public struct CarReport
    {
        /// <summary>The room's clock when the car was there (seconds).</summary>
        public double time;
        /// <summary>Metres since the start line, below zero in front of it. Laps while it drives for fun.</summary>
        public float way;
        /// <summary>
        /// Across the road: -1 is its left edge, 0 the middle and 1 the right edge. Roads are not equally wide everywhere, so
        /// metres would put the car beside a narrow one.
        /// </summary>
        public float side;
        /// <summary>Metres above the road.</summary>
        public float height;
        /// <summary>Degrees, compared to the road: turned to the right, nose down, leaning.</summary>
        public float turn, nose, lean;
        /// <summary>Metres per second, below zero backwards.</summary>
        public float speed;
        /// <summary>-1 is left, 1 is right.</summary>
        public float steer;
        public CarFlags flags;

        public bool Has(CarFlags flag) => (flags & flag) != 0;

        /// <summary>Degrees between -180 and 180.</summary>
        public static float Wrap(float degrees) => degrees - 360f * (float)Math.Floor((degrees + 180f) / 360f);
    }

    /// <summary>A Car Report in 18 bytes. It is sent twenty times a second, so every byte counts.</summary>
    public struct PackedCar : IEquatable<PackedCar>
    {
        const float WayStart = 10f;

        /// <summary>Milliseconds of the room's clock.</summary>
        public uint time;
        /// <summary>Way in millimetres in the lower 24 bits, steering in the rest.</summary>
        public uint way;
        /// <summary>Side in ten thousandths of half a road, height in tenths of a millimetre.</summary>
        public uint place;
        /// <summary>Turn 11 bits, nose 10 bits, lean 11 bits.</summary>
        public uint angles;
        public sbyte speed;
        public byte flags;

        public PackedCar(in CarReport car)
        {
            time = (uint)Math.Round(Limit(car.time, 0.0, 4000000.0) * 1000.0);
            uint metres = (uint)Math.Round(Limit(car.way + WayStart, 0.0, 16777.0) * 1000.0);
            way = metres | (uint)(byte)(sbyte)Math.Round(Limit(car.steer, -1.0, 1.0) * 127.0) << 24;
            place = (uint)(ushort)(short)Math.Round(Limit(car.side, -3.2, 3.2) * 10000.0) | (uint)(ushort)(short)Math.Round(Limit(car.height, -3.2, 3.2) * 10000.0) << 16;
            angles = Angle(car.turn, 180f, 11) | Angle(Math.Max(-90f, Math.Min(90f, CarReport.Wrap(car.nose))), 90f, 10) << 11 | Angle(car.lean, 180f, 11) << 21;
            speed = (sbyte)Math.Round(Limit(car.speed * 20.0, -127.0, 127.0));
            flags = (byte)car.flags;
        }

        public CarReport Unpack() => new CarReport
        {
            time = time / 1000.0,
            way = (way & 0xffffff) / 1000f - WayStart,
            steer = (sbyte)(way >> 24) / 127f,
            side = (short)(place & 0xffff) / 10000f,
            height = (short)(place >> 16) / 10000f,
            turn = Angle(angles, 180f, 11),
            nose = Angle(angles >> 11, 90f, 10),
            lean = Angle(angles >> 21, 180f, 11),
            speed = speed / 20f,
            flags = (CarFlags)flags,
        };

        // Something that is not a number becomes the lowest one.
        static double Limit(double value, double least, double most) => value > least ? Math.Min(value, most) : least;

        static uint Angle(float degrees, float most, int bits)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees)) degrees = 0f;
            if (most >= 180f) degrees = CarReport.Wrap(degrees);
            int steps = (1 << bits) - 1;
            return (uint)Math.Round((degrees + most) / (2f * most) * steps) & (uint)steps;
        }

        static float Angle(uint packed, float most, int bits)
        {
            uint steps = (1u << bits) - 1u;
            return (packed & steps) / (float)steps * 2f * most - most;
        }

        public void Write(ByteWriter to)
        {
            to.UInt(time);
            to.UInt(way);
            to.UInt(place);
            to.UInt(angles);
            to.Byte(speed);
            to.Byte(flags);
        }

        public static PackedCar Read(ByteReader from) => new PackedCar
        {
            time = from.UInt(), way = from.UInt(), place = from.UInt(), angles = from.UInt(), speed = (sbyte)from.Byte(), flags = (byte)from.Byte(),
        };

        public bool Equals(PackedCar other) =>
            time == other.time && way == other.way && place == other.place && angles == other.angles && speed == other.speed && flags == other.flags;
        public override bool Equals(object other) => other is PackedCar car && Equals(car);
        public override int GetHashCode() => (int)(time ^ way * 31 ^ place * 17 ^ angles);
    }
}
