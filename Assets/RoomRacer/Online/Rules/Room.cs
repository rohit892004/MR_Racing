using System;
using System.Collections.Generic;

namespace RoomRacer.Online
{
    /// <summary>One player's place in a room. It is kept for a while when the connection breaks.</summary>
    public sealed class Seat
    {
        /// <summary>What everybody sees.</summary>
        public SeatSheet sheet;

        /// <summary>The network's number for this player, while there is a connection.</summary>
        public ulong connection;

        internal byte[] fingerprint;
        internal double lostAt;
        internal Referee referee;
        internal PackedCar car;
        internal double heardAt = double.NegativeInfinity;
        internal double lastReportAt;

        public int Number => sheet.number;

        /// <summary>The metres that count in this race.</summary>
        public float Way => referee == null ? 0f : referee.Way;

        public bool HasFinished => sheet.finishedAt > 0f;
    }

    /// <summary>
    /// The rules of one room, from the first player who comes in to the last who leaves. Only a server has one. It knows
    /// nothing about the network or about Unity: others tell it what the players want, and it decides. "Now" is always the
    /// room's own clock. It starts when the room opens, and goes on when the room moves to another server.
    /// </summary>
    public sealed class Room
    {
        public const int MostPlayers = 4;

        /// <summary>The cars wait this far behind the start line (metres).</summary>
        public const float BehindStart = 0.3f;

        /// <summary>Metres between two sparks.</summary>
        public const float SparkGap = 2.5f;

        // All these are seconds.
        const double StartsAfter = 3.0;
        const double LongestWayToStart = 25.0;
        const double CountDownTakes = 3.6;
        const double ShowsResults = 25.0;
        const double WaitsForLast = 30.0;
        const double WaitsForLost = 15.0;
        const double SparkComesBack = 1.2;
        const double MostLag = 0.4;
        const double SeatIsKept = 90.0;
        const double SeatIsKeptWhenFull = 10.0;
        const double LeaderIsKept = 6.0;
        const double EmptyRoomIsKept = 60.0;

        // Slower than this on average, the race ends without the car (metres per second).
        const float SlowestRace = 0.3f;

        // So many reports in a row that can't be true, and the car is put where the server thinks it is.
        const int MostDoubts = 4;

        readonly List<Seat> seats = new List<Seat>();
        readonly CarLimits limits;
        double[] sparkBackAt = Array.Empty<double>();
        double emptySince;

        public Room(ulong id, int code, RoomPlan plan, CarLimits limits, double now)
        {
            Sheet = new RoomSheet { id = id, code = code, plan = plan.Checked(), limits = limits };
            this.limits = limits;
            emptySince = now;
        }

        /// <summary>What the server's own clock showed when the room's clock was at zero.</summary>
        public double Zero { get; set; }

        public RoomSheet Sheet { get; }

        public IReadOnlyList<Seat> Seats => seats;

        /// <summary>Goes up when something on the sheet changes. Then the players need the new one.</summary>
        public int Version { get; private set; }

        /// <summary>Nobody has been here for a while.</summary>
        public bool IsOver { get; private set; }

        public int SparkCount => Sheet.plan.hasSparks ? Math.Max(0, (int)((Sheet.plan.metres - 1f) / SparkGap)) : 0;

        /// <summary>A spark was caught: its number and the seat that got it.</summary>
        public event Action<int, Seat> SparkCaught;

        /// <summary>The car of this seat is not where its headset says. It has to go back to the metres that count.</summary>
        public event Action<Seat> CarCorrected;

        public static float SparkPlace(int spark) => (spark + 1) * SparkGap;

        RoomPhase Phase => Sheet.phase;

        void Changed() => Version++;

        // ---- coming and going

