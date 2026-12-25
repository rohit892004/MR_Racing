using System;
using System.Collections.Generic;
using System.Text;

namespace RoomRacer.Online
{
    /// <summary>
    /// Makes a QR code from a short text, up to 106 letters. A computer that runs a room shows one, and a headset that looks
    /// at it goes right in.
    /// </summary>
    public static class QrCode
    {
        // For each size (21, 25, 29 ... dots): data bytes in a block, blocks, and extra bytes per block that repair a bad picture.
        static readonly int[] Data = { 16, 28, 44, 32, 43, 27 };
        static readonly int[] Blocks = { 1, 1, 1, 2, 2, 4 };
        static readonly int[] Repair = { 10, 16, 26, 18, 24, 16 };

        /// <summary>True is a dark dot. The picture needs a light border of four dots around it. Null if the text is too long.</summary>
        public static bool[,] Make(string text)
        {
            byte[] letters = Encoding.UTF8.GetBytes(text ?? "");
            for (int version = 1; version <= Data.Length; version++)
            {
                int room = Data[version - 1] * Blocks[version - 1];
                if (letters.Length + 2 > room) continue;
                return new Drawing(version, AddRepair(Pad(letters, room), version)).Best();
            }
            return null;
        }

        // The kind of text and its length, then the letters, then filling.
        static byte[] Pad(byte[] letters, int room)
        {
            var bits = new List<bool>();
            void Add(int value, int count)
            {
                for (int i = count - 1; i >= 0; i--) bits.Add((value >> i & 1) != 0);
            }
            Add(4, 4);
            Add(letters.Length, 8);
            foreach (byte letter in letters) Add(letter, 8);
            Add(0, Math.Min(4, room * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(false);
            var bytes = new byte[room];
            for (int i = 0; i < bits.Count; i++)
                if (bits[i]) bytes[i / 8] |= (byte)(0x80 >> i % 8);
            for (int i = bits.Count / 8, odd = 0; i < room; i++, odd++) bytes[i] = (byte)(odd % 2 == 0 ? 0xec : 0x11);
            return bytes;
        }

        static byte[] AddRepair(byte[] bytes, int version)
        {
            int data = Data[version - 1], blocks = Blocks[version - 1], repair = Repair[version - 1];
            byte[] generator = Generator(repair);
            var extra = new byte[blocks][];
            for (int block = 0; block < blocks; block++) extra[block] = Rest(bytes, block * data, data, generator);

            // One byte from each block in turn, so a stain on the picture hits all of them a little.
            var all = new List<byte>();
            for (int i = 0; i < data; i++)
                for (int block = 0; block < blocks; block++) all.Add(bytes[block * data + i]);
            for (int i = 0; i < repair; i++)
                for (int block = 0; block < blocks; block++) all.Add(extra[block][i]);
            return all.ToArray();
        }

        static byte Times(int a, int b)
        {
            int product = 0;
            for (; b > 0; b >>= 1)
            {
                if ((b & 1) != 0) product ^= a;
                a <<= 1;
                if ((a & 0x100) != 0) a ^= 0x11d;
            }
            return (byte)product;
        }

        static byte[] Generator(int count)
        {
            var result = new byte[count];
            result[count - 1] = 1;
            byte root = 1;
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    result[j] = Times(result[j], root);
                    if (j + 1 < count) result[j] ^= result[j + 1];
                }
                root = Times(root, 2);
            }
            return result;
        }

        static byte[] Rest(byte[] bytes, int start, int count, byte[] generator)
        {
            var rest = new byte[generator.Length];
            for (int i = 0; i < count; i++)
            {
                byte factor = (byte)(bytes[start + i] ^ rest[0]);
                Array.Copy(rest, 1, rest, 0, rest.Length - 1);
                rest[rest.Length - 1] = 0;
                for (int j = 0; j < rest.Length; j++) rest[j] ^= Times(generator[j], factor);
            }
            return rest;
        }

        sealed class Drawing
        {
            readonly int size;
            readonly bool[,] dark;
            readonly bool[,] isFixed;

