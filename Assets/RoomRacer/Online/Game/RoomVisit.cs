using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// The time in one room, from coming in to leaving: the lobby, the race and the results, again and again. The server says
    /// what the room is doing now, and here is what that looks like for this player.
    /// </summary>
    sealed class RoomVisit
    {
        const float NoteSize = 0.036f;

        // A road counts as narrow when it has less than this part of the width that the cars need.
        const float EnoughWidth = 0.8f;

        readonly Stage stage;
        readonly RoomClient client;
        readonly OtherCars others;
        readonly OnlineRace race;
        readonly List<CardRow> rows = new List<CardRow>();
        readonly Dictionary<int, SeatSheet> known = new Dictionary<int, SeatSheet>();
        PaintJob paint;
        ulong room;
        int seat = -1;
        int width;
        bool drives;
        LinkState stateBefore;
        bool padIsMissing;
        CardPage menu;
        CardPage below;

        public RoomVisit(Stage stage, RoomClient client)
        {
            this.stage = stage;
            this.client = client;
            others = new OtherCars(stage, client);
            race = new OnlineRace(stage, client, others);
        }

        public void Close()
        {
            Leave();
            race.Close();
            others.Close();
        }

        RoomSheet Sheet => client.Sheet;

        // Came in while the others were already on the way to the start.
        bool OthersRace => (Is(RoomPhase.ToTheStart) || Is(RoomPhase.CountDown) || Is(RoomPhase.Racing)) && seat >= 0 && !Me().races;

        // Still in the room, or on the way back into it, and the room is doing this.
        bool Is(RoomPhase phase) => client.State != LinkState.Alone && Sheet != null && Sheet.phase == phase;

        /// <summary>Goes on until the player leaves, or the connection is gone for good.</summary>
        public IEnumerator Stay()
        {
            known.Clear();
            seat = -1;
            stateBefore = client.State;
            stage.Help.KeepsLane = true;
            while (client.State != LinkState.Alone)
            {
                if (Is(RoomPhase.Lobby)) yield return Lobby();
                else if (OthersRace) yield return Watch();
                else if (Is(RoomPhase.ToTheStart)) yield return ToTheStart();
                else if (Is(RoomPhase.CountDown) || Is(RoomPhase.Racing)) yield return Race();
                else if (Is(RoomPhase.Results)) yield return Results();
                else yield return null;
            }
            Leave();
        }

        void Leave()
        {
            CloseMenu();
            race.End();
            paint?.Dispose();
            paint = null;
            seat = -1;
            width = 0;
            stage.Help.KeepsLane = false;
            stage.CleanUp();
        }

        // ------------------------------------------------------------------ in every frame

        void Frame()
        {
            if (client.State == LinkState.Alone) return;
            client.Pad = Pads.Kind;
            if (client.MySeat >= 0 && client.MySeat != seat) TakeSeat(client.MySeat);
            others.Update(race.Run, seat);
            race.Report(seat);
            Notice();
            RunMenu();
        }

        void TakeSeat(int number)
        {
            seat = number;
            paint?.Dispose();
            paint = new PaintJob(stage.Racer.Car.gameObject, seat);
        }

        // Says who comes and goes, over the player's own car.
        void Notice()
        {
            if (client.State != stateBefore)
            {
                if (client.State == LinkState.ComingBack)
                {
                    Sounds.Play(Sound.RadioOff);
                    Say("[bars0] Connection lost, coming back", stage.Look.danger, 3f);
                }
                else if (stateBefore == LinkState.ComingBack && client.State == LinkState.InRoom)
                {
                    Sounds.Play(Sound.RadioOn);
                    Say("[bars3] You are back", stage.Look.good, 2f);
                }
                stateBefore = client.State;
            }
            if (Pad.IsMissing != padIsMissing)
            {
                padIsMissing = Pad.IsMissing;
                Sounds.Play(padIsMissing ? Sound.RadioOff : Sound.RadioOn);
                Say(padIsMissing ? "[pad] Your gamepad is gone" : "[pad] Your gamepad is back", padIsMissing ? stage.Look.danger : stage.Look.good, 3f);
            }
            if (client.State != LinkState.InRoom || Sheet == null) return;
            bool isFirst = room != Sheet.id || known.Count == 0;
            room = Sheet.id;
            foreach (SeatSheet player in Sheet.seats)
            {
                bool wasHere = known.TryGetValue(player.number, out SeatSheet before) && before.name.Equals(player.name);
                known[player.number] = player;
                if (isFirst || player.number == seat || wasHere && before.isConnected == player.isConnected) continue;
                Sounds.Play(player.isConnected ? Sound.RadioOn : Sound.RadioOff);
                Say(player.isConnected ? wasHere ? $"{player.Label} is back" : $"{player.Label} is here" : $"[bars0] {player.Label}", CarColors.Of(player.number), 2.2f);
            }
            for (int number = 0; number < Room.MostPlayers; number++)
            {
                if (!known.TryGetValue(number, out SeatSheet gone) || Sheet.Find(number, out _)) continue;
                known.Remove(number);
                Sounds.Play(Sound.RadioOff);
                Say($"{gone.Label} left", CarColors.Of(number), 2.2f);
            }
        }

        void Say(string text, Color color, float seconds) => stage.CarSign.Shout(text, color, seconds, NoteSize);

        // The road gets wider when more cars come.
        void SetWidth()
        {
            int cars = 0;
            foreach (SeatSheet player in Sheet.seats)
                if (player.isConnected) cars++;
            if (cars == width || client.State != LinkState.InRoom) return;
            width = cars;
            stage.Builder.RoadWidth = RoadSize.For(Mathf.Max(StartGrid.WidthFor(cars), stage.Builder.Settings.width));

            // Next to a wall there is no room to get wider. The game lays its own roads again then, but never one that the player drew.
            if (IsNarrow && stage.Builder.IsMadeByGame && !drives) stage.MakeRoad();
            stage.RoadGlow.SendWave();
        }

        bool IsNarrow => stage.Builder.Path.Narrowest < stage.Builder.RoadWidth * EnoughWidth;

        // ------------------------------------------------------------------ the lobby

        IEnumerator Lobby()
        {
            race.End();
            drives = false;
            stage.Music.Play(Tune.Calm);
            stage.Room.Darkness = 0f;
            stage.Racer.Home = new Vector2(-Stage.BehindStart, 0f);
            var page = new CardPage();
            bool wantsRules = false;
            stage.Card.Show(page);
            while (Is(RoomPhase.Lobby))
            {
                SetWidth();
                FillLobby(page);
                stage.Card.IsAside = drives;
                stage.Seat.Driver = drives ? Driver.Player : Driver.Robot;
                bool pressed = !drives && stage.MoveThrough(page);
                if (drives && (stage.Buttons.Menu || stage.Buttons.Back))
                {
                    drives = false;
                    Sounds.Play(Sound.Press);
                }
                if (pressed)
                {
                    string item = page.items[page.selected];
                    if (page.selected == 0) client.SetReady(!Me().isReady);
                    else if (item == DriveAround) drives = true;
                    else if (item == AnotherRoad) stage.MakeRoad();
                    else if (item == ChangeRace) wantsRules = true;
                    else if (item == StartNow) client.StartNow();
                    else client.Leave();
                }
                Frame();
                yield return null;
                if (!wantsRules) continue;
                wantsRules = false;
                yield return ChangeRules();
                stage.Card.Show(page);
            }
            stage.Card.IsAside = false;
            stage.Card.Hide();
        }

        const string DriveAround = "Drive around while you wait";
        const string AnotherRoad = "Make me another road";
        const string ChangeRace = "Change the race";
        const string StartNow = "Start without waiting";
        const string LeaveRoom = "Leave the room";

        SeatSheet Me() => Sheet != null && Sheet.Find(seat, out SeatSheet me) ? me : default;

        void FillLobby(CardPage page)
        {
            string selected = page.items.Length > page.selected && page.selected > 0 ? page.items[page.selected] : null;
            int here = 0;
            int ready = 0;
            foreach (SeatSheet player in Sheet.seats)
            {
                if (!player.isConnected) continue;
                here++;
                if (player.isReady) ready++;
            }
            string server = client.ServerKind == ServerKind.Internet ? $"[globe] {client.ServerName}"
                : $"{(client.ServerKind == ServerKind.Relay ? "[globe]" : "[wifi]")} {(client.IsHost ? "this headset is the server" : client.ServerKind == ServerKind.Relay ? "the internet" : "this Wi-Fi")}";
            page.small = $"{server}    {Words.Bars(client.Ping, client.State == LinkState.InRoom)} {client.Ping * 1000.0:0} ms";
            page.title = $"Room {RoomSheet.Spell(Sheet.code)}";
            double left = Sheet.phaseEndsAt > 0.0 ? Sheet.phaseEndsAt - client.RoomTime : 0.0;
            page.text = client.State == LinkState.ComingBack ? "The connection broke. Coming back..."
                : left > 0.0 ? $"Everybody is ready. It starts in {Mathf.CeilToInt((float)left)}..."
                : here < 2 ? Me().isReady && client.IsLeader ? $"You are ready. The race starts when somebody else comes and is ready, too. To race alone, choose \"{StartNow}\"." : Invitation()
                : $"{Words.Plan(Sheet.plan)}      {ready} of {here} ready{(IsNarrow ? $"\nYour road is narrow for {here} cars. Another one may be wider." : "")}";
            page.rows = Players();
            if (drives)
            {
                page.items = new string[0];
                page.footer = $"{PadMenu.MenuButton} Back to the menu";
                return;
            }

            // Alone in the room, that is the only way to a race right now.
            var items = new List<string> { Me().isReady ? "Not ready after all" : "I'm ready", DriveAround, AnotherRoad };
            if (client.IsLeader)
            {
                items.Add(ChangeRace);
                items.Insert(here < 2 ? 1 : items.Count, StartNow);
            }
            items.Add(LeaveRoom);
            page.items = items.ToArray();
            page.selected = selected == null ? 0 : Mathf.Max(items.IndexOf(selected), 0);
            page.footer = $"Your car is {ColorName(seat)}{(seat < 0 ? "" : $", number {seat + 1}")}.   {Words.Pad(client.Pad)}";
        }

        string Invitation()
        {
            if (Sheet.plan.isPrivate) return "Tell your friends the code. Without it nobody comes in.";
            return client.ServerKind == ServerKind.Headset || client.ServerKind == ServerKind.Computer
                ? "Friends on this Wi-Fi see your room in their list." : "Everybody sees your room in the list, wherever they are. Or tell friends the code.";
        }

        CardRow[] Players()
        {
            rows.Clear();
            foreach (SeatSheet player in Sheet.seats)
            {
                string crown = player.number == Sheet.leader ? "  <warm>[crown]<>" : "";
                string pad = Words.Pad(player.pad);
                pad = pad.Substring(0, pad.IndexOf(']') + 1);
                rows.Add(new CardRow
                {
                    mark = CarColors.Of(player.number), left = $"{player.Label}{(player.number == seat ? " (you)" : "")}{crown}",
                    right = !player.isConnected ? "[bars0] coming back" : $"{(player.isReady ? "<good>[check] ready<>" : "not ready")}   {pad}  {Words.Bars(player.ping / 1000.0)}",
                    isMine = player.number == seat, isFaint = !player.isConnected,
                });
            }
            return rows.ToArray();
        }

        static readonly string[] ColorNames = { "orange", "sky blue", "yellow", "purple", "green", "red", "white", "blue" };

        static string ColorName(int seat) => seat < 0 ? "on its way" : ColorNames[seat % ColorNames.Length];

        IEnumerator ChangeRules()
        {
            var page = new CardPage { title = "The race", footer = "[B] Back" };
            stage.Card.Show(page);
            while (Is(RoomPhase.Lobby) && client.IsLeader)
            {
                RoomPlan plan = Sheet.plan;
                page.items = new[] { "OK", "Distance", "Sparks", "Night", "Who can come" };
                page.details = new[] { null, $"{plan.metres} m", plan.hasSparks ? "on" : "off", plan.isNight ? "on" : "off", plan.isPrivate ? "[lock] with the code" : "everybody" };
                bool pressed = stage.MoveThrough(page);
                int side = pressed ? 1 : stage.Buttons.StepAside;
                Frame();
                if (stage.Buttons.Back || pressed && page.selected == 0)
                {
                    if (stage.Buttons.Back) Sounds.Play(Sound.Undo);
                    break;
                }
                yield return null;
                if (side == 0 || page.selected == 0) continue;
                if (!pressed) Sounds.Play(Sound.Move);
                if (page.selected == 1) plan.metres = Together.NextDistance(plan.metres, side);
                else if (page.selected == 2) plan.hasSparks = !plan.hasSparks;
                else if (page.selected == 3) plan.isNight = !plan.isNight;
                else plan.isPrivate = !plan.isPrivate;
                client.SetPlan(plan);
                PlayerFile.Plan = plan;
            }
            yield return null;
        }

        // ------------------------------------------------------------------ the race

        IEnumerator ToTheStart()
        {
            SetWidth();
            stage.Card.Hide();
            stage.Card.IsAside = false;
            race.LineUp(seat);
            bool isSet = false;
            while (Is(RoomPhase.ToTheStart) && !OthersRace)
            {
                // It can fly there out of the hand, and that takes a moment. After a lost connection the server has to hear it again.
                if (client.State != LinkState.InRoom) isSet = false;
                else if (!isSet && !stage.Hand.IsBusy)
                {
                    isSet = true;
                    client.SetOnStartLine(true);
                }
                race.Wait();
                Frame();
                yield return null;
            }
        }

        IEnumerator Race()
        {
            if (race.Run == null) race.LineUp(seat);
            while ((Is(RoomPhase.CountDown) || Is(RoomPhase.Racing)) && !OthersRace)
            {
                race.Update(seat);
                race.ShowBoard(seat);
                Frame();
                if (menu == null && stage.Buttons.Menu) OpenMenu();
                yield return null;
            }
            CloseMenu();
        }

        IEnumerator Watch()
        {
            SetWidth();
            race.Watch();
            drives = true;
            stage.Card.IsAside = true;
            stage.Card.Show(new CardPage { title = "The race is on", text = "Drive around and watch. You are in the next one.", footer = $"{PadMenu.MenuButton} Menu" });
            while (OthersRace)
            {
                stage.Seat.Driver = menu == null ? Driver.Player : Driver.Nobody;
                race.ShowBoard(seat);
                Frame();
                if (menu == null && stage.Buttons.Menu) OpenMenu();
                yield return null;
            }
            CloseMenu();
            stage.Card.Hide();
            stage.Card.IsAside = false;
        }

        IEnumerator Results()
        {
            race.Finish(seat);
            SeatSheet me = Me();
            stage.Seat.Driver = Driver.Robot;
            var page = new CardPage { title = me.place == 1 ? "You win!" : me.place > 0 ? $"You are {Words.Place(me.place)}" : "The race is over" };
            stage.Card.Show(page);
            stage.Buttons.Rest(1f);
            bool wantsAgain = false;
            while (Is(RoomPhase.Results))
            {
                double left = System.Math.Max(Sheet.phaseEndsAt - client.RoomTime, 0.0);
                wantsAgain = Me().isReady;
                page.text = client.State == LinkState.ComingBack ? "The connection broke. Coming back..." : wantsAgain ? "Waiting for the others..." : $"Back to the lobby in {left:0}";
                page.rows = Places();
                page.items = new[] { wantsAgain ? "Not now" : "Race again", LeaveRoom };
                if (stage.MoveThrough(page))
                {
                    if (page.selected == 0) client.SetReady(!wantsAgain);
                    else client.Leave();
                }
                race.ShowBoard(seat);
                Frame();
                yield return null;
            }
            stage.Card.Hide();
        }

        CardRow[] Places()
        {
            var order = new List<SeatSheet>(Sheet.seats.FindAll(player => player.races));
            order.Sort((a, b) => (a.place == 0 ? 99 : a.place).CompareTo(b.place == 0 ? 99 : b.place));
            rows.Clear();
            foreach (SeatSheet player in order)
                rows.Add(new CardRow
                {
                    mark = CarColors.Of(player.number), left = $"{(player.place > 0 ? Words.Place(player.place) : "-")}   {player.Label}{(player.number == seat ? " (you)" : "")}",
                    right = $"{(player.isReady ? "<good>[check]<>   " : "")}{(player.finishedAt > 0f ? Stage.Clock(player.finishedAt) : "not there")}", isMine = player.number == seat, isFaint = !player.isConnected,
                });
            return rows.ToArray();
        }

        // ------------------------------------------------------------------ the menu during a race. The race goes on.

        void OpenMenu()
        {
            Sounds.Play(Sound.Press);
            below = stage.Card.Page;
            menu = new CardPage { title = "Menu", text = "The race goes on while you read this." };
            stage.Card.IsAside = false;
            stage.Card.Show(menu);
            race.IsHeldUp = true;
        }

        void CloseMenu()
        {
            if (menu == null) return;
            menu = null;
            stage.Card.IsAside = below != null;
            stage.Card.Show(below);
            race.IsHeldUp = false;
        }

        void RunMenu()
        {
            if (menu == null || Sheet == null) return;
            menu.rows = Players();
            menu.items = new[] { "Go on", $"Driving help: {(stage.Help.enabled ? "on" : "off")}", LeaveRoom };
            bool pressed = stage.MoveThrough(menu);
            if (stage.Buttons.Back || pressed && menu.selected == 0) CloseMenu();
            else if (pressed && menu.selected == 1) stage.SwitchHelp();
            else if (pressed) client.Leave();
        }
    }
}
