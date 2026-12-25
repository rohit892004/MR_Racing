using System;
using System.Security.Cryptography;
using System.Text;

namespace RoomRacer.Online
{
    /// <summary>
    /// Proves that a player who comes back is the same one. The secret never leaves the headset. Each room gets its own
    /// proof made from it, and keeps only a fingerprint of that, so what one room knows is worth nothing in another.
    /// </summary>
    public sealed class PlayerKey
    {
        public const int SecretLength = 32;
        public const int ProofLength = 16;

        readonly byte[] secret;

        public PlayerKey(byte[] secret)
        {
            if (secret == null || secret.Length != SecretLength) throw new ArgumentException("A player's secret has 32 bytes.");
            this.secret = secret;
        }

        public static byte[] NewSecret() => Dice(SecretLength);

        /// <summary>A number that nobody can guess.</summary>
        public static ulong NewId() => BitConverter.ToUInt64(Dice(8), 0) | 1ul;

        static byte[] Dice(int count)
        {
            var bytes = new byte[count];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return bytes;
        }

        /// <summary>What this player shows to one room.</summary>
        public byte[] ProofFor(ulong room)
        {
            using (var maker = new HMACSHA256(secret))
            {
                byte[] full = maker.ComputeHash(Encoding.ASCII.GetBytes("room racer seat " + room.ToString("x16")));
                Array.Resize(ref full, ProofLength);
                return full;
            }
        }

        /// <summary>What a room remembers of a proof.</summary>
        public static byte[] Fingerprint(byte[] proof)
        {
            using (SHA256 maker = SHA256.Create()) return maker.ComputeHash(proof ?? Array.Empty<byte>());
        }

        /// <summary>Takes equally long for every wrong answer, so nobody can feel their way to the right one.</summary>
        public static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int different = 0;
            for (int i = 0; i < a.Length; i++) different |= a[i] ^ b[i];
            return different == 0;
        }
    }
}
