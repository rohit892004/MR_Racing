using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>What kind of server this is.</summary>
    public sealed class ServerPlan
    {
        public ServerKind kind = ServerKind.Headset;
        public string name = "Room Racer";
        /// <summary>1 to 9 on the internet, 0 at home.</summary>
        public int digit;
        public int port = ServerList.UsualPort;
        /// <summary>127.0.0.1 only lets in programs on the same computer.</summary>
        public string listensOn = "0.0.0.0";
        public int mostRooms = 1;
        /// <summary>Digits of the servers that take over when this one goes down.</summary>
        public byte[] next = new byte[0];
        /// <summary>All servers on the internet. This one looks after the others, and takes over a room only when its server is gone.</summary>
        public ServerEntry[] others = new ServerEntry[0];
        /// <summary>All servers of one owner know this. It never leaves them.</summary>
        public string secret;
        public string certificate;
        public string certificateKey;
        /// <summary>How the others get here through a relay, or null.</summary>
        public RelayPlace relay;
        /// <summary>Which devices may go on with a room they saved. At home everybody may.</summary>
        public bool TrustsEverybody => kind != ServerKind.Internet;
    }

    /// <summary>
    /// The server. It decides everything that counts: who is in which room, when a race starts, how far every car has come
    /// and who has won. The same one runs in a headset, on a computer in the house and in a data center.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10)]
    [AddComponentMenu("")]
    public sealed class RoomServer : MonoBehaviour, IRoomDesk
    {
        const float CarsEvery = 0.05f;
        const float SaveEvery = 1.5f;
        const float TellEvery = 0.5f;

        // Every headset says something twice a second. One that is silent for this long doesn't count (seconds).
        const double StillThere = 3.0;

        // So long between two pictures means that this device slept. What came in meanwhile is old, and is read right after that.
        const double SleptFor = 2.5;
        const double OldPost = 0.5;

        // Older than this, a saved room is not worth going on with (seconds).
        const float OldestSaved = 120f;

        // More messages in a second than any headset sends.
        const int MostMessages = 150;
        const int MostTries = 12;

        sealed class Open
        {
            public Room room;
            public RoomLink link;
            public int version = -1;
            public RoomPhase phase;
            public float saveAt;
            public readonly CarsPacket cars = new CarsPacket { seats = new byte[Room.MostPlayers], cars = new PackedCar[Room.MostPlayers] };
        }

        sealed class Device
        {
            public Open open;
            public Seat seat;
            public int messages;
            public int tries;

            /// <summary>When it said something the last time (this device's seconds).</summary>
            public double heardAt;
        }

        readonly Dictionary<ulong, Device> devices = new Dictionary<ulong, Device>();
        readonly Dictionary<Room, Open> opens = new Dictionary<Room, Open>();
        readonly List<ulong> players = new List<ulong>();
        OnlineSettings settings;
        Wire wire;
        ServerPlan plan;
        RoomHouse house;
        FinderServer finder;
        Finder watch;
        Desk desk;
        ulong id;
        DateTime updatedAt = DateTime.UtcNow;
        double awakeSince = double.NegativeInfinity;
        float carsAt;
        float tellAt;
        float countAt;
        bool isClosing;
        readonly System.Diagnostics.Stopwatch open = System.Diagnostics.Stopwatch.StartNew();

        public ServerPlan Plan => plan;

        /// <summary>Seconds since it opened.</summary>
        public double Age => open.Elapsed.TotalSeconds;
        public RoomHouse House => house;
        public int DeviceCount => devices.Count;
        public ulong Id => id;

        /// <summary>For the server's own diary.</summary>
        public Action<string> Log { get; set; } = text => { };

        /// <summary>The seat of the player whose headset this is, or -1.</summary>
        public int HostSeat { get; set; } = -1;

        static double Clock => Time.realtimeSinceStartupAsDouble;

        double TimeIn(Open open) => RoomHouse.TimeIn(open.room, Clock);

        /// <summary>Opens a server on this device, or gives null when no port is free.</summary>
        public static RoomServer Launch(OnlineSettings settings, Wire wire, ServerPlan plan, bool plays)
        {
            // At home another game may sit on the usual port. Netcode needs a moment after a failed start, so this looks before.
            if (plan.kind == ServerKind.Headset || plan.kind == ServerKind.Computer)
                for (int i = 1; i < 5 && IsTaken(plan); i++) plan.port += 2;
            wire.MostDevices = plan.mostRooms * Room.MostPlayers + 16;
            var server = new GameObject("Room Server").AddComponent<RoomServer>();
            server.settings = settings;
            server.wire = wire;
            server.plan = plan;
            if (server.Begin(plays)) return server;
            Destroy(server.gameObject);
            return null;
        }

        static bool IsTaken(ServerPlan plan)
        {
            try
            {
                using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ExclusiveAddressUse = true };
                probe.Bind(new IPEndPoint(IPAddress.Parse(plan.listensOn), plan.port));
                return false;
            }
            catch (SocketException)
            {
                return true;
            }
        }

        bool Begin(bool plays)
        {
            house = new RoomHouse(plan.digit, plan.mostRooms, settings.Limits);
            house.Opened += OnOpened;
            house.Closed += OnClosed;
            wire.CameIn += OnCameIn;
            wire.WentAway += OnWentAway;
            id = PlayerKey.NewId();
            if (!(plan.relay != null ? wire.StartServer(plan.relay.Way, plays) : wire.StartServer(plan.listensOn, plan.port, plays, plan.certificate, plan.certificateKey))) return false;
            if (plays) OnCameIn(NetworkManager.ServerClientId);
            desk = NewObject(settings.desk).GetComponent<Desk>();
            desk.Asked += OnAsked;
            desk.GetComponent<NetworkObject>().Spawn();
            if (plan.kind == ServerKind.Relay)
            {
                Log($"Server '{plan.name}' is open at a relay.");
                return true;
            }
            try
            {
                finder = new FinderServer(plan.kind == ServerKind.Internet ? plan.port - 1 : FinderServer.Port, plan.listensOn);
            }
            catch (SocketException)
            {
                // Another server on this computer answers there. Friends with the address still get in.
                Log("The port for questions is taken. This server is not in any list.");
            }
            if (plan.kind == ServerKind.Headset) HomeWifi.Listen(true);
            ServerEntry[] others = Array.FindAll(plan.others, one => one.digit != plan.digit);
            if (plan.kind == ServerKind.Internet && others.Length > 0) watch = new Finder(others, false);
            Log($"Server '{plan.name}' is open on port {plan.port}.");
            return true;
        }

        void OnDestroy()
        {
            if (house == null) return;
            finder?.Dispose();
            watch?.Dispose();
            if (plan.kind == ServerKind.Relay && RelayRooms.Here != null) RelayRooms.Here.Close();
            if (plan.kind == ServerKind.Headset) HomeWifi.Listen(false);
            wire.CameIn -= OnCameIn;
            wire.WentAway -= OnWentAway;
            if (desk != null) desk.Asked -= OnAsked;
        }

        /// <summary>Tells everybody that the server closes. Their headsets then go to the next one.</summary>
        public void Close()
        {
            // Nobody comes in any more, and it isn't found any more.
            isClosing = true;
            finder?.Dispose();
            finder = null;
            if (wire.IsUp)
            {
                foreach (Open open in opens.Values) Save(open);
                foreach (ulong device in new List<ulong>(devices.Keys))
                    if (device != NetworkManager.ServerClientId) wire.TurnAway(device, Refusal.ServerCloses);
            }
            Log("The server closes.");
        }

        static GameObject NewObject(NetworkObject prefab)
        {
            GameObject made = Instantiate(prefab.gameObject);
            DontDestroyOnLoad(made);
            return made;
        }

        // ---- devices come and go

        void OnCameIn(ulong device)
        {
            if (!devices.ContainsKey(device)) devices[device] = new Device();
        }

        void OnWentAway(ulong device)
        {
            if (!devices.TryGetValue(device, out Device gone)) return;
            devices.Remove(device);
            if (gone.seat == null || gone.seat.connection != device) return;
            gone.open.room.Lose(gone.seat, TimeIn(gone.open));
            Log($"{gone.seat.sheet.Label} lost the connection to room {gone.open.room.Sheet.code}.");
        }

        void OnAsked(ulong device, byte[] bytes)
        {
            if (!devices.TryGetValue(device, out Device asking)) return;
            RpcParams back = desk.RpcTarget.Single(device, RpcTargetUse.Temp);
            if (++asking.tries > MostTries)
            {
                // Somebody is trying out codes.
                wire.TurnAway(device, Refusal.TooManyTries);
                return;
            }
            if (isClosing && device != NetworkManager.ServerClientId)
            {
                wire.TurnAway(device, Refusal.ServerCloses);
                return;
            }
            EnterLetter letter = bytes != null && bytes.Length < 1500 ? EnterLetter.Read(bytes) : null;
            if (letter == null)
            {
                desk.AnswerRpc(Refusal.NotAllowed, 0, Desk.NoSeat, back);
                return;
            }
            if (letter.room == 0)
            {
                // With only a code, the player can't show the right proof yet. First it hears which room that is.
                Room named = house.FindCode(letter.code);
                desk.AnswerRpc(named == null ? Refusal.NoSuchRoom : Refusal.None, named == null ? 0 : named.Sheet.id, Desk.NoSeat, back);
                return;
            }
            Refusal refusal = Enter(device, asking, letter);
            desk.AnswerRpc(refusal, letter.room, refusal == Refusal.None ? (byte)asking.seat.Number : Desk.NoSeat, back);
        }

        Refusal Enter(ulong device, Device asking, EnterLetter letter)
        {
            Room room = house.Find(letter.room);
            if (letter.saved != null) room = GoOnWith(letter) ?? room;
            if (room == null && letter.opens)
            {
                Refusal closed = house.Open(letter.room, letter.plan, Clock, out room);
                if (closed != Refusal.None) return closed;
            }
            if (room == null) return Refusal.NoSuchRoom;
            Open open = opens[room];
            if (asking.open != null && asking.open != open) Leave(device, asking);
            Refusal refusal = room.Join(letter.proof, letter.name, letter.pad, device, TimeIn(open), out Seat seat);
            if (refusal != Refusal.None) return refusal;

            // The same player on an old connection: that one is over.
            foreach (KeyValuePair<ulong, Device> other in devices)
            {
                if (other.Value.seat != seat || other.Key == device) continue;
                other.Value.seat = null;
                other.Value.open = null;
                wire.TurnAway(other.Key, Refusal.PlayingSomewhereElse);
                break;
            }
            asking.open = open;
            asking.seat = seat;
            asking.tries = 0;
            asking.heardAt = Clock;
            if (device != NetworkManager.ServerClientId && !open.link.NetworkObject.IsNetworkVisibleTo(device)) open.link.NetworkObject.NetworkShow(device);
            open.saveAt = Time.unscaledTime + 0.3f;
            Log($"{seat.sheet.Label} is in room {room.Sheet.code}, seat {seat.Number}.");
            return Refusal.None;
        }

        /// <summary>Nobody has to wait for the player of this seat any more.</summary>
        public void Free(ulong id, int seat)
        {
            Room room = house.Find(id);
            if (room != null) room.Free(seat, TimeIn(opens[room]));
        }

        // A room whose server is gone. The players bring it along.
        Room GoOnWith(EnterLetter letter)
        {
            if (!plan.TrustsEverybody && !IsSealed(letter)) return null;

            // A player can lose the way to a server that is fine for everybody else. Then the room stays there.
            if (watch != null && letter.savedBy != 0 && watch.Found().Exists(one => one.entry.digit == letter.savedBy && one.Age < Finder.Fresh))
            {
                Log($"Room {letter.room:x} stays on server {letter.savedBy}, which is fine.");
                return null;
            }
            if (letter.savedAgo < 0f || letter.savedAgo > OldestSaved) return null;
            Room room = Room.Restore(letter.saved, letter.savedAgo, out double now);
            if (room == null || room.Sheet.id != letter.room || !house.Adopt(room, now, Clock)) return null;
            Log($"Goes on with room {room.Sheet.code} from another server.");
            return room;
        }

        void Leave(ulong device, Device leaving)
        {
            if (leaving.seat == null) return;
            Open open = leaving.open;
            open.room.Leave(leaving.seat, TimeIn(open));
            leaving.seat = null;
            leaving.open = null;
            if (device != NetworkManager.ServerClientId && open.link != null && open.link.NetworkObject.IsNetworkVisibleTo(device)) open.link.NetworkObject.NetworkHide(device);
        }

        // ---- rooms open and close

        void OnOpened(Room room)
        {
            var open = new Open { room = room, link = NewObject(settings.room).GetComponent<RoomLink>(), phase = room.Sheet.phase };
            opens.Add(room, open);
            open.link.Server = this;
            NetworkObject link = open.link.NetworkObject;
            link.SpawnWithObservers = false;
            link.CheckObjectVisibility = device => devices.TryGetValue(device, out Device one) && one.open == open;
            Tell(open);
            link.Spawn();
            room.SparkCaught += (spark, seat) => open.link.SparkRpc((ushort)spark, (byte)seat.Number, Players(open));
            room.CarCorrected += seat => open.link.CorrectRpc(seat.Way, open.link.RpcTarget.Single(seat.connection, RpcTargetUse.Temp));
            Log($"Room {room.Sheet.code} is open. Rooms: {opens.Count}.");
        }

        void OnClosed(Room room)
        {
            if (!opens.TryGetValue(room, out Open open)) return;
            opens.Remove(room);
            foreach (Device device in devices.Values)
            {
                if (device.open != open) continue;
                device.open = null;
                device.seat = null;
            }
            if (open.link != null && open.link.IsSpawned) open.link.NetworkObject.Despawn();
            Log($"Room {room.Sheet.code} is closed. Rooms: {opens.Count}.");
        }

        RpcParams Players(Open open)
        {
            players.Clear();
            foreach (Seat seat in open.room.Seats)
                if (seat.sheet.isConnected) players.Add(seat.connection);
            return open.link.RpcTarget.Group(players, RpcTargetUse.Temp);
        }

        // ---- every frame

        void Update()
        {
            if (!wire.IsServer) return;

            // The device's own clock can stand still while it sleeps. The time of day doesn't.
            DateTime now = DateTime.UtcNow;
            if ((now - updatedAt).TotalSeconds > SleptFor) awakeSince = Clock;
            updatedAt = now;
            house.Tick(Clock);
            float time = Time.unscaledTime;
            bool sendsCars = time >= carsAt;
            if (sendsCars) carsAt = Mathf.Max(carsAt + CarsEvery, time);
            foreach (Open open in opens.Values)
            {
                if (open.room.Version != open.version) Tell(open);
                if (sendsCars) SendCars(open);
                if (open.phase != open.room.Sheet.phase || time >= open.saveAt) Save(open);
            }
            if (time >= tellAt)
            {
                tellAt = time + TellEvery;
                TellFinder();
            }
            if (time < countAt) return;
            countAt = time + 1f;
            foreach (Device device in devices.Values) device.messages = 0;
        }

        void Tell(Open open)
        {
            open.version = open.room.Version;
            open.link.sheet.Send(open.room.Sheet);
        }

        void SendCars(Open open)
        {
            CarsPacket cars = open.cars;
            cars.count = 0;
            double now = TimeIn(open);
            foreach (Seat seat in open.room.Seats)
            {
                if (!open.room.CarOf(seat, now, out PackedCar car)) continue;
                cars.seats[cars.count] = (byte)seat.Number;
                cars.cars[cars.count++] = car;
            }
            if (cars.count > 0) open.link.CarsRpc(cars, Players(open));
        }

        void Save(Open open)
        {
            open.phase = open.room.Sheet.phase;
            open.saveAt = Time.unscaledTime + SaveEvery;
            byte[] room = open.room.Save(TimeIn(open));
            var saved = new SavedRoom { room = room, hostSeat = HostSeat, by = (byte)plan.digit, homes = Homes(open), next = plan.next, seal = Seal(room) };
            open.link.SavedRpc(saved.Write(), Players(open));
        }

        string[] Homes(Open open)
        {
            var homes = new List<string>();
            if (plan.kind == ServerKind.Headset || plan.kind == ServerKind.Computer)
                foreach (KeyValuePair<ulong, Device> one in devices)
                {
                    if (one.Value.open != open || one.Key == NetworkManager.ServerClientId || homes.Count >= Room.MostPlayers) continue;
                    string home = wire.AddressOf(one.Key);
                    if (home.Length > 0) homes.Add(home);
                }
            return homes.ToArray();
        }

        /// <summary>
        /// What the others are told about a room. Only players who say something count. After this headset slept, the others may
        /// have gone on without it, and its connections don't show that yet.
        /// </summary>
        public RoomCard CardOf(Room room)
        {
            var card = new RoomCard(room);
            card.players = 0;
            double since = Math.Max(Clock - StillThere, awakeSince + OldPost);
            foreach (Seat seat in room.Seats)
            {
                if (!seat.sheet.isConnected) continue;
                if (seat.connection == NetworkManager.ServerClientId || devices.TryGetValue(seat.connection, out Device one) && one.heardAt > since) card.players++;
            }
            return card;
        }

        void TellFinder()
        {
            if (isClosing || finder == null && plan.relay == null) return;
            var card = new ServerCard { id = id, kind = plan.kind, gamePort = plan.port, name = plan.name, load = (byte)(100 * house.Rooms.Count / Mathf.Max(plan.mostRooms, 1)) };
            foreach (Room room in house.Rooms) card.rooms.Add(CardOf(room));

            // Rooms that wait for players come first, in case not all of them fit into the answer.
            card.rooms.Sort((a, b) => a.phase != b.phase ? a.phase.CompareTo(b.phase) : b.players.CompareTo(a.players));
            finder?.Say(card);
            if (plan.relay != null && RelayRooms.Here != null) RelayRooms.Here.Tell(card, plan.relay.Code);
        }

        // ---- the seal

        // It says when it was made, so nobody can go back to an old race later.
        byte[] Seal(byte[] room) => plan.TrustsEverybody || string.IsNullOrEmpty(plan.secret) ? null : Seal(room, UnixSeconds());

        static long UnixSeconds() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        byte[] Seal(byte[] room, long second)
        {
            var to = new ByteWriter();
            to.ULong((ulong)second);
            byte[] when = to.ToArray();
            using (var maker = new HMACSHA256(Encoding.UTF8.GetBytes(plan.secret)))
            {
                var all = new byte[when.Length + room.Length];
                when.CopyTo(all, 0);
                room.CopyTo(all, when.Length);
                byte[] sign = maker.ComputeHash(all);
                var seal = new byte[when.Length + sign.Length];
                when.CopyTo(seal, 0);
                sign.CopyTo(seal, when.Length);
                return seal;
            }
        }

        bool IsSealed(EnterLetter letter)
        {
            if (string.IsNullOrEmpty(plan.secret) || letter.seal == null || letter.seal.Length != 40) return false;
            long second = (long)new ByteReader(letter.seal).ULong();
            long age = UnixSeconds() - second;
            if (age < -30 || age > OldestSaved || !PlayerKey.Same(letter.seal, Seal(letter.saved, second))) return false;

            // The server's own clock counts, not what the headset says.
            letter.savedAgo = Mathf.Max(0f, age);
            return true;
        }

        // ---- what the players ask for in their room

        bool Find(RoomLink link, ulong device, out Device found)
        {
            if (!devices.TryGetValue(device, out found) || found.open == null || found.open.link != link || found.seat == null) return false;
            found.heardAt = Clock;
            return ++found.messages <= MostMessages;
        }

        void IRoomDesk.OnCar(RoomLink link, ulong device, PackedCar car)
        {
            if (Find(link, device, out Device one)) one.open.room.Report(one.seat, car, TimeIn(one.open));
        }

        void IRoomDesk.OnTime(RoomLink link, ulong device, double sentAt, float trip)
        {
            if (!Find(link, device, out Device one)) return;
            link.TimeAnswerRpc(sentAt, TimeIn(one.open), link.RpcTarget.Single(device, RpcTargetUse.Temp));
            if (trip > 0f) one.open.room.SetPing(one.seat, trip);
        }

        void IRoomDesk.OnReady(RoomLink link, ulong device, bool isReady)
        {
            if (Find(link, device, out Device one)) one.open.room.SetReady(one.seat, isReady);
        }

        void IRoomDesk.OnPlan(RoomLink link, ulong device, byte[] bytes)
        {
            if (!Find(link, device, out Device one) || bytes == null || bytes.Length > 32) return;
            var from = new ByteReader(bytes);
            RoomPlan wanted = RoomPlan.Read(from);
            if (!from.IsBroken) one.open.room.SetPlan(one.seat, wanted);
        }

        void IRoomDesk.OnStartNow(RoomLink link, ulong device)
        {
            if (Find(link, device, out Device one)) one.open.room.StartNow(one.seat, TimeIn(one.open));
        }

        void IRoomDesk.OnStartLine(RoomLink link, ulong device, bool isSet)
        {
            if (Find(link, device, out Device one)) one.open.room.SetOnStart(one.seat, isSet);
        }

        void IRoomDesk.OnCatch(RoomLink link, ulong device, int spark)
        {
            if (!Find(link, device, out Device one)) return;
            if (!one.open.room.CatchSpark(one.seat, spark, TimeIn(one.open))) link.NoSparkRpc((ushort)spark, link.RpcTarget.Single(device, RpcTargetUse.Temp));
        }

        void IRoomDesk.OnPad(RoomLink link, ulong device, byte pad)
        {
            if (Find(link, device, out Device one) && Enum.IsDefined(typeof(PadKind), pad)) one.open.room.SetPad(one.seat, (PadKind)pad);
        }

        void IRoomDesk.OnLeave(RoomLink link, ulong device)
        {
            if (!Find(link, device, out Device one)) return;
            Log($"{one.seat.sheet.Label} left room {one.open.room.Sheet.code}.");
            Leave(device, one);
        }
    }
}
