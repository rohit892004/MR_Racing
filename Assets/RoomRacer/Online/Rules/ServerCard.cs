using System;
using System.Collections.Generic;

namespace RoomRacer.Online
{
    /// <summary>What a list of rooms shows about one of them.</summary>
    public struct RoomCard
    {
        public ulong id;
        public int code;
        public ushort epoch;
        public PlayerName leader;
        public byte players;
        public RoomPhase phase;
        public RoomPlan plan;

        public bool IsFull => players >= Room.MostPlayers;

        /// <summary>Of two copies of one room, the one with more players goes on. With equally many it is the newer one.</summary>
        public bool IsRightBefore(in RoomCard other) => players != other.players ? players > other.players : epoch > other.epoch;

        public RoomCard(Room room)
        {
            RoomSheet sheet = room.Sheet;
            id = sheet.id;
            code = sheet.code;
            epoch = sheet.epoch;
            leader = sheet.Find(sheet.leader, out SeatSheet seat) ? seat.name : default;
            players = (byte)sheet.seats.FindAll(one => one.isConnected).Count;
            phase = sheet.phase;
            plan = sheet.plan;
        }

        public void Write(ByteWriter to)
        {
            to.ULong(id);
            to.Int(code);
            to.UShort(epoch);
            to.UShort(leader.Number);
            to.Byte(players);
            to.Byte((byte)phase);
            plan.Write(to);
        }

        public static RoomCard Read(ByteReader from) => new RoomCard
        {
            id = from.ULong(), code = from.Int(), epoch = (ushort)from.UShort(), leader = PlayerName.FromNumber(from.UShort()),
            players = (byte)from.Byte(), phase = (RoomPhase)from.Byte(), plan = RoomPlan.Read(from),
        };
    }

    public enum ServerKind : byte
    {
        /// <summary>A player's headset, on the same Wi-Fi.</summary>
        Headset,
        /// <summary>A computer on the same Wi-Fi.</summary>
        Computer,
        /// <summary>A server on the internet.</summary>
        Internet,
        /// <summary>A player's headset somewhere else. A relay on the internet passes the messages on.</summary>
        Relay,
    }

    /// <summary>What a server says about itself to everybody who asks.</summary>
    public sealed class ServerCard
    {
        /// <summary>Both sides need the same one. Goes up when the messages change.</summary>
        public const int Version = 2;

        /// <summary>New every time a server starts.</summary>
        public ulong id;
        public int version = Version;
        public ServerKind kind;
        /// <summary>The game's messages go to this port, not to the one that answers questions.</summary>
        public int gamePort;
        public string name = "";
        /// <summary>0 empty to 100 full.</summary>
        public byte load;
        public readonly List<RoomCard> rooms = new List<RoomCard>();
    }

    /// <summary>The question "who is there?" and its answer, as bytes. Anybody can send anything here, so all of it is checked.</summary>
    public static class FinderPackets
    {
        const uint AskSign = 0x31715252;
        const uint AnswerSign = 0x31615252;

        /// <summary>
        /// Questions are made this long. An answer is never longer than its question, so nobody can use a server to flood
        /// somebody else.
        /// </summary>
        public const int AskLength = 1000;

        /// <summary>Asks for one room by its code or its id, or with zeros for all of them.</summary>
        public static byte[] Ask(ulong question, int code = 0, ulong room = 0, int length = AskLength)
        {
            var to = new ByteWriter();
            to.UInt(AskSign);
            to.UShort(ServerCard.Version);
            to.ULong(question);
            to.Int(code);
            to.ULong(room);
            byte[] bytes = to.ToArray();
            Array.Resize(ref bytes, Math.Max(length, bytes.Length));
            return bytes;
        }

        public static bool ReadAsk(byte[] bytes, int length, out ulong question, out int code, out ulong room)
        {
            var from = new ByteReader(bytes, length);
            bool isAsk = from.UInt() == AskSign;
            from.UShort();
            question = from.ULong();
            code = from.Int();
            room = from.ULong();
            return isAsk && !from.IsBroken;
        }

        public static byte[] Answer(ServerCard card, ulong question, int code, ulong room, int most)
        {
            var to = new ByteWriter();
            to.UInt(AnswerSign);
            to.UShort(card.version);
            to.ULong(question);
            to.ULong(card.id);
            to.Byte((byte)card.kind);
            to.UShort(card.gamePort);
            to.Text(card.name, 24);
            to.Byte(card.load);
            foreach (RoomCard one in card.rooms)
            {
                // A private room only answers to its code or its id.
                bool isAsked = code != 0 && one.code == code || room != 0 && one.id == room;
                if (!isAsked && (one.plan.isPrivate || code != 0 || room != 0)) continue;
                int before = to.Length;
                to.Byte(1);
                one.Write(to);
                if (to.Length + 1 <= most) continue;

                // The last one doesn't fit any more.
                var cut = new ByteWriter();
                byte[] all = to.ToArray();
                for (int i = 0; i < before; i++) cut.Byte(all[i]);
                to = cut;
                break;
            }
            to.Byte(0);
            return to.ToArray();
        }

        public static bool ReadAnswer(byte[] bytes, int length, out ulong question, out ServerCard card)
        {
            var from = new ByteReader(bytes, length);
            card = new ServerCard();
            question = 0;
            if (from.UInt() != AnswerSign) return false;
            card.version = from.UShort();
            question = from.ULong();
            card.id = from.ULong();
            if (card.version != ServerCard.Version) return !from.IsBroken;
            card.kind = (ServerKind)from.Byte();
            card.gamePort = from.UShort();
            card.name = PlainName(from.Text());
            card.load = (byte)from.Byte();
            while (from.Byte() == 1 && !from.IsBroken && card.rooms.Count < 60) card.rooms.Add(RoomCard.Read(from));
            return !from.IsBroken && card.gamePort > 0;
        }

        /// <summary>Only letters, digits and spaces. The signs in the game read some other characters as commands.</summary>
        public static string PlainName(string name)
        {
            var plain = new System.Text.StringBuilder();
            foreach (char letter in name ?? "")
                if (plain.Length < 24 && (char.IsLetterOrDigit(letter) || letter == ' ' || letter == '-')) plain.Append(letter);
            return plain.ToString().Trim();
        }
    }
}
