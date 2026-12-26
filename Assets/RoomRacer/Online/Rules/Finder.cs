using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;

namespace RoomRacer.Online
{
    /// <summary>A server that answered.</summary>
    public sealed class FoundServer
    {
        public ServerCard card;
        public string address;
        /// <summary>Its place in the list of servers on the internet, or null.</summary>
        public ServerEntry entry;
        /// <summary>The way to a headset somewhere on the internet, through a relay. Then there is no address. Or null.</summary>
        public string relay;
        /// <summary>There and back (seconds).</summary>
        public double ping;
        internal DateTime heardAt;
        internal DateTime provenAt;
        internal DateTime addressHeardAt;

        /// <summary>Seconds since its last answer.</summary>
        public double Age => (DateTime.UtcNow - heardAt).TotalSeconds;

        /// <summary>
        /// It surely said something within this time (seconds). A list in the cloud only proves that when something in it has changed
        /// since the last look. On the first look nobody knows how old it is.
        /// </summary>
        public double AgeOfProof => (DateTime.UtcNow - provenAt).TotalSeconds;

        /// <summary>It answered just now, so it is there. The list in the cloud is not read as often as a server at home is asked.</summary>
        public bool IsFresh => Age < (relay == null ? Finder.Fresh : Finder.FreshInCloud);

        /// <summary>Where players go in. A server on the internet can be behind another port than the one it knows itself.</summary>
        public int GamePort => entry != null ? entry.port : card.gamePort;

        public bool IsOnWifi => entry == null && relay == null;
        public bool FitsThisVersion => card.version == ServerCard.Version;
    }

    /// <summary>
    /// Finds games. Once a second it calls out to every device on the Wi-Fi, and asks all known servers on the internet.
    /// Many networks in offices and schools swallow calls to everybody. When nobody answers, it asks the devices one by one,
    /// and from then on it asks those that answered directly.
    /// </summary>
    public sealed class Finder : IDisposable
    {
        const int AskEvery = 1000;
        const int AskQuietlyEvery = 3000;
        const double ForgetAfter = 4.5;
        const double ForgetQuietlyAfter = 10.0;
        const double ForgetInCloudAfter = 15.0;

        // A device can have several addresses. It keeps the one that answered first, as long as that goes on answering.
        const double KeepAddressFor = 3.5;

        /// <summary>A server that is asked every second and is fine has answered within this time (seconds).</summary>
        public const double Fresh = 2.3;
        public const double FreshInCloud = 10.0;

        // For the search one by one: how many devices at most, how long the question is, and how long nobody has to have heard a
        // call before (seconds).
        const int MostSearched = 4094;
        const int ShortAsk = 220;
        const double CallsWorkFor = 30.0;

        // A device that had a game stays interesting for this long (seconds).
        const double RemembersFor = 120.0;

        readonly Socket socket;
        readonly Thread asking;
        readonly Thread listening;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly object door = new object();
        readonly Dictionary<ulong, FoundServer> found = new Dictionary<ulong, FoundServer>();
        readonly Dictionary<ulong, Question> questions = new Dictionary<ulong, Question>();
        readonly Dictionary<IPAddress, DateTime> neighbours = new Dictionary<IPAddress, DateTime>();
        readonly int port;
        readonly bool asksWifi;
        readonly Random dice = new Random();
        ServerEntry[] servers;
        int code;
        ulong room;
        int rounds;
        volatile HashSet<string> own = new HashSet<string>();
        DateTime callHeardAt;
        volatile bool isOver;
        volatile bool isQuiet;

        struct Question
        {
            public DateTime sentAt;
            public ServerEntry entry;
            public bool isCall;
        }

        public Finder(ServerEntry[] servers = null, bool asksWifi = true, int port = FinderServer.Port)
        {
            this.servers = servers ?? Array.Empty<ServerEntry>();
            this.asksWifi = asksWifi;
            this.port = port;
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500, EnableBroadcast = true };
            SocketTools.IgnoreClosedPorts(socket);
            socket.Bind(new IPEndPoint(IPAddress.Any, 0));
            asking = new Thread(AskAll) { IsBackground = true, Name = "Room Racer Asking" };
            listening = new Thread(Listen) { IsBackground = true, Name = "Room Racer Listening" };
            asking.Start();
            listening.Start();
        }