        /// <summary>
        /// Lets a player in, or back in. Somebody who still has a seat gets the same one, also when the old connection
        /// isn't gone yet, so nobody is there twice.
        /// </summary>
        public Refusal Join(byte[] proof, PlayerName name, PadKind pad, ulong connection, double now, out Seat seat)
        {
            seat = null;
            if (proof == null || proof.Length != PlayerKey.ProofLength) return Refusal.NotAllowed;
            byte[] fingerprint = PlayerKey.Fingerprint(proof);
            seat = seats.Find(one => PlayerKey.Same(one.fingerprint, fingerprint));
            if (seat == null)
            {
                if (seats.Count >= MostPlayers)
                {
                    Seat lost = seats.Find(one => !one.sheet.isConnected && now - one.lostAt > SeatIsKeptWhenFull);
                    if (lost == null) return Refusal.RoomIsFull;
                    Remove(lost);
                }
                seat = new Seat { fingerprint = fingerprint };
                seat.sheet.number = FreeNumber();
                seats.Add(seat);
                seats.Sort((a, b) => a.Number.CompareTo(b.Number));
            }
            seat.connection = connection;
            seat.sheet.isConnected = true;
            seat.sheet.pad = pad;
            seat.heardAt = now;
            if (!seat.sheet.name.Equals(name) || seat.sheet.twin == 0) GiveName(seat, name);
            ChooseLeader(now);
            Publish();
            return Refusal.None;
        }

        byte FreeNumber()
        {
            for (byte number = 0; number < MostPlayers; number++)
                if (!seats.Exists(seat => seat.Number == number)) return number;
            throw new InvalidOperationException("No free seat.");
        }

        void GiveName(Seat seat, PlayerName name)
        {
            seat.sheet.name = name;
            byte twin = 1;
            while (seats.Exists(one => one != seat && one.sheet.name.Equals(name) && one.sheet.twin == twin)) twin++;
            seat.sheet.twin = twin;
        }

        /// <summary>The player doesn't want to be here any more.</summary>
        public void Leave(Seat seat, double now)
        {
            Remove(seat);
            ChooseLeader(now);
            Publish();
        }

        /// <summary>Frees the seat of somebody who isn't here and won't come back.</summary>
        public void Free(int number, double now)
        {
            Seat gone = seats.Find(seat => seat.Number == number && !seat.sheet.isConnected);
            if (gone != null) Leave(gone, now);
        }

        /// <summary>The connection broke. The seat stays free for this player for a while.</summary>
        public void Lose(Seat seat, double now)
        {
            if (!seat.sheet.isConnected) return;
            seat.sheet.isConnected = false;
            seat.sheet.isReady = false;
            seat.lostAt = now;
            if (!seats.Exists(one => one.sheet.isConnected)) emptySince = now;
            Publish();
        }

        void Remove(Seat seat) => seats.Remove(seat);

        void ChooseLeader(double now)
        {
            Seat leader = seats.Find(seat => seat.Number == Sheet.leader);
            if (leader != null && (leader.sheet.isConnected || now - leader.lostAt < LeaderIsKept)) return;
            Seat next = seats.Find(seat => seat.sheet.isConnected);
            if (next != null) Sheet.leader = next.sheet.number;
        }

        // ---- what the players ask for

        public void SetReady(Seat seat, bool isReady)
        {
            if (Phase != RoomPhase.Lobby && Phase != RoomPhase.Results || seat.sheet.isReady == isReady) return;
            seat.sheet.isReady = isReady;
            Publish();
        }

        public Refusal SetPlan(Seat seat, RoomPlan plan)
        {
            if (seat.Number != Sheet.leader || Phase != RoomPhase.Lobby) return Refusal.NotAllowed;
            plan = plan.Checked();
            if (Sheet.plan.Equals(plan)) return Refusal.None;
            Sheet.plan = plan;
            foreach (Seat one in seats) one.sheet.isReady = false;
            Publish();
            return Refusal.None;
        }

        public void SetPad(Seat seat, PadKind pad)
        {
            if (seat.sheet.pad == pad) return;
            seat.sheet.pad = pad;
            Publish();
        }

