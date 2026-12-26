using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// A player that drives by itself. It uses the same connection as a headset, so a server can't tell the difference. For
    /// practice when nobody else is there, and for long tests with many players.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class Robot : MonoBehaviour
    {
        // A guest leaves when the last person is gone for this long, or doesn't come back in this time. Then it stays away from that
        // room (seconds).
        const float StaysWithoutPerson = 3f;
        const float WaitsForPerson = 60f;
        const float StaysAwayFor = 60f;
        const float TriesAgainAfter = 20f;

        ServerWords words;
        Action<string> say;
        RoomClient client;
        System.Random dice;
        StreamWriter notes;
        float speed;
        float way;
        float lane;
        float pace;
        float waitUntil;
        float noteAt;
        float dropAt;
        float backAt;
        float endsAt;
        float personAt;
        ulong triedRoom;
        int races;
        int nextSpark;
        int granted, refused, corrected, losses;
        RoomPhase phase;
        LinkState state;
        ushort epoch;
        bool wasTold;
        readonly CarReport[] shown = new CarReport[Room.MostPlayers];
        readonly bool[] isShown = new bool[Room.MostPlayers];
        readonly float[] fastest = new float[Room.MostPlayers];
        readonly Dictionary<ulong, float> avoided = new Dictionary<ulong, float>();

        public void Begin(OnlineSettings settings, ServerWords words, Action<string> say)
        {
            this.words = words;
            this.say = say;
            dice = new System.Random(words.Number("seed", Environment.TickCount));
            speed = words.Decimal("speed", 1.3f + 0.6f * (float)dice.NextDouble());
            if (words.Has("notes")) notes = new StreamWriter(words.Text("notes"), false);
#if ROOMRACER_CLOUD
            // Each robot is another player for the cloud.
            if (words.Has("relay"))
            {
                var relay = gameObject.AddComponent<UnityRelay>();
                relay.Profile = "robot" + words.Number("seed", 1);
                if (words.Has("circle")) relay.Circle = words.Text("circle");
            }
#endif
            ServerEntry[] servers = ServerList.Parse(words.Has("servers") ? words.Text("servers").Replace(';', '\n') : settings.servers);
            client = RoomClient.Make(settings, new PlayerKey(PlayerKey.NewSecret()), PlayerName.Random(dice), servers);
            client.Pad = PadKind.Robot;
            client.Log = text => say($"    {client.Name} {text}");
            client.SparkCaught += (spark, seat) => { if (seat == client.MySeat) granted++; };
            client.SparkRefused += spark => refused++;
            client.CarCorrected += to => { corrected++; way = to; };
            dropAt = words.Has("dropat") ? Time.unscaledTime + words.Decimal("dropat", 0f) : float.PositiveInfinity;
            endsAt = words.Has("lasts") ? Time.unscaledTime + words.Decimal("lasts", 0f) : float.PositiveInfinity;
            waitUntil = Time.unscaledTime + words.Decimal("wait", 1f);
        }

        void Update()
        {
            float time = Time.unscaledTime;
            if (time > endsAt)
            {
                Finish();
                return;
            }
            if (state != client.State)
            {
                say($"{client.Name}: {state} -> {client.State}{(client.State == LinkState.Alone ? $" ({client.Problem}, lost {client.WasLost})" : "")}{(client.IsHost ? " as the server" : "")}");
                if (client.State == LinkState.ComingBack) losses++;
                if (client.State == LinkState.Connecting) personAt = time;
                if (client.State == LinkState.Alone && state == LinkState.Connecting) avoided[triedRoom] = time + TriesAgainAfter;
                state = client.State;
                if (state == LinkState.Alone) waitUntil = time + 2f;
            }

            // For tests: the whole connection hangs for a while, as if the headset was in a dead corner.
            if (time > dropAt && backAt == 0f)
            {
                backAt = time + words.Decimal("dropfor", 8f);
                say($"{client.Name}: hangs for {words.Decimal("dropfor", 8f)} seconds");
                System.Threading.Thread.Sleep((int)(words.Decimal("dropfor", 8f) * 1000f));
            }
            if (client.State == LinkState.Alone) LookForRoom(time);
            else if (client.Sheet != null && client.MySeat >= 0) Play(time);
            if (words.Has("guest")) LeaveWithTheLastPerson(time);
            Note(time);
        }

        // It came to race with people. Without them it goes to the next room, so nobody waits for it there.
        void LeaveWithTheLastPerson(float time)
        {
            if (client.State == LinkState.Alone || client.Sheet == null) return;
            bool isExpected = false;
            foreach (SeatSheet player in client.Sheet.seats)
            {
                if (player.pad == PadKind.Robot) continue;
                isExpected = true;
                if (player.isConnected && client.State == LinkState.InRoom) personAt = time;
            }
            if (time - personAt < (isExpected ? WaitsForPerson : StaysWithoutPerson)) return;
            say($"{client.Name}: nobody is here any more");
            avoided[client.Sheet.id] = time + StaysAwayFor;
            client.Leave();
        }

        void LookForRoom(float time)
        {
            if (time < waitUntil) return;
            waitUntil = time + 0.5f;
            int code = words.Number("code", 0);
            client.Finder.LookFor(code);
            if (words.Has("opens"))
            {
                // Its own room, on the nearest server, on the one with this digit, or in this program.
                int digit = words.Number("on", 0);
                bool isAlone = words.Text("opens") == "here" || words.Text("opens") == "relay";
                FoundServer on = isAlone ? null
                    : client.Finder.Found().Find(one => one.FitsThisVersion && one.card.kind != ServerKind.Headset && (digit == 0 || one.entry != null && one.entry.digit == digit));
                if (on == null && !isAlone) return;
                client.Open(on, new RoomPlan { metres = (ushort)words.Number("metres", 40), hasSparks = true }, words.Text("opens") == "relay");
                return;
            }
            foreach (FoundServer server in client.Finder.Found())
                foreach (RoomCard room in server.card.rooms)
                {
                    if (room.IsFull || code != 0 && room.code != code || avoided.TryGetValue(room.id, out float until) && time < until) continue;
                    triedRoom = room.id;
                    client.Join(server, room);
                    return;
                }
        }

        void Play(float time)
        {
            RoomSheet sheet = client.Sheet;
            if (epoch != sheet.epoch)
            {
                epoch = sheet.epoch;
                say($"{client.Name}: the room is on another server now, number {epoch}");
            }
            if (phase != sheet.phase)
            {
                phase = sheet.phase;
                wasTold = false;
                waitUntil = time + 0.4f + 1.2f * (float)dice.NextDouble();
                if (phase == RoomPhase.ToTheStart || phase == RoomPhase.CountDown) LineUp(sheet);
                if (phase == RoomPhase.Results)
                {
                    races++;
                    if (sheet.Find(client.MySeat, out SeatSheet me)) say($"{me.Label}: race {races}, place {me.place}, {me.finishedAt.ToString("0.00", CultureInfo.InvariantCulture)} s, sparks {granted}, refused {refused}, corrected {corrected}");
                    if (races >= words.Number("races", int.MaxValue)) endsAt = time + 3f;
                }
            }
            if (!wasTold && time > waitUntil)
            {
                if (phase == RoomPhase.Lobby || phase == RoomPhase.Results) client.SetReady(true);
                if (phase == RoomPhase.ToTheStart) client.SetOnStartLine(true);
                wasTold = true;
            }
            Drive(sheet);
        }

        // On its own place behind the start line, like every car. It also keeps this lane in the race.
        void LineUp(RoomSheet sheet)
        {
            int cars = 0;
            foreach (SeatSheet player in sheet.seats)
                if (player.races) cars++;
            sheet.Find(client.MySeat, out SeatSheet me);
            float half = StartGrid.WidthFor(cars) * 0.5f;
            lane = half > 0f ? StartGrid.Aside(me.grid, cars, half) / half : 0f;
            way = -StartGrid.Behind(me.grid);
            nextSpark = 0;
        }

        void Drive(RoomSheet sheet)
        {
            double now = client.RoomTime;
            bool races = sheet.Find(client.MySeat, out SeatSheet me) && me.races;
            bool drives = phase == RoomPhase.Racing && races && me.finishedAt == 0f;
            float wave = (float)now;
            pace = Mathf.MoveTowards(pace, drives ? speed * (0.85f + 0.15f * Mathf.Sin(wave * 0.7f + speed * 9f)) : 0f, 4f * Time.unscaledDeltaTime);
            if (drives || pace > 0f) way += pace * Time.unscaledDeltaTime;
            while (drives && sheet.plan.hasSparks && way > Room.SparkPlace(nextSpark) && Room.SparkPlace(nextSpark) < sheet.plan.metres)
            {
                if (dice.Next(3) > 0) client.CatchSpark(nextSpark);
                nextSpark++;
            }
            client.Report(new CarReport
            {
                way = way, speed = pace, side = lane + pace * 0.1f * Mathf.Sin(wave * 0.9f + speed * 5f), turn = pace * 5f * Mathf.Cos(wave * 0.9f + speed * 5f), flags = CarFlags.OnGround,
            });
        }

        // Ten times a second: where this car really is, where it shows the others, and how fast they moved on the way there.
        // The test compares both.
        void Note(float time)
        {
            if (notes == null) return;
            for (int seat = 0; seat < Room.MostPlayers; seat++)
            {
                bool wasThere = isShown[seat];
                float before = shown[seat].way;
                isShown[seat] = seat != client.MySeat && client.ShowCar(seat, out shown[seat]);
                if (wasThere && isShown[seat]) fastest[seat] = Mathf.Max(fastest[seat], Mathf.Abs(shown[seat].way - before) / Mathf.Max(Time.unscaledDeltaTime, 0.004f));
            }
            if (time < noteAt) return;
            noteAt = time + 0.1f;
            var line = new System.Text.StringBuilder();
            void Add(FormattableString text) => line.Append(text.ToString(CultureInfo.InvariantCulture));
            Add($"{DateTime.UtcNow.TimeOfDay.TotalSeconds:0.000} {client.RoomTime:0.000} {client.State} {(client.Sheet == null ? "-" : client.Sheet.phase.ToString())} {(client.Sheet == null ? 0 : client.Sheet.epoch)} {client.MySeat} {way:0.000} {client.Ping * 1000.0:0}");
            for (int seat = 0; seat < Room.MostPlayers; seat++)
            {
                if (isShown[seat]) Add($" {seat}:{shown[seat].time:0.000}:{shown[seat].way:0.000}:{fastest[seat]:0.0}");
                fastest[seat] = 0f;
            }
            notes.WriteLine(line);
        }

        void Finish()
        {
            endsAt = float.PositiveInfinity;
            say($"{client.Name}: done, {races} races, {losses} losses, sparks {granted}, refused {refused}, corrected {corrected}");
            notes?.Dispose();
            notes = null;
            client.Leave();
            Invoke(nameof(Quit), 1f);
        }

        void Quit() => Application.Quit(0);
    }
}