        /// <summary>While the player is in a room it asks less often, and never all devices one by one.</summary>
        public bool IsQuiet
        {
            get => isQuiet;
            set
            {
                bool isNews = isQuiet && !value;
                isQuiet = value;
                if (isNews) wake.Set();
            }
        }

        /// <summary>The first few seconds are over, so an empty list means that there is nothing.</summary>
        public bool HasLooked => rounds > 3;

        public ServerEntry[] Servers
        {
            set
            {
                lock (door) servers = value ?? Array.Empty<ServerEntry>();
                wake.Set();
            }
        }

        /// <summary>Also asks for one room, which may be private. Zeros stop that.</summary>
        public void LookFor(int newCode, ulong newRoom = 0)
        {
            lock (door)
            {
                if (code == newCode && room == newRoom) return;
                code = newCode;
                room = newRoom;
            }
            wake.Set();
        }

        /// <summary>The code and the room that are wanted right now, or zeros.</summary>
        public (int code, ulong room) Wanted
        {
            get
            {
                lock (door) return (code, room);
            }
        }

        /// <summary>
        /// Somebody else found this one, in the list in the cloud. The list goes on showing a headset for a while after it is gone,
        /// so it counts how long ago the headset itself said something, and how long ago that is sure (seconds).
        /// </summary>
        public void Hear(ServerCard card, string relay, double ping, double age = 0.0, double ageOfProof = 0.0)
        {
            const double LongAgo = 3600.0;
            DateTime now = DateTime.UtcNow;
            var server = new FoundServer { card = card, address = "", relay = relay, ping = ping, heardAt = now.AddSeconds(-age), provenAt = now.AddSeconds(-Math.Min(ageOfProof, LongAgo)) };
            lock (door) found[card.id] = server;
        }

        /// <summary>This one is gone, so nobody should go there any more.</summary>
        public void Forget(ulong server)
        {
            lock (door) found.Remove(server);
        }

        /// <summary>These devices on the Wi-Fi may be the next server, so they are asked directly.</summary>
        public void AskAlso(IEnumerable<string> addresses)
        {
            lock (door)
                foreach (string one in addresses)
                    if (IPAddress.TryParse(one, out IPAddress address)) neighbours[address] = DateTime.UtcNow;
        }

        /// <summary>Everybody who answered lately, the nearest first.</summary>
        public List<FoundServer> Found()
        {
            var list = new List<FoundServer>();
            lock (door)
            {
                foreach (FoundServer server in found.Values)
                    if (server.Age < (server.relay != null ? ForgetInCloudAfter : IsQuiet ? ForgetQuietlyAfter : ForgetAfter)) list.Add(server);
            }
            list.Sort((a, b) => a.ping.CompareTo(b.ping));
            return list;
        }

        /// <summary>
        /// The server that has this room. Two can have it for a moment, when a player lost the way to a server that was fine. Then
        /// the one with more players is right.
        /// </summary>
        /// <param name="isWorthATry">Leaves out servers that nobody should go to. Null takes all.</param>
        public FoundServer FindRoom(int wantedCode, ulong wantedRoom, out RoomCard card, bool onlyFresh = false, Predicate<FoundServer> isWorthATry = null)
        {
            card = default;
            FoundServer best = null;
            foreach (FoundServer server in Found().FindAll(isWorthATry ?? (one => true)))
                foreach (RoomCard one in server.card.rooms)
                {
                    if (!(wantedCode != 0 && one.code == wantedCode || wantedRoom != 0 && one.id == wantedRoom) || onlyFresh && !server.IsFresh) continue;
                    if (best != null && !one.IsRightBefore(card)) continue;
                    best = server;
                    card = one;
                }
            return best;
        }