        public void SetPing(Seat seat, double seconds)
        {
            // Small changes aren't worth sending to everybody.
            int ping = (int)Math.Round(Math.Max(0.0, Math.Min(seconds, 5.0)) * 1000.0);
            if (Math.Abs(ping - seat.sheet.ping) < 10 + seat.sheet.ping / 5) return;
            seat.sheet.ping = (ushort)ping;
            Publish();
        }

        /// <summary>The leader doesn't want to wait for the others, or is alone.</summary>
        public Refusal StartNow(Seat seat, double now)
        {
            if (seat.Number != Sheet.leader || Phase != RoomPhase.Lobby) return Refusal.NotAllowed;
            seat.sheet.isReady = true;
            foreach (Seat one in seats) one.sheet.isReady = one.sheet.isConnected;
            GoTo(RoomPhase.ToTheStart, now + LongestWayToStart);
            return Refusal.None;
        }

        /// <summary>The car stands on the start line, or was taken away from there.</summary>
        public void SetOnStart(Seat seat, bool isSet)
        {
            if (Phase != RoomPhase.ToTheStart || seat.sheet.isSet == isSet) return;
            seat.sheet.isSet = isSet;
            Publish();
        }

        /// <summary>Where a player's own headset says the car is.</summary>
        public void Report(Seat seat, PackedCar packed, double now)
        {
            CarReport car = packed.Unpack();

            // The newest one counts. Something from long ago or from the future is wrong.
            if (car.time <= seat.lastReportAt || car.time > now + 0.5 || car.time < now - 5.0) return;
            seat.lastReportAt = car.time;
            seat.heardAt = now;
            if (Phase != RoomPhase.Racing || !seat.sheet.races || seat.HasFinished)
            {
                // Nobody gets a head start.
                if (!car.Has(CarFlags.IsFree) && (Phase == RoomPhase.CountDown || Phase == RoomPhase.ToTheStart) && car.way > 0f)
                {
                    car.way = 0f;
                    packed = new PackedCar(car);
                }
                seat.car = packed;
                return;
            }
            if (car.Has(CarFlags.IsFree)) return;

            float before = seat.Way;
            double beforeAt = seat.referee == null ? now : seat.car.time / 1000.0;
            if (!seat.referee.Accept(car.way, now))
            {
                if (seat.referee.Doubts % MostDoubts == 0) CarCorrected?.Invoke(seat);
                return;
            }
            seat.car = packed;
            if (car.way < Sheet.plan.metres) return;

            // The moment it crossed the line, as its own headset saw it, but not longer ago than a bad connection explains.
            float part = car.way > before ? (Sheet.plan.metres - before) / (car.way - before) : 1f;
            double crossed = beforeAt + (car.time - beforeAt) * Math.Max(0f, Math.Min(part, 1f));
            crossed = Math.Max(now - MostLag, Math.Min(crossed, now));
            seat.sheet.finishedAt = (float)Math.Max(crossed - Sheet.startsAt, 0.01);
            SortWinners();
            Publish();
        }

        void SortWinners()
        {
            foreach (Seat seat in seats)
            {
                if (!seat.HasFinished) continue;
                byte place = 1;
                foreach (Seat other in seats)
                    if (other != seat && other.HasFinished && (other.sheet.finishedAt < seat.sheet.finishedAt || other.sheet.finishedAt == seat.sheet.finishedAt && other.Number < seat.Number)) place++;
                seat.sheet.place = place;
            }
        }

        /// <summary>A player says the car went through a spark. The first one there gets it, if the car can have been there.</summary>
        public bool CatchSpark(Seat seat, int spark, double now)
        {
            if (Phase != RoomPhase.Racing || !seat.sheet.races || seat.HasFinished || spark < 0 || spark >= sparkBackAt.Length) return false;
            if (now < sparkBackAt[spark]) return false;
            float reach = 0.8f + limits.boostSpeed * (float)MostLag;
            if (Math.Abs(seat.Way - SparkPlace(spark)) > reach) return false;
            sparkBackAt[spark] = now + SparkComesBack;
            seat.referee.AddSpark();
            SparkCaught?.Invoke(spark, seat);
            return true;
        }

        // ---- the clock

