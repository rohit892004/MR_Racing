using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace RoomRacer.Online
{
    public enum LinkState
    {
        /// <summary>In no room.</summary>
        Alone,
        Connecting,
        InRoom,
        /// <summary>The connection broke. It tries to get back into the room by itself.</summary>
        ComingBack,
    }

    /// <summary>
    /// The player's side. It goes into a room and stays in it: when the connection breaks it comes back, and when the
    /// server is gone it follows the room to the next one, or becomes the server itself.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class RoomClient : MonoBehaviour
    {
        // All these are seconds.
        const float ReportEvery = 0.05f;
        const float AskTimeEvery = 0.5f;
        const float LongestTry = 7f;
        const float LongestTryThroughRelay = 16f;
        const float SameServerFirst = 3f;
        const float SameHeadsetFirst = 4f;
        const float OthersFirst = 3.5f;
        const float NextInLineAfter = 2.5f;
        const float NextInLineThroughRelay = 4f;
        const float GivesUpAfter = 60f;
        const float LongestLeave = 0.4f;

        OnlineSettings settings;
        Wire wire;
        Finder finder;
        PlayerKey key;
        RoomServer server;
        RoomLink link;
        readonly RoomClock clock = new RoomClock();
        readonly CarTrail[] trails = new CarTrail[Room.MostPlayers];

        // Where the room is, and how to get into it.
        EnterLetter letter;
        ServerEntry entry;
        string address;
        int port;
        bool isSecure;
        string relay;
        ulong serverId;
        RelayPlace place;
        bool hasAsked;
        bool wantsToConnect;
        bool becomesServer;
        bool isLeaving;
        bool saidGoodbye;
        bool hadRoom;
        int leftSeat = -1;
        int seatBefore;
        int sheetVersion;
        float heardAt;
        float triedSince;
        DateTime updatedAt = DateTime.UtcNow;
        bool sleptTooLong;
        float lostSince;
        float brokeAt;
        float reportAt;
        float askTimeAt;
        float leaveBy;
        float serverAgainAt;
        int triedNext;
        SavedRoom saved;
        double savedAt;
        PadKind pad;

        // Servers that couldn't be reached since the connection broke, and when that was. Only one that has said something since
        // then is worth another try.
        readonly Dictionary<ulong, float> triedInVain = new Dictionary<ulong, float>();

        public LinkState State { get; private set; }

        /// <summary>Why it is alone again. None if the player wanted that.</summary>
        public Refusal Problem { get; private set; }

        /// <summary>The connection broke for good, without a reason from the server.</summary>
        public bool WasLost { get; private set; }

        /// <summary>What everybody knows about the room, or null.</summary>
        public RoomSheet Sheet { get; private set; }

        /// <summary>This player's seat, or -1.</summary>
        public int MySeat { get; private set; } = -1;

        /// <summary>Which kind of server the room is on, and its city.</summary>
        public ServerKind ServerKind { get; private set; }
        public string ServerName { get; private set; } = "";
        public bool IsHost => server != null;
        public RoomServer Server => server;
        public Finder Finder => finder;
        public PlayerName Name { get; set; }

        /// <summary>The room's clock (seconds).</summary>
        public double RoomTime => clock.Now(Time.realtimeSinceStartupAsDouble);
        public double Ping => clock.Trip;

        /// <summary>Seconds without any news from the server.</summary>
        public float Silence => State == LinkState.InRoom ? Time.unscaledTime - heardAt : 0f;

        public bool IsLeader => Sheet != null && Sheet.leader == MySeat;

        /// <summary>What it does to get into a room, and why. For finding out what went wrong.</summary>
        public Action<string> Log { get; set; } = text => { };

        /// <summary>The sheet is new, or there is none any more.</summary>
        public event Action SheetChanged;
        /// <summary>The number of the spark and the seat that got it.</summary>
        public event Action<int, int> SparkCaught;
        public event Action<int> SparkRefused;
        /// <summary>The server doesn't believe where the car is. It has to go back to these metres.</summary>
        public event Action<float> CarCorrected;

        public static RoomClient Make(OnlineSettings settings, PlayerKey key, PlayerName name, ServerEntry[] servers)
        {
            var client = new GameObject("Online Player").AddComponent<RoomClient>();
            DontDestroyOnLoad(client.gameObject);
            client.settings = settings;
            client.key = key;
            client.Name = name;
            client.wire = Wire.Make(settings);
            client.wire.Broke += client.OnBroke;
            SocketTools.KnownPrefix = HomeWifi.PrefixLength();
            client.finder = new Finder(servers);
            if (RelayRooms.Here != null)
            {
                RelayRooms.Here.Log = text => client.Log(text);
                RelayRooms.Here.LookFor(client.finder);
            }
            Desk.Answered += client.OnAnswered;
            for (int i = 0; i < client.trails.Length; i++) client.trails[i] = new CarTrail();
            return client;
        }

        void OnDestroy()
        {
            Desk.Answered -= OnAnswered;
            if (RelayRooms.Here != null) RelayRooms.Here.LookFor(null);
            finder?.Dispose();
            if (wire == null) return;
            wire.Broke -= OnBroke;
            wire.Stop();
            Destroy(wire.gameObject);
        }

        // ---- into a room and out again

        /// <summary>
        /// Opens a new room on this server. Without one, this headset is the server: for everybody on the Wi-Fi, or through a
        /// relay for everybody on the internet.
        /// </summary>
        public void Open(FoundServer on, RoomPlan plan, bool isForAll = false)
        {
            letter = NewLetter(PlayerKey.NewId());
            letter.opens = true;
            letter.plan = plan;
            ServerKind = isForAll ? ServerKind.Relay : ServerKind.Headset;
            if (on != null) GoTo(on);
            else BecomeServer(null, 0f);
        }

        public void Join(FoundServer on, RoomCard room)
        {
            letter = NewLetter(room.id);
            letter.code = room.code;
            GoTo(on);
        }

        /// <summary>Goes to a server that isn't in the list, for example from a QR code.</summary>
        public void Join(string toAddress, int toPort, int code)
        {
            letter = NewLetter(0);
            letter.code = code;
            entry = null;
            relay = null;
            serverId = 0;
            address = toAddress;
            port = toPort;
            isSecure = false;
            ServerKind = ServerKind.Computer;
            ServerName = "";
            Connect();
        }

        EnterLetter NewLetter(ulong room)
        {
            Forget();
            Problem = Refusal.None;
            WasLost = false;
            return new EnterLetter { room = room, name = Name, pad = pad, proof = key.ProofFor(room) };
        }

        void GoTo(FoundServer on)
        {
            entry = on.entry;
            address = on.address;
            port = on.GamePort;
            relay = on.relay;
            serverId = on.card.id;
            isSecure = entry != null && entry.isSecure;
            ServerKind = on.card.kind;
            ServerName = entry != null ? entry.name : on.card.name;
            Log($"goes to {(relay != null ? "a relay" : $"{address}:{port}")} ({ServerName}, {ServerKind})");
            Connect();
        }

        void Connect()
        {
            if (State == LinkState.Alone) State = LinkState.Connecting;
            hasAsked = false;
            triedSince = Time.unscaledTime;
            wantsToConnect = true;
            place = AskRelay(false);
            wire.Stop();
        }

        // Every try needs a new place there. Null when the way doesn't lead through a relay.
        RelayPlace AskRelay(bool isServer)
        {
            if (ServerKind != ServerKind.Relay) return null;
            if (RelayRooms.Here != null) return isServer ? RelayRooms.Here.Open() : RelayRooms.Here.Join(relay);
            var none = new RelayPlace();
            none.Fail(Refusal.NoCloud);
            return none;
        }

        public void Leave()
        {
            if (State == LinkState.Alone) return;
            if (link != null && link.IsSpawned) link.LeaveRpc();
            if (server != null) server.Close();

            // The messages need a moment to get out.
            isLeaving = true;
            leaveBy = Time.unscaledTime + (State == LinkState.InRoom ? LongestLeave : 0f);
            State = LinkState.Alone;
            Problem = Refusal.None;
            WasLost = false;
            Forget();
        }

        void Forget()
        {
            Unlink();
            Sheet = null;
            MySeat = -1;
            saved = null;
            wantsToConnect = becomesServer = hadRoom = false;
            leftSeat = -1;
            finder.LookFor(0);
            finder.IsQuiet = false;
            foreach (CarTrail trail in trails) trail?.Clear();
            SheetChanged?.Invoke();
        }

        void Fail(Refusal why)
        {
            Log($"gives up: {why}");
            State = LinkState.Alone;
            Problem = why;
            WasLost = why == Refusal.None;
            Forget();
            if (server != null) server.Close();
            StopServer();
            wire.Stop();
        }

        void StopServer()
        {
            if (server == null) return;
            finder.Forget(server.Id);
            Destroy(server.gameObject);
            server = null;
        }

        // ---- this device as the server

        void BecomeServer(byte[] goOnWith, float ago)
        {
            Log(goOnWith == null ? "opens a room on this device" : "goes on with the room on this device");
            wire.Stop();
            State = State == LinkState.Alone ? LinkState.Connecting : State;
            becomesServer = true;
            letter.saved = goOnWith;
            letter.savedAgo = ago;
            triedSince = Time.unscaledTime;
            hasAsked = false;
            wantsToConnect = false;
            place = AskRelay(true);
        }

        void StartOwnServer()
        {
            becomesServer = false;
            var plan = new ServerPlan { kind = ServerKind, name = Name.ToString(), digit = place != null ? RelayRooms.Digit : 0, port = ServerList.UsualPort, mostRooms = 1, relay = place };
            server = place != null && place.Problem != Refusal.None ? null : RoomServer.Launch(settings, wire, plan, true);
            if (server == null)
            {
                Log(place != null ? $"no relay: {place.Problem}" : "no port is free");
                serverAgainAt = Time.unscaledTime + 3f;
                if (State != LinkState.ComingBack) Fail(place != null ? Refusal.NoCloud : Refusal.NotAllowed);
                return;
            }
            server.Log = Log;
            Log(place != null ? "is a server at a relay" : $"is a server on port {server.Plan.port}");
            entry = null;
            relay = place?.Code;
            serverId = server.Id;
            address = "127.0.0.1";
            port = server.Plan.port;
            ServerName = plan.name;
        }

        // ---- every frame

        void Update()
        {
            float time = Time.unscaledTime;
            clock.Tick(Time.unscaledDeltaTime);

            // The server doesn't wait longer than this for a silent headset. After such a sleep the connection is over, although
            // nothing here says so yet. The device's own clock can stand still in the meantime, but the time of day doesn't.
            DateTime now = DateTime.UtcNow;
            bool wokeUp = (now - updatedAt).TotalSeconds > Wire.BrokenAfter * 0.001 + 0.2;
            updatedAt = now;
            if (wokeUp)
            {
                // The time of this picture can still be from before the sleep.
                sleptTooLong = true;
                return;
            }
            if (sleptTooLong && State == LinkState.InRoom && server == null)
            {
                Log("slept too long for the connection");
                BreakOff();
            }
            sleptTooLong = false;
            if (isLeaving)
            {
                if (time < leaveBy) return;
                isLeaving = false;
                StopServer();
                wire.Stop();
            }
            if (State == LinkState.Alone) return;
            bool hasWay = wire.IsFree && (place == null || place.IsDone);
            if (becomesServer && hasWay) StartOwnServer();
            if (wantsToConnect && hasWay)
            {
                wantsToConnect = false;
                if (place == null) wire.StartPlayer(address, port, isSecure && entry != null ? entry.host : null);
                else if (place.Problem == Refusal.None) wire.StartPlayer(place.Way);
                else OnNoPlace(place.Problem);
            }

            // In the moment when a connection breaks, the old desk is still there for one more picture. It would never answer.
            if (!hasAsked && wire.IsUp && Desk.Here != null && Desk.Here.IsSpawned && (server != null || wire.IsConnected)) Ask();
            if (link == null) FindLink();
            if (State == LinkState.InRoom) StayInRoom(time);
            else if (State == LinkState.ComingBack) ComeBack(time);
            else if (time - triedSince > (place == null ? LongestTry : LongestTryThroughRelay)) Fail(Refusal.None);
        }

        void OnNoPlace(Refusal why)
        {
            Log($"no way through the relay: {why}");
            if (State == LinkState.Connecting)
            {
                Fail(why);
                return;
            }
            triedInVain[serverId] = Time.unscaledTime;

            // The relay has already forgotten that headset, so it is really gone.
            if (why == Refusal.NoSuchRoom) saidGoodbye = true;
        }

        void Ask()
        {
            hasAsked = true;
            letter.name = Name;
            letter.pad = pad;
            Desk.Here.EnterRpc(letter.Write());
        }

        void OnAnswered(Refusal refusal, ulong room, int seat)
        {
            if (letter == null || State == LinkState.Alone) return;
            if (refusal != Refusal.None || seat != Desk.NoSeat) Log(refusal == Refusal.None ? $"has seat {seat}" : $"is refused: {refusal}");
            if (refusal == Refusal.None && seat == Desk.NoSeat)
            {
                // Now it is known which room the code means, so the right proof can be made.
                if (letter.room != 0) return;
                letter.room = room;
                letter.proof = key.ProofFor(room);
                Ask();
                return;
            }
            if (refusal != Refusal.None)
            {
                if (State == LinkState.ComingBack && refusal == Refusal.NoSuchRoom) wire.Stop();
                else Fail(refusal);
                return;
            }
            letter.room = room;
            letter.opens = false;
            letter.saved = null;
            MySeat = seat;
            if (server != null) server.HostSeat = seat;
        }

        void FindLink()
        {
            if (MySeat < 0 || letter == null) return;
            foreach (RoomLink one in RoomLink.Here)
            {
                if (!one.sheet.IsThere || one.sheet.Sheet.id != letter.room) continue;
                Link(one);
                return;
            }
        }

        void Link(RoomLink to)
        {
            link = to;
            Sheet = link.sheet.Sheet;
            sheetVersion = 0;
            letter.code = Sheet.code;
            if (State == LinkState.ComingBack) clock.AskAgain();
            else clock.Forget();
            if (server != null) clock.Set(Time.realtimeSinceStartupAsDouble, RoomHouse.TimeIn(server.House.Find(Sheet.id), Time.realtimeSinceStartupAsDouble));
            link.CarsCame += OnCars;
            link.TimeCame += OnTime;
            link.SparkCaught += OnSpark;
            link.SparkRefused += OnSparkRefused;
            link.CarCorrected += OnCorrected;
            link.Saved += OnSaved;
            State = LinkState.InRoom;
            saidGoodbye = hadRoom = false;
            if (server != null && leftSeat >= 0) server.Free(Sheet.id, leftSeat);
            leftSeat = -1;
            heardAt = Time.unscaledTime;
            askTimeAt = 0f;
            finder.LookFor(0, Sheet.id);
            finder.IsQuiet = true;
        }

        void Unlink()
        {
            if (link == null) return;
            link.CarsCame -= OnCars;
            link.TimeCame -= OnTime;
            link.SparkCaught -= OnSpark;
            link.SparkRefused -= OnSparkRefused;
            link.CarCorrected -= OnCorrected;
            link.Saved -= OnSaved;
            link = null;
        }

        void StayInRoom(float time)
        {
            if (server != null && !wire.IsUp)
            {
                // This headset is the server, and its own way out is gone.
                OnBroke(Refusal.None);
                return;
            }
            if (link == null || !link.IsSpawned)
            {
                // The server took the room away, but the connection is fine.
                Fail(Refusal.NoSuchRoom);
                return;
            }
            if (link.sheet.Version != sheetVersion)
            {
                sheetVersion = link.sheet.Version;
                SheetChanged?.Invoke();
            }
            if (time < askTimeAt) return;

            // In the beginning it asks more often, so the clocks agree soon.
            askTimeAt = time + (clock.Trip > 0.0 && sheetVersion > 2 ? AskTimeEvery : 0.12f);
            link.TimeRpc(Time.realtimeSinceStartupAsDouble, (float)clock.Trip);
            if (server != null) YieldToOther();
        }

        // Two headsets can both have the room: a player lost the Wi-Fi and went on alone, or two thought they were next in line.
        // Both see the other one here, and both come to the same answer. One of them closes, and goes where the others are.
        void YieldToOther()
        {
            RoomCard mine = server.CardOf(server.House.Find(Sheet.id));
            foreach (FoundServer other in finder.Found())
            {
                // A headset that is gone can still be in a list. Only one that said something since this server opened is there.
                int at = other.card.id == server.Id || !other.IsFresh || other.AgeOfProof > server.Age ? -1 : other.card.rooms.FindIndex(one => one.id == Sheet.id);
                if (at < 0) continue;
                RoomCard theirs = other.card.rooms[at];
                if (mine.IsRightBefore(theirs) || !theirs.IsRightBefore(mine) && other.card.id > server.Id) continue;
                server.Close();
                StopServer();
                BreakOff(false);
                letter.saved = null;
                GoTo(other);
                return;
            }
        }

        // ---- when the connection breaks

        void OnBroke(Refusal why)
        {
            if (State == LinkState.Alone || isLeaving) return;
            Log($"the connection broke while {State}: {why}");
            if (why == Refusal.OtherVersion || why == Refusal.PlayingSomewhereElse || why == Refusal.TooManyTries || why == Refusal.NotAllowed)
            {
                Fail(why);
                return;
            }
            if (why == Refusal.ServerCloses)
            {
                saidGoodbye = true;
                finder.Forget(serverId);

                // The player whose headset it was leaves on purpose, so nobody has to wait for that car.
                leftSeat = saved != null ? saved.hostSeat : -1;
            }
            if (State == LinkState.InRoom) BreakOff();
            else if (State == LinkState.Connecting) Fail(why);
            else
            {
                hasAsked = false;
                triedInVain[serverId] = Time.unscaledTime;
            }
        }

        void BreakOff(bool triesAgain = true)
        {
            Unlink();
            triedInVain.Clear();

            // The list in the cloud goes on showing a headset for a while after it is gone.
            if (ServerKind == ServerKind.Relay) triedInVain[serverId] = Time.unscaledTime;
            if (server != null) KeepOwnRoom();
            State = LinkState.ComingBack;
            lostSince = hadRoom ? Time.unscaledTime : heardAt;
            brokeAt = Time.unscaledTime;
            triedNext = 0;
            hasAsked = false;
            seatBefore = MySeat;
            MySeat = -1;
            finder.IsQuiet = false;
            wire.Stop();
            triedSince = Time.unscaledTime;

            // A server that said goodbye isn't there any more.
            wantsToConnect = triesAgain && !hadRoom && !saidGoodbye;
            if (wantsToConnect) place = AskRelay(false);
        }

        // Nobody knows better than its server how things stand in the room. So this headset goes on with it as soon as there is
        // a way out again. But the others may have gone on without it in the meantime, and then it goes to them.
        void KeepOwnRoom()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            Room mine = server.House.Find(letter.room);
            if (mine != null)
            {
                saved ??= new SavedRoom();
                saved.room = mine.Save(RoomHouse.TimeIn(mine, now));
                savedAt = now;
            }

            // Its own old server may still be in a list, but that one is over.
            triedInVain[server.Id] = float.PositiveInfinity;
            StopServer();
            hadRoom = true;
        }

        // First the same server, because mostly it was only the Wi-Fi. Then whoever has the room now. And if nobody has
        // it, the next one in line goes on with it.
        void ComeBack(float time)
        {
            float gone = time - lostSince;
            if (gone > GivesUpAfter)
            {
                Fail(Refusal.None);
                return;
            }
            if (wantsToConnect || becomesServer || server != null) return;
            bool isTrying = !wire.IsFree;
            bool isRelay = ServerKind == ServerKind.Relay;
            if (isTrying && time - triedSince > (isRelay ? LongestTryThroughRelay : LongestTry))
            {
                // Connected, but nobody answers. It has to begin again.
                Log("tried for too long");
                triedInVain[serverId] = triedSince = time;
                wire.Stop();
                return;
            }
            float patience = hadRoom ? OthersFirst : saidGoodbye ? 0f : isRelay ? SameHeadsetFirst : SameServerFirst;
            if (isRelay) gone = time - brokeAt;
            FoundServer other = finder.FindRoom(0, letter.room, out _, true, one => !triedInVain.TryGetValue(one.card.id, out float since) || one.AgeOfProof < time - since);
            bool isTheSame = other != null && (isRelay ? other.relay == relay : other.address == address && other.GamePort == port);
            if (other != null)
            {
                // Somebody has the room, so nobody else may go on with it, and nobody needs the copy.
                if (time - triedSince <= 1f || isTrying && isTheSame) return;
                letter.saved = null;
                GoTo(other);
                return;
            }
            if (gone > patience && saved != null && !wire.IsConnected)
            {
                if (ServerKind != ServerKind.Internet)
                {
                    if (gone < patience + (isRelay ? NextInLineThroughRelay : NextInLineAfter) * (hadRoom ? 0 : PlaceInLine()) || time < serverAgainAt) return;
                    BecomeServer(saved.room, (float)(Time.realtimeSinceStartupAsDouble - savedAt));
                    return;
                }
                bool isSilent = !finder.Found().Exists(one => one.address == address && one.GamePort == port && one.Age < Finder.Fresh);
                if ((saidGoodbye || isSilent) && (!isTrying || time - triedSince > 1.2f) && GoToNextServer()) return;
            }
            if (!isTrying && !hadRoom && time - triedSince > 1.5f) Connect();
        }

        // 0 goes on right away, 1 waits a bit for 0, and so on. The player whose headset was the server is not in line.
        int PlaceInLine()
        {
            int place = 0;
            if (Sheet == null) return 1;
            foreach (SeatSheet seat in Sheet.seats)
                if (seat.number < seatBefore && seat.isConnected && seat.number != saved.hostSeat) place++;
            return place;
        }

        bool GoToNextServer()
        {
            while (saved.next != null && triedNext < saved.next.Length)
            {
                int digit = saved.next[triedNext++];
                foreach (FoundServer one in finder.Found())
                {
                    if (one.entry == null || one.entry.digit != digit || one.Age > Finder.Fresh) continue;
                    letter.saved = saved.room;
                    letter.savedBy = saved.by;
                    letter.seal = saved.seal;
                    letter.savedAgo = (float)(Time.realtimeSinceStartupAsDouble - savedAt);
                    GoTo(one);
                    return true;
                }
            }
            triedNext = 0;
            saidGoodbye = false;
            return false;
        }

        // ---- news from the server

        void OnCars(CarsPacket cars)
        {
            heardAt = Time.unscaledTime;
            if (!clock.IsSet) return;
            for (int i = 0; i < cars.count; i++)
                if (cars.seats[i] < trails.Length && cars.seats[i] != MySeat) trails[cars.seats[i]].Add(cars.cars[i].Unpack(), RoomTime);
        }

        void OnTime(double sentAt, double roomTime)
        {
            heardAt = Time.unscaledTime;
            if (server == null) clock.OnAnswer(sentAt, roomTime, Time.realtimeSinceStartupAsDouble);
        }

        void OnSpark(int spark, int seat) => SparkCaught?.Invoke(spark, seat);
        void OnSparkRefused(int spark) => SparkRefused?.Invoke(spark);
        void OnCorrected(float way) => CarCorrected?.Invoke(way);

        void OnSaved(byte[] bytes)
        {
            SavedRoom next = SavedRoom.Read(bytes);
            if (next == null) return;
            saved = next;
            savedAt = Time.realtimeSinceStartupAsDouble;
            if (server == null) finder.AskAlso(next.homes);
        }

        // ---- what the player does

        bool CanTalk => State == LinkState.InRoom && link != null && link.IsSpawned && wire.IsUp;

        /// <summary>Where another player's car is in this frame. False if there is nothing to show.</summary>
        public bool ShowCar(int seat, out CarReport car)
        {
            car = default;
            if (State == LinkState.Alone || !clock.IsSet || seat < 0 || seat >= trails.Length) return false;
            return trails[seat].Show(RoomTime, out car);
        }

        /// <summary>Seconds without news about this car.</summary>
        public double SilenceOf(int seat) => trails[seat].Silence(RoomTime);

        /// <summary>Call this every frame with this player's own car. It sends as often as needed.</summary>
        public void Report(CarReport car)
        {
            if (!CanTalk || !clock.IsSet || Time.unscaledTime < reportAt) return;
            reportAt = Mathf.Max(reportAt + ReportEvery, Time.unscaledTime);
            car.time = RoomTime;
            link.CarRpc(new CarPacket { car = new PackedCar(car) });
        }

        public void SetReady(bool isReady)
        {
            if (CanTalk) link.ReadyRpc(isReady);
        }

        public void SetPlan(RoomPlan plan)
        {
            if (!CanTalk) return;
            var to = new ByteWriter();
            plan.Write(to);
            link.PlanRpc(to.ToArray());
        }

        public void StartNow()
        {
            if (CanTalk) link.StartNowRpc();
        }

        public void SetOnStartLine(bool isSet)
        {
            if (CanTalk) link.OnStartLineRpc(isSet);
        }

        public void CatchSpark(int spark)
        {
            if (CanTalk) link.CatchRpc((ushort)spark);
        }

        public PadKind Pad
        {
            get => pad;
            set
            {
                if (pad == value) return;
                pad = value;
                if (CanTalk) link.PadRpc((byte)value);
            }
        }
    }
}