        void AskAll()
        {
            while (!isOver)
            {
                try
                {
                    AskOnce();
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                rounds++;
                wake.WaitOne(IsQuiet ? AskQuietlyEvery : AskEvery);
            }
        }

        void AskOnce()
        {
            ServerEntry[] known;
            int wantedCode;
            ulong wantedRoom;
            lock (door)
            {
                known = servers;
                wantedCode = code;
                wantedRoom = room;
                foreach (ulong old in new List<ulong>(questions.Keys))
                    if ((DateTime.UtcNow - questions[old].sentAt).TotalSeconds > 6.0) questions.Remove(old);
            }
            foreach (ServerEntry server in known)
            {
                IPAddress address = server.Resolve();
                if (address != null) Ask(address, server.port - 1, server, wantedCode, wantedRoom);
            }
            if (!asksWifi) return;
            List<HomeNet> nets = SocketTools.HomeNets();
            var mine = new HashSet<string>();
            foreach (HomeNet net in nets) mine.Add(HomeNet.Address(net.own).ToString());
            own = mine;
            Ask(IPAddress.Broadcast, port, null, wantedCode, wantedRoom, true);
            foreach (HomeNet net in nets) Ask(HomeNet.Address(net.Last), port, null, wantedCode, wantedRoom, true);
            List<IPAddress> near;
            bool callsWork;
            lock (door)
            {
                foreach (IPAddress old in new List<IPAddress>(neighbours.Keys))
                    if ((DateTime.UtcNow - neighbours[old]).TotalSeconds > RemembersFor) neighbours.Remove(old);
                near = new List<IPAddress>(neighbours.Keys);
                callsWork = (DateTime.UtcNow - callHeardAt).TotalSeconds < CallsWorkFor;
            }
            foreach (IPAddress one in near) Ask(one, port, null, wantedCode, wantedRoom);
            if (callsWork || IsQuiet || nets.Count == 0 || rounds % 25 != 2 && rounds != 8) return;
            Search(nets[0], wantedCode, wantedRoom);
        }

        // One by one, the nearest numbers first. A big network takes a few seconds.
        void Search(HomeNet net, int wantedCode, ulong wantedRoom)
        {
            int sent = 0;
            for (int i = 2; i / 2 <= net.Last - net.First && sent < MostSearched && !isOver; i++)
            {
                long at = net.own + (i % 2 == 0 ? 1L : -1L) * (i / 2);
                if (at <= net.First || at >= net.Last) continue;
                Ask(HomeNet.Address((uint)at), port, null, wantedCode, wantedRoom, false, ShortAsk);
                if (++sent % 16 == 0) Thread.Sleep(15);
            }
        }

        void Ask(IPAddress address, int askPort, ServerEntry entry, int wantedCode, ulong wantedRoom, bool isCall = false, int length = FinderPackets.AskLength)
        {
            // With a code, two questions: one for the open rooms and one for that room.
            bool wantsOne = wantedCode != 0 || wantedRoom != 0;
            for (int i = wantsOne ? 0 : 1; i < (wantsOne && length < FinderPackets.AskLength ? 1 : 2); i++)
            {
                ulong question;
                lock (door)
                {
                    question = (ulong)dice.Next() << 32 | (uint)dice.Next();
                    questions[question] = new Question { sentAt = DateTime.UtcNow, entry = entry, isCall = isCall };
                }
                try
                {
                    socket.SendTo(i == 0 ? FinderPackets.Ask(question, wantedCode, wantedRoom, length) : FinderPackets.Ask(question, 0, 0, length), new IPEndPoint(address, askPort));
                }
                catch (SocketException)
                {
                    // No network, or this address can't be reached. The next round tries again.
                }
            }
        }

        void Listen()
        {
            var bytes = new byte[2048];
            while (!isOver)
            {
                EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    int length = socket.ReceiveFrom(bytes, ref sender);
                    if (FinderPackets.ReadAnswer(bytes, length, out ulong question, out ServerCard card)) Keep(card, question, ((IPEndPoint)sender).Address);
                }
                catch (SocketException error)
                {
                    if (error.SocketErrorCode != SocketError.TimedOut) Thread.Sleep(20);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }

        void Keep(ServerCard card, ulong question, IPAddress address)
        {
            lock (door)
            {
                // An answer to something that nobody asked is not trusted.
                if (!questions.TryGetValue(question, out Question asked)) return;
                double ping = (DateTime.UtcNow - asked.sentAt).TotalSeconds;
                string from = address.ToString();
                DateTime fromAt = DateTime.UtcNow;
                if (asked.entry == null)
                {
                    neighbours[address] = fromAt;
                    if (asked.isCall && !own.Contains(from)) callHeardAt = fromAt;
                }
                if (found.TryGetValue(card.id, out FoundServer known))
                {
                    if (known.address != from && (DateTime.UtcNow - known.addressHeardAt).TotalSeconds < KeepAddressFor)
                    {
                        from = known.address;
                        fromAt = known.addressHeardAt;
                    }
                    // One answer has the open rooms, the other the private one. Together they are the newest list.
                    foreach (RoomCard old in known.card.rooms)
                        if (known.Age < 0.4 && !card.rooms.Exists(one => one.id == old.id)) card.rooms.Add(old);
                    ping = Math.Min(ping, known.ping * 0.9 + ping * 0.1);
                }
                DateTime now = DateTime.UtcNow;
                found[card.id] = new FoundServer { card = card, address = from, addressHeardAt = fromAt, entry = asked.entry, ping = ping, heardAt = now, provenAt = now };
            }
        }

        public void Dispose()
        {
            isOver = true;
            wake.Set();
            socket.Close();
        }
    }

    public static class SocketTools
    {
        /// <summary>
        /// On Windows a message to a program that is gone makes the next read fail. This switches that off, there and only there.
        /// </summary>
        public static void IgnoreClosedPorts(Socket socket)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            const int ReportClosedPorts = -1744830452;
            try
            {
                socket.IOControl(ReportClosedPorts, new byte[4], null);
            }
            catch (Exception)
            {
                // Then a failed read is simply done again.
            }
        }

        /// <summary>
        /// How many bits of an address say which network it is, if the system told somebody. 0 means that nobody knows.
        /// </summary>
        public static int KnownPrefix { get; set; }

        /// <summary>The networks this device is in, first the one that leads to the others.</summary>
        public static List<HomeNet> HomeNets()
        {
            var list = new List<HomeNet>();
            void Add(IPAddress address, int prefix)
            {
                if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) return;
                byte[] part = address.GetAddressBytes();

                // 169.254 means that there is no network after all.
                if (part[0] == 169 || part[0] == 0) return;
                uint number = (uint)(part[0] << 24 | part[1] << 16 | part[2] << 8 | part[3]);
                int at = list.FindIndex(one => one.own == number);
                var net = new HomeNet { own = number, prefix = prefix >= 8 && prefix <= 30 ? prefix : KnownPrefix >= 8 && KnownPrefix <= 30 ? KnownPrefix : 24 };
                if (at < 0) list.Add(net);
                else if (prefix > 0) list[at] = net;
            }
            try
            {
                // Nothing is sent here. It only asks the system which address it would use.
                using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    probe.Connect("10.255.255.255", 1);
                    Add(((IPEndPoint)probe.LocalEndPoint).Address, 0);
                }
            }
            catch (SocketException)
            {
            }
            try
            {
                foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation one in card.GetIPProperties().UnicastAddresses) Add(one.Address, PrefixOf(one));
                }
            }
            catch (Exception)
            {
                // Not every system lets an app see this. The first way is enough at home.
            }
            return list;
        }

        static int PrefixOf(UnicastIPAddressInformation one)
        {
            try
            {
                int bits = 0;
                foreach (byte part in one.IPv4Mask.GetAddressBytes())
                    for (int bit = 128; bit > 0; bit >>= 1)
                        if ((part & bit) != 0) bits++;
                return bits;
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }

    /// <summary>One of this device's own addresses, and the network around it.</summary>
    public struct HomeNet
    {
        public uint own;
        public int prefix;

        uint Mask => uint.MaxValue << (32 - prefix);

        /// <summary>The first and the last number don't belong to any device. The last one means everybody.</summary>
        public uint First => own & Mask;
        public uint Last => own | ~Mask;

        public static IPAddress Address(uint number) => new IPAddress(new[] { (byte)(number >> 24), (byte)(number >> 16), (byte)(number >> 8), (byte)number });
    }
}
