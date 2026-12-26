using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// One race as this player sees it: the place on the start line, the countdown by the room's clock, the arches, the sparks
    /// and the score. The own car drives here without waiting for anybody. What counts in the end is what the server says.
    /// </summary>
    sealed class OnlineRace
    {
        // Next to the road for this long, the car goes back (seconds).
        const float OffRoadLimit = 2.2f;

        // The sparks wave from side to side, compared to half of the road.
        const float SparkWave = 0.45f;
        const double SparkComesBack = 1.2;
        const float LowTime = 10f;

        readonly Stage stage;
        readonly RoomClient client;
        readonly OtherCars others;
        readonly RaceBoard board;
        readonly Course course = new Course();
        readonly List<RaceBoard.Row> rows = new List<RaceBoard.Row>();
        readonly List<Vector3?> sparkSpots = new List<Vector3?>();
        readonly List<double> sparkBackAt = new List<double>();
        float place;
        float laps;
        float lapPlace;
        int lampsOn;
        int inARow;
        float lastCatch;
        bool hasStarted;
        bool isDone;
        bool isLastLap;
        bool wasAhead;

        public OnlineRace(Stage stage, RoomClient client, OtherCars others)
        {
            this.stage = stage;
            this.client = client;
            this.others = others;
            board = new RaceBoard(stage.Look);
            client.SparkCaught += OnSparkCaught;
            client.CarCorrected += OnCorrected;
            stage.Racer.WasPutBack += OnPutBack;
        }

        public void Close()
        {
            client.SparkCaught -= OnSparkCaught;
            client.CarCorrected -= OnCorrected;
            stage.Racer.WasPutBack -= OnPutBack;
            board.Remove();
        }

        /// <summary>The race on this player's road, or null when there is none.</summary>
        public RoadRun Run { get; private set; }

        /// <summary>The menu is open, so nobody steers.</summary>
        public bool IsHeldUp { get; set; }

        RoomSheet Sheet => client.Sheet;

        /// <summary>How many are in this race.</summary>
        int Cars => Sheet.seats.FindAll(player => player.races).Count;

        /// <summary>Seconds since GO, below zero before it.</summary>
        double SinceGo => client.RoomTime - Sheet.startsAt;

        // ------------------------------------------------------------------ before the start

        /// <summary>Puts the car on its place behind the start line.</summary>
        public void LineUp(int seat)
        {
            End();
            LayOut();
            hasStarted = isDone = isLastLap = false;
            lampsOn = 0;
            wasAhead = true;
            TrackPath path = stage.Builder.Path;
            Sheet.Find(seat, out SeatSheet me);
            float place = Run.PlaceOf(-StartGrid.Behind(me.grid));
            stage.Racer.Home = new Vector2(place, StartGrid.Aside(me.grid, Cars, path.Evaluate(place).half));
            stage.Racer.OffRoadLimit = OffRoadLimit;
            stage.Racer.Barrier = course.Gates[Run.NextGate].place;
            stage.Seat.Driver = Driver.Nobody;
            stage.Hand.CanTake = false;
            stage.Hand.SendHome();
            stage.Tank.Set(0.5f);
            stage.Arches.Show(course, path.Evaluate(Run.Start));
            stage.RoadGlow.SendWave();
            bool isNight = Sheet.plan.isNight;
            if (isNight) Sounds.Play(Sound.LightsOut);
            stage.Room.Darkness = isNight ? 1f : 0f;
            stage.Music.Play(isNight ? Tune.Dark : Tune.Calm);
        }

        /// <summary>The others race, and this player only looks on.</summary>
        public void Watch()
        {
            End();
            LayOut();
            stage.Arches.Show(course);
        }

        // The start line comes first: many cars wait there, so it lies where the road is level, straight and wide. The big arch stands
        // so many metres after it.
        void LayOut()
        {
            TrackPath path = stage.Builder.Path;
            float start = path.BestStart(StartGrid.Behind(Mathf.Max(Cars, 1) - 1) + 0.15f, StartGrid.WidthFor(Cars));
            course.LayOut(path, start + Sheet.plan.metres);
            if (course.Gates.Count > 0) stage.Builder.MarkStart(course.Gates[0].place);
            Run = new RoadRun(course, Sheet.plan.metres);
            Run.GatePassed += OnGatePassed;
            sparkSpots.Clear();
            sparkBackAt.Clear();
        }

        /// <summary>One frame on the start line, before the countdown.</summary>
        public void Wait()
        {
            int set = 0;
            int cars = 0;
            foreach (SeatSheet player in Sheet.seats)
            {
                if (!player.races) continue;
                cars++;
                if (player.isSet) set++;
            }
            stage.CarSign.Show(new CarSignPage { left = $"{Sheet.plan.metres} m", right = $"{set}/{cars} [check]", boost = stage.Tank.Level });
        }

        // ------------------------------------------------------------------ the race

        /// <summary>One frame of the countdown or the race.</summary>
        public void Update(int seat)
        {
            if (Run == null) return;
            double since = SinceGo;
            if (since < 0.0) CountDown((float)-since);
            else if (!hasStarted) Go(since);
            if (!hasStarted) return;
            if (!isDone) stage.Seat.Driver = IsHeldUp ? Driver.Nobody : Driver.Player;
            Run.Tick(Place(), stage.Racer.Car.transform.position);
            if (Run.HasFinished && !isDone) CrossTheLine();
            ShowSparks();
            ShowScore(seat);
        }

        void CountDown(float left)
        {
            // Three lamps, one every second.
            int lamps = left > 3f ? 0 : 4 - Mathf.CeilToInt(left);
            stage.CarSign.Show(new CarSignPage { left = $"{Sheet.plan.metres} m", right = "ready", boost = stage.Tank.Level });
            if (lamps <= lampsOn) return;
            lampsOn = lamps;
            stage.Arches.SetLamps(lamps, false);
            Sounds.Play(Sound.Count);
            stage.CarSign.Shout((4 - lamps).ToString(), stage.Look.light, 0.8f, 0.13f);
        }

        void Go(double since)
        {
            hasStarted = true;
            stage.Music.Play(Sheet.plan.isNight ? Tune.Dark : Tune.Race);
            if (since > 1.5) return;
            stage.Arches.SetLamps(3, true);
            Sounds.Play(Sound.Go);
            stage.CarSign.Shout("GO!", stage.Look.good, 1f, 0.15f);
        }

        void CrossTheLine()
        {
            isDone = true;
            stage.Seat.Driver = Driver.Robot;
            stage.Racer.Barrier = null;
            stage.Racer.OffRoadLimit = float.PositiveInfinity;
            stage.Music.Hurry(false);
            Sounds.Play(Sound.Win);
            stage.Effects.Celebrate(course.Gates[0].position + Vector3.up * 0.3f);
            stage.RoadGlow.SendWave();
        }

        /// <summary>Everybody is there, or the time is up.</summary>
        public void Finish(int seat)
        {
            if (Run == null) return;
            stage.CarSign.Hide();
            stage.Sparks.Clear();
            stage.Music.Hurry(false);
            stage.Music.Play(Tune.Calm);
            stage.Room.Darkness = 0f;
            stage.Racer.Barrier = null;
            stage.Racer.OffRoadLimit = float.PositiveInfinity;
            if (!Sheet.Find(seat, out SeatSheet me) || !me.races) return;
            if (me.place == 1) stage.Effects.Celebrate(stage.Racer.Car.transform.position + Vector3.up * 0.1f);
            else if (me.place == 0) Sounds.Play(Sound.Lose);
            isDone = true;
        }

        public void End()
        {
            if (Run == null) return;
            Run.GatePassed -= OnGatePassed;
            Run = null;
            IsHeldUp = false;
            stage.Arches.Hide();
            stage.Builder.MarkStart(0f);
            stage.Sparks.Clear();
            stage.CarSign.Hide();
            stage.Music.Hurry(false);
            stage.Racer.Barrier = null;
            stage.Racer.OffRoadLimit = float.PositiveInfinity;
            board.Hide();
        }

        void OnGatePassed(int gate)
        {
            stage.Arches.Pass(gate, Run.NextGate);
            stage.Racer.Barrier = Run.HasFinished ? (float?)null : course.Gates[Run.NextGate].place;
            stage.Effects.Catch(course.Gates[gate].position + course.Gates[gate].up * 0.1f, 8);
            if (gate != 0) Sounds.PlayAt(Sound.Gate, course.Gates[gate].position, Stage.Note(gate % 8));
            else if (!Run.HasFinished) Sounds.Play(Sound.Lap);
            if (gate != 0 || isLastLap || Run.HasFinished || Run.MetresToGo > course.Length + 0.05f) return;
            isLastLap = true;
            stage.CarSign.Shout("LAST LAP", stage.Look.light, 1.1f, 0.085f);
            stage.Music.Hurry(true);
        }

        void OnCorrected(float way)
        {
            if (Run == null || isDone) return;
            Run.SetWay(way);
            stage.Racer.PutBack(Run.PlaceOf(way));
        }

        void OnPutBack(bool asked) => Run?.ForgetSpot();

        // ------------------------------------------------------------------ sparks

        // Everybody has the same sparks, after the same metres. Only the ones of the next round are shown.
        void ShowSparks()
        {
            int count = Sheet.plan.hasSparks && !isDone ? Mathf.Max(0, (int)((Sheet.plan.metres - 1f) / Room.SparkGap)) : 0;
            while (sparkBackAt.Count < count) sparkBackAt.Add(0.0);
            sparkSpots.Clear();
            Vector3 car = stage.Racer.Car.transform.position;
            double now = client.RoomTime;
            for (int i = 0; i < count; i++)
            {
                float ahead = Room.SparkPlace(i) - Run.Way;
                sparkSpots.Add(null);
                if (ahead < -0.25f || ahead > course.Length - 0.5f || now < sparkBackAt[i]) continue;
                TrackSample road = stage.Builder.Path.Evaluate(Run.PlaceOf(Room.SparkPlace(i)));
                Vector3 spot = SparkField.SpotOver(road, Mathf.Sin(i * 1.9f) * SparkWave * road.half);
                if (SparkField.Reaches(car, spot) && !stage.Hand.IsBusy)
                {
                    // It is gone at once. Whether it counts is up to the server: somebody else may have been here a moment earlier.
                    sparkBackAt[i] = now + SparkComesBack;
                    client.CatchSpark(i);
                    inARow = Time.time - lastCatch < 1.6f ? Mathf.Min(inARow + 1, Stage.Notes - 1) : 0;
                    lastCatch = Time.time;
                    Sounds.PlayAt(Sound.Spark, spot, Stage.Note(inARow));
                    stage.Effects.Catch(spot);
                    continue;
                }
                sparkSpots[i] = spot;
            }
            stage.Sparks.Show(sparkSpots);
        }

        void OnSparkCaught(int spark, int seat)
        {
            if (Run == null || Sheet == null) return;
            if (seat == client.MySeat) stage.Tank.Fill(Sheet.limits.sparkFills);
            else if (spark < sparkBackAt.Count) sparkBackAt[spark] = client.RoomTime + SparkComesBack;
        }

        // ------------------------------------------------------------------ the score

        void ShowScore(int seat)
        {
            SeatSheet me = Sheet.Find(seat, out SeatSheet found) ? found : default;
            Order(seat);
            int at = rows.FindIndex(row => row.isMine) + 1;
            if (!isDone)
            {
                bool isAhead = at == 1;
                if (rows.Count > 1 && Run.Way > 3f && isAhead != wasAhead)
                {
                    wasAhead = isAhead;
                    stage.CarSign.Shout(isAhead ? "1st!" : Words.Place(at), isAhead ? stage.Look.good : stage.Look.light, 0.9f, 0.07f);
                }
                string where = client.State == LinkState.ComingBack ? "[bars0]" : rows.Count > 1 ? $"{(at == 1 ? "<good>" : "")}{Words.Place(at)}<> / {rows.Count}" : "[flag]";
                float left = (float)(Sheet.phaseEndsAt - client.RoomTime);
                bool isLate = Sheet.phase == RoomPhase.Racing && left < LowTime;
                stage.CarSign.Show(new CarSignPage { left = where, right = isLate ? $"[clock] {Mathf.Max(left, 0f):0}" : $"[flag] {Run.MetresToGo:0} m", isUrgent = isLate, boost = stage.Tank.Level });
            }
            else stage.CarSign.Show(new CarSignPage { left = me.place > 0 ? $"<good>{Words.Place(me.place)}" : "[flag]", right = me.finishedAt > 0f ? Stage.Clock(me.finishedAt) : "...", boost = stage.Tank.Level });
        }

        // Who has arrived comes first, then who has come the farthest. Before GO it is the order on the start line.
        void Order(int seat)
        {
            rows.Clear();
            bool isBefore = SinceGo < 0.0;
            var ways = new Dictionary<int, float>();
            foreach (SeatSheet player in Sheet.seats)
            {
                if (!player.races) continue;
                float way = player.place > 0 ? 100000f - player.place : isBefore ? -player.grid : player.number == seat && Run != null ? Run.Way : others.Ways[player.number] ?? -1f;
                ways[player.number] = way;
                rows.Add(new RaceBoard.Row { seat = player.number, name = player.Label, isMine = player.number == seat, isLost = !player.isConnected });
            }
            rows.Sort((a, b) => ways[a.seat] == ways[b.seat] ? a.seat.CompareTo(b.seat) : ways[b.seat].CompareTo(ways[a.seat]));
            for (int i = 0; i < rows.Count; i++)
            {
                RaceBoard.Row row = rows[i];
                Sheet.Find(row.seat, out SeatSheet player);
                float gap = LeadOver(ways, i);
                row.right = row.isLost ? "[bars0]" : player.finishedAt > 0f ? Stage.Clock(player.finishedAt) : isBefore ? "" : gap >= 0.05f ? $"-{gap:0.0} m" : $"{Mathf.Max(ways[row.seat], 0f):0} m";
                rows[i] = row;
            }
        }

        // The gap to the first car that is still on the road.
        float LeadOver(Dictionary<int, float> ways, int at)
        {
            foreach (RaceBoard.Row row in rows)
                if (ways[row.seat] < 50000f) return ways[row.seat] - ways[rows[at].seat];
            return 0f;
        }

        /// <summary>One frame of the board over the finish.</summary>
        public void ShowBoard(int seat)
        {
            if (Run == null || Sheet == null || course.Gates.Count == 0) return;
            Order(seat);
            board.Show(rows, course.Gates[0]);
        }

        // ------------------------------------------------------------------ for the others

        // Follows the car also beside the road and in the air, so the others see it where it is.
        float Place()
        {
            TrackPath path = stage.Builder.Path;
            Vector3 spot = stage.Racer.Car.transform.position;
            float near = path.Nearest(spot, stage.Racer.Place, 1f);
            return place = near;
        }

        /// <summary>Tells the others where this player's car is.</summary>
        public void Report(int seat)
        {
            Car car = stage.Racer.Car;
            TrackPath path = stage.Builder.Path;
            if (!car.gameObject.activeInHierarchy || stage.Hand.IsBusy || !path.IsClosed || path.Length < 1f)
            {
                client.Report(new CarReport { flags = CarFlags.IsAway | (Races(seat) ? CarFlags.None : CarFlags.IsFree), way = Run != null ? Run.Way : 0f });
                return;
            }
            Place();
            Transform body = car.transform;
            CarReport report = OnRoad.Describe(body.position, body.rotation, path.Evaluate(place));
            report.speed = car.Speed;
            report.steer = car.Controls.steer;
            if (car.Controls.boost && car.Speed > 0.1f) report.flags |= CarFlags.Boosts;
            if (car.IsBraking) report.flags |= CarFlags.Brakes;
            if (car.WheelsOnGround > 0) report.flags |= CarFlags.OnGround;

            // Laps go on counting, so nobody sees the car drive backwards when it crosses the start.
            float part = place / path.Length;
            laps += part - lapPlace - Mathf.Round(part - lapPlace);
            lapPlace = part;
            if (laps < 0f || laps > 5000f) laps = Mathf.Repeat(laps, 1f);
            if (Races(seat)) report.way = hasStarted ? Run.Way : Mathf.Min(OnStartLine(), 0f);
            else
            {
                report.way = laps;
                report.flags |= CarFlags.IsFree;
            }
            client.Report(report);
        }

        bool Races(int seat) => Run != null && Sheet != null && Sheet.phase != RoomPhase.Lobby && Sheet.Find(seat, out SeatSheet me) && me.races;

        // Metres in front of the start line, below zero.
        float OnStartLine()
        {
            float past = Mathf.Repeat(place - Run.Start, course.Length);
            return past > course.Length * 0.5f ? past - course.Length : past;
        }
    }
}