        /// <summary>Call this many times a second.</summary>
        public void Tick(double now)
        {
            if (IsOver) return;
            for (int i = seats.Count - 1; i >= 0; i--)
            {
                if (seats[i].sheet.isConnected || now - seats[i].lostAt < SeatIsKept) continue;
                seats.RemoveAt(i);
                Publish();
            }
            if (!seats.Exists(seat => seat.sheet.isConnected))
            {
                if (now - emptySince > EmptyRoomIsKept) IsOver = true;
                return;
            }
            emptySince = now;
            byte leader = Sheet.leader;
            ChooseLeader(now);
            if (leader != Sheet.leader) Publish();

            switch (Phase)
            {
                case RoomPhase.Lobby: TickLobby(now); break;
                case RoomPhase.ToTheStart: TickToTheStart(now); break;
                case RoomPhase.CountDown:
                    if (now >= Sheet.startsAt) Go();
                    break;
                case RoomPhase.Racing: TickRace(now); break;
                case RoomPhase.Results: TickResults(now); break;
            }
        }

        void TickLobby(double now)
        {
            if (!AllReady(2))
            {
                if (Sheet.phaseEndsAt == 0.0) return;
                Sheet.phaseEndsAt = 0.0;
                Publish();
            }
            else if (Sheet.phaseEndsAt == 0.0)
            {
                Sheet.phaseEndsAt = now + StartsAfter;
                Publish();
            }
            else if (now >= Sheet.phaseEndsAt) GoTo(RoomPhase.ToTheStart, now + LongestWayToStart);
        }

        bool AllReady(int fewest)
        {
            int count = 0;
            foreach (Seat seat in seats)
            {
                if (!seat.sheet.isConnected) continue;
                if (!seat.sheet.isReady) return false;
                count++;
            }
            return count >= fewest;
        }

        void TickToTheStart(double now)
        {
            bool allSet = true;
            foreach (Seat seat in seats) allSet &= !seat.sheet.races || !seat.sheet.isConnected || seat.sheet.isSet;
            if (!allSet && now < Sheet.phaseEndsAt) return;
            foreach (Seat seat in seats) seat.sheet.races &= seat.sheet.isSet && seat.sheet.isConnected;
            if (!seats.Exists(seat => seat.sheet.races))
            {
                GoTo(RoomPhase.Lobby, 0.0);
                return;
            }
            Sheet.startsAt = now + CountDownTakes;
            sparkBackAt = new double[SparkCount];
            foreach (Seat seat in seats)
            {
                if (!seat.sheet.races) continue;
                seat.referee = new Referee(limits);
                seat.referee.Begin(-BehindStart, Sheet.startsAt);
            }
            GoTo(RoomPhase.CountDown, Sheet.startsAt);
        }

        void Go()
        {
            float longest = Sheet.plan.metres / SlowestRace + 30f;
            GoTo(RoomPhase.Racing, Sheet.startsAt + longest);
        }

        void TickRace(double now)
        {
            bool isOver = now >= Sheet.phaseEndsAt;
            double firstAt = double.PositiveInfinity;
            bool allThere = true;
            foreach (Seat seat in seats)
            {
                if (!seat.sheet.races) continue;
                if (seat.HasFinished) firstAt = Math.Min(firstAt, Sheet.startsAt + seat.sheet.finishedAt);
                else if (seat.sheet.isConnected || now - seat.lostAt < WaitsForLost) allThere = false;
            }

            // Somebody else may have crossed the line a moment earlier with a slower connection.
            if (allThere && now > firstAt + MostLag || !seats.Exists(seat => seat.sheet.races)) isOver = true;
            if (firstAt + WaitsForLast < Sheet.phaseEndsAt)
            {
                Sheet.phaseEndsAt = firstAt + WaitsForLast;
                Publish();
            }
            if (isOver) GoTo(RoomPhase.Results, now + ShowsResults);
        }

        void TickResults(double now)
        {
            if (AllReady(1)) GoTo(RoomPhase.ToTheStart, now + LongestWayToStart);
            else if (now >= Sheet.phaseEndsAt) GoTo(RoomPhase.Lobby, 0.0);
        }