            public Drawing(int version, byte[] bytes)
            {
                size = version * 4 + 17;
                dark = new bool[size, size];
                isFixed = new bool[size, size];
                for (int i = 0; i < size; i++)
                {
                    Fix(6, i, i % 2 == 0);
                    Fix(i, 6, i % 2 == 0);
                }
                Corner(3, 3);
                Corner(size - 4, 3);
                Corner(3, size - 4);
                if (version > 1)
                    for (int y = -2; y <= 2; y++)
                        for (int x = -2; x <= 2; x++) Fix(size - 7 + x, size - 7 + y, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
                Format(0);
                Fill(bytes);
            }

            void Fix(int x, int y, bool isDark)
            {
                dark[x, y] = isDark;
                isFixed[x, y] = true;
            }

            void Corner(int centerX, int centerY)
            {
                for (int y = -4; y <= 4; y++)
                    for (int x = -4; x <= 4; x++)
                    {
                        int ring = Math.Max(Math.Abs(x), Math.Abs(y));
                        int px = centerX + x, py = centerY + y;
                        if (px >= 0 && px < size && py >= 0 && py < size) Fix(px, py, ring != 2 && ring != 4);
                    }
            }

            // Which mask is used, with its own repair bits, twice.
            void Format(int mask)
            {
                int rest = mask;
                for (int i = 0; i < 10; i++) rest = rest << 1 ^ (rest >> 9) * 0x537;
                int bits = (mask << 10 | rest) ^ 0x5412;
                bool Bit(int i) => (bits >> i & 1) != 0;
                for (int i = 0; i <= 5; i++) Fix(8, i, Bit(i));
                Fix(8, 7, Bit(6));
                Fix(8, 8, Bit(7));
                Fix(7, 8, Bit(8));
                for (int i = 9; i < 15; i++) Fix(14 - i, 8, Bit(i));
                for (int i = 0; i < 8; i++) Fix(size - 1 - i, 8, Bit(i));
                for (int i = 8; i < 15; i++) Fix(8, size - 15 + i, Bit(i));
                Fix(8, size - 8, true);
            }

            // Two columns at a time, up and down, from the right to the left.
            void Fill(byte[] bytes)
            {
                int next = 0;
                for (int right = size - 1; right >= 1; right -= 2)
                {
                    if (right == 6) right = 5;
                    for (int step = 0; step < size; step++)
                        for (int side = 0; side < 2; side++)
                        {
                            int x = right - side;
                            int y = (right + 1 & 2) == 0 ? size - 1 - step : step;
                            if (isFixed[x, y] || next >= bytes.Length * 8) continue;
                            dark[x, y] = (bytes[next / 8] >> 7 - next % 8 & 1) != 0;
                            next++;
                        }
                }
            }

            static bool IsFlipped(int mask, int x, int y)
            {
                switch (mask)
                {
                    case 0: return (x + y) % 2 == 0;
                    case 1: return y % 2 == 0;
                    case 2: return x % 3 == 0;
                    case 3: return (x + y) % 3 == 0;
                    case 4: return (x / 3 + y / 2) % 2 == 0;
                    case 5: return x * y % 2 + x * y % 3 == 0;
                    case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                    default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
                }
            }

            void Flip(int mask)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        if (!isFixed[x, y]) dark[x, y] ^= IsFlipped(mask, x, y);
            }

            // Of the eight masks, the one that is easiest to read: no big areas and no false corners.
            public bool[,] Best()
            {
                int best = 0, fewest = int.MaxValue;
                for (int mask = 0; mask < 8; mask++)
                {
                    Flip(mask);
                    Format(mask);
                    int faults = Faults();
                    if (faults < fewest)
                    {
                        fewest = faults;
                        best = mask;
                    }
                    Flip(mask);
                }
                Flip(best);
                Format(best);
                return dark;
            }

            int Faults()
            {
                int faults = 0, darkCount = 0;
                for (int line = 0; line < size; line++)
                {
                    faults += LineFaults(i => dark[i, line]) + LineFaults(i => dark[line, i]);
                    for (int i = 0; i < size; i++) if (dark[i, line]) darkCount++;
                }
                for (int y = 0; y < size - 1; y++)
                    for (int x = 0; x < size - 1; x++)
                        if (dark[x, y] == dark[x + 1, y] && dark[x, y] == dark[x, y + 1] && dark[x, y] == dark[x + 1, y + 1]) faults += 3;
                return faults + Math.Abs(darkCount * 20 - size * size * 10) / (size * size) * 10;
            }

            int LineFaults(Func<int, bool> dot)
            {
                int faults = 0, run = 1, window = 0;
                for (int i = 0; i < size; i++)
                {
                    if (i > 0)
                    {
                        run = dot(i) == dot(i - 1) ? run + 1 : 1;
                        if (run == 5) faults += 3;
                        else if (run > 5) faults++;
                    }
                    window = (window << 1 | (dot(i) ? 1 : 0)) & 0x7ff;
                    if (i >= 10 && (window == 0x5d0 || window == 0x05d)) faults += 40;
                }
                return faults;
            }
        }
    }

    /// <summary>What a QR code of this game says: where the room is and its code.</summary>
    public static class RoomTicket
    {
        const string Start = "roomracer:";

        public static string Write(string address, int port, int code) => $"{Start}{address}:{port}:{code:000000}";

        public static bool Read(string text, out string address, out int port, out int code)
        {
            address = null;
            port = code = 0;
            if (text == null || text.Length > 120 || !text.StartsWith(Start)) return false;
            string[] part = text.Substring(Start.Length).Split(':');
            if (part.Length != 3 || !int.TryParse(part[1], out port) || port < 2 || port > 65535 || !int.TryParse(part[2], out code) || code < 1 || code > 999999) return false;
            address = part[0];
            foreach (char letter in address)
                if (!(char.IsLetterOrDigit(letter) || letter == '.' || letter == '-')) return false;
            return address.Length > 0;
        }
    }
}
