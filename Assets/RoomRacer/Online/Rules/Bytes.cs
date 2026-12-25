using System;
using System.Text;

namespace RoomRacer.Online
{
    /// <summary>Writes numbers and words one after the other into bytes, always the same way on every device.</summary>
    public sealed class ByteWriter
    {
        byte[] bytes = new byte[256];

        public int Length { get; private set; }

        public void Byte(int value)
        {
            if (Length == bytes.Length) Array.Resize(ref bytes, bytes.Length * 2);
            bytes[Length++] = (byte)value;
        }

        public void Bool(bool value) => Byte(value ? 1 : 0);

        public void UShort(int value)
        {
            Byte(value);
            Byte(value >> 8);
        }

        public void UInt(uint value)
        {
            UShort((int)(value & 0xffff));
            UShort((int)(value >> 16));
        }

        public void Int(int value) => UInt((uint)value);

        public void ULong(ulong value)
        {
            UInt((uint)value);
            UInt((uint)(value >> 32));
        }

        public void Double(double value) => ULong((ulong)BitConverter.DoubleToInt64Bits(value));

        public void Float(float value) => UInt((uint)BitConverter.SingleToInt32Bits(value));

        /// <summary>Up to 255 bytes.</summary>
        public void Block(byte[] value)
        {
            int count = value == null ? 0 : value.Length;
            if (count > 255) throw new ArgumentException("Too long for one block.");
            Byte(count);
            for (int i = 0; i < count; i++) Byte(value[i]);
        }

        /// <summary>Words that are too long are cut.</summary>
        public void Text(string value, int mostBytes = 64)
        {
            byte[] letters = Encoding.UTF8.GetBytes(value ?? "");
            if (letters.Length > mostBytes) Array.Resize(ref letters, mostBytes);
            Block(letters);
        }

        public byte[] ToArray()
        {
            var all = new byte[Length];
            Array.Copy(bytes, all, Length);
            return all;
        }
    }

    /// <summary>
    /// Reads what a Byte Writer wrote. The bytes come from the network, so anything can be in them: past the end it reads
    /// zeros, and Is Broken tells that something was wrong.
    /// </summary>
    public sealed class ByteReader
    {
        readonly byte[] bytes;
        readonly int end;
        int next;

        public ByteReader(byte[] bytes, int length = -1)
        {
            this.bytes = bytes ?? Array.Empty<byte>();
            end = length < 0 ? this.bytes.Length : Math.Min(length, this.bytes.Length);
        }

        public bool IsBroken { get; private set; }

        public int Left => end - next;

        public int Byte()
        {
            if (next < end) return bytes[next++];
            IsBroken = true;
            return 0;
        }

        public bool Bool() => Byte() != 0;

        public int UShort() => Byte() | Byte() << 8;

        public uint UInt() => (uint)UShort() | (uint)UShort() << 16;

        public int Int() => (int)UInt();

        public ulong ULong() => UInt() | (ulong)UInt() << 32;

        /// <summary>Numbers that can't be counted with break the reader.</summary>
        public double Double()
        {
            double value = BitConverter.Int64BitsToDouble((long)ULong());
            if (!double.IsNaN(value) && !double.IsInfinity(value)) return value;
            IsBroken = true;
            return 0.0;
        }

        public float Float()
        {
            float value = BitConverter.Int32BitsToSingle(Int());
            if (!float.IsNaN(value) && !float.IsInfinity(value)) return value;
            IsBroken = true;
            return 0f;
        }

        public byte[] Block()
        {
            int count = Byte();
            if (count > Left)
            {
                IsBroken = true;
                return Array.Empty<byte>();
            }
            var value = new byte[count];
            Array.Copy(bytes, next, value, 0, count);
            next += count;
            return value;
        }

        public string Text() => Encoding.UTF8.GetString(Block());
    }
}