        void GoTo(RoomPhase phase, double endsAt)
        {
            Sheet.phase = phase;
            Sheet.phaseEndsAt = endsAt;
            if (phase == RoomPhase.ToTheStart) LineUp();
            foreach (Seat seat in seats)
            {
                if (phase == RoomPhase.ToTheStart)
                {
                    seat.sheet.races = seat.sheet.isConnected;
                    seat.sheet.isSet = false;
                    seat.sheet.finishedAt = 0f;
                    seat.sheet.place = 0;
                    seat.referee = null;
                }
                if (phase == RoomPhase.ToTheStart || phase == RoomPhase.Results || phase == RoomPhase.Lobby) seat.sheet.isReady = false;
                if (phase == RoomPhase.Lobby) seat.sheet.races = false;
            }
            Publish();
        }

        // Who won the last race starts behind the others, so everybody gets to be in front.
        void LineUp()
        {
            var cars = new List<Seat>();
            foreach (Seat seat in seats)
                if (seat.sheet.isConnected) cars.Add(seat);
            int Before(Seat seat) => seat.sheet.place == 0 ? MostPlayers + 1 : seat.sheet.place;
            cars.Sort((a, b) => Before(a) != Before(b) ? Before(b).CompareTo(Before(a)) : a.Number.CompareTo(b.Number));
            for (int i = 0; i < cars.Count; i++) cars[i].sheet.grid = (byte)i;
        }

        void Publish()
        {
            Sheet.seats.Clear();
            foreach (Seat seat in seats) Sheet.seats.Add(seat.sheet);
            Changed();
        }

        // ---- the cars, for everybody

        /// <summary>A seat's newest car. False when there is nothing new worth showing.</summary>
        public bool CarOf(Seat seat, double now, out PackedCar car)
        {
            car = seat.car;
            return seat.sheet.isConnected && now - seat.heardAt < 1.0 && car.time != 0;
        }

        // ---- moving to another server

        /// <summary>
        /// All that another device needs to go on with this room. The players get it again and again. When this server is
        /// gone, one of them is the next server.
        /// </summary>
        public byte[] Save(double now)
        {
            var to = new ByteWriter();
            to.Byte(1);
            to.Double(now);
            Sheet.Write(to);
            to.Double(emptySince);
            foreach (Seat seat in seats)
            {
                to.Block(seat.fingerprint);
                to.Bool(seat.referee != null);
                seat.referee?.Save(to);
            }
            return to.ToArray();
        }

        /// <summary>
        /// Goes on with a room that was saved so many seconds ago. Everybody has to come in again and gets the same seat.
        /// Null if the bytes make no sense.
        /// </summary>
        public static Room Restore(byte[] saved, double passed, out double now)
        {
            now = 0.0;
            var from = new ByteReader(saved);
            if (from.Byte() != 1) return null;
            double savedAt = from.Double();
            var sheet = new RoomSheet();
            sheet.Read(from);
            from.Double();
            now = savedAt + passed;
            var room = new Room(sheet.id, sheet.code, sheet.plan, sheet.limits, now);
            room.Sheet.epoch = (ushort)(sheet.epoch + 1);
            room.Sheet.phase = sheet.phase;
            room.Sheet.phaseEndsAt = sheet.phaseEndsAt;
            room.Sheet.startsAt = sheet.startsAt;
            room.Sheet.leader = sheet.leader;
            room.sparkBackAt = new double[room.SparkCount];
            foreach (SeatSheet one in sheet.seats)
            {
                var seat = new Seat { sheet = one, fingerprint = from.Block(), lostAt = now };
                seat.sheet.isConnected = false;
                if (from.Bool())
                {
                    seat.referee = new Referee(room.limits);
                    seat.referee.Load(from, now - passed);
                }
                room.seats.Add(seat);
            }
            if (from.IsBroken) return null;
            room.Publish();
            return room;
        }
    }
}
