using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// Playing together: finding rooms, opening one, going in with a code. What happens inside a room is in Room Visit.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Together")]
    public sealed class Together : GameMode
    {
        // More rooms than this don't fit on the card.
        const int MostListed = 4;

        // A server farther away than this is not fun to race on (seconds, there and back).
        const double SlowPing = 0.25;

        const float LongestSearch = 6f;
        const int CodeLength = 6;

        // The servers get so long to delete a number (seconds).
        const float LongestGoodbye = 20f;

        [SerializeField] OnlineSettings settings;

        readonly List<Listed> listed = new List<Listed>();
        readonly List<string> items = new List<string>();
        readonly List<string> details = new List<string>();
        Stage stage;
        RoomClient client;
        RoomVisit visit;

        struct Listed
        {
            public FoundServer server;
            public RoomCard room;
        }

        public override string Title => "Play together";

        /// <summary>The connection, while this mode is on. Otherwise null.</summary>
        public RoomClient Client => client;

        public override IEnumerator Play(Stage newStage)
        {
            stage = newStage;
            if (!PlayerFile.HasAgreed)
            {
                // Nothing goes out before this. One yes is enough.
                yield return stage.Choose(new CardPage { title = "Play together", text = SettingsMenu.OnlinePrivacy, items = new[] { "That's fine", "Not now" } }, true);
                bool agrees = stage.Picked == 0;
                stage.Picked = 0;
                if (!agrees) yield break;
                PlayerFile.HasAgreed = true;
            }
            yield return stage.NeedRoad(false);
            client = RoomClient.Make(settings, PlayerFile.Key, PlayerFile.Name, ServerList.Parse(settings.servers));
            visit = new RoomVisit(stage, client);
            for (;;)
            {
                yield return Lounge();
                if (client.State == LinkState.Alone) break;
                yield return GoIn();
                bool wasIn = client.State == LinkState.InRoom;
                if (wasIn) yield return visit.Stay();
                if (client.Problem == Refusal.None && !client.WasLost) continue;
                (string title, string text) = Words.Why(client.Problem, client.WasLost, wasIn);
                Sounds.Play(Sound.Lose);
                yield return stage.Choose(new CardPage { title = title, text = text, items = new[] { "OK" } });
            }
            Close();
            stage.Picked = 0;
        }

        // Also while it looks for rooms: a connection doesn't wait.
        public override bool IsWithOthers => client != null;

        public override bool IsKnownOutside => RelayRooms.Here != null && RelayRooms.Here.IsKnown;

        public override IEnumerator Forget(Stage asking)
        {
            const string Title = "Delete my number";
            yield return asking.Choose(new CardPage
            {
                title = Title, items = new[] { "Delete it", "Keep it" },
                text = "Unity's servers forget the number of this headset, and your made-up name goes too. You can still play together later. Then you get new ones.",
            }, true);
            if (asking.Picked != 0) yield break;
            bool isDone = false, isGone = false;
            RelayRooms.Here.Forget(worked =>
            {
                isGone = worked;
                isDone = true;
            });
            asking.Card.Show(new CardPage { title = Title, text = "One moment..." });
            for (float waited = 0f; !isDone && waited < LongestGoodbye; waited += Time.unscaledDeltaTime) yield return null;
            if (isGone) PlayerFile.StartOver();
            Sounds.Play(isGone ? Sound.Gate : Sound.Denied);
            yield return asking.Choose(new CardPage
            {
                title = Title, items = new[] { "OK" }, text = isGone ? "Done. The number is deleted." : "That didn't work, because Unity's servers can't be reached. Nothing was deleted. Try again later.",
            }, true);
        }

        void OnDestroy() => Close();

        void Close()
        {
            visit?.Close();
            visit = null;
            if (client != null) Destroy(client.gameObject);
            client = null;
        }

        // ------------------------------------------------------------------ the list of rooms

        // Ends with the client on its way into a room, or alone when the player goes back to the main menu.
        IEnumerator Lounge()
        {
            stage.CleanUp();
            stage.Music.Play(Tune.Calm);
            stage.Seat.Driver = Driver.Robot;
            client.Finder.LookFor(0);
            var page = new CardPage { title = "Play together", footer = "[B] Back" };
            stage.Card.Show(page);
            yield return null;
            string selected = "quick";
            for (;;)
            {
                client.Pad = Pads.Kind;
                List<string> keys = List(page, selected);
                bool chose = stage.MoveThrough(page);
                selected = keys[page.selected];
                if (stage.Buttons.Back)
                {
                    Sounds.Play(Sound.Undo);
                    stage.Card.Hide();
                    yield break;
                }
                yield return null;
                if (!chose) continue;
                switch (selected)
                {
                    case "quick": QuickRace(); break;
                    case "open": yield return MakeRoom(); break;
                    case "code": yield return EnterCode(); break;
                    case "name": yield return ChooseName(); break;
                    default:
                        int at = listed.FindIndex(one => one.room.id.ToString() == selected);
                        if (at >= 0 && !listed[at].room.IsFull) client.Join(listed[at].server, listed[at].room);
                        else Sounds.Play(Sound.Denied);
                        break;
                }
                if (client.State != LinkState.Alone) yield break;
                stage.Card.Show(page);
                yield return null;
            }
        }

        // Rooms come and go while the player looks. The chosen line stays the chosen one, wherever it is now.
        List<string> List(CardPage page, string selected)
        {
            var keys = new List<string>();
            items.Clear();
            details.Clear();
            void Add(string key, string item, string detail)
            {
                keys.Add(key);
                items.Add(item);
                details.Add(detail);
            }

            FindRooms();
            Add("quick", "Quick race", null);
            for (int i = 0; i < listed.Count && i < MostListed; i++)
            {
                RoomCard room = listed[i].room;
                string where = listed[i].server.IsOnWifi ? "[wifi]" : "[globe]";
                string now = room.IsFull ? "full" : room.phase == RoomPhase.Lobby ? Words.Plan(room.plan) : "[flag] racing";
                Add(room.id.ToString(), $"{where} {room.leader}", $"{now}   [people] {room.players}/{Room.MostPlayers}");
            }
            Add("open", "Make a room", null);
            Add("code", "Enter a code", null);
            Add("name", "My name", client.Name.ToString());
            page.items = items.ToArray();
            page.details = details.ToArray();
            page.selected = Mathf.Max(keys.IndexOf(selected), 0);
            page.text = Status();
            return keys;
        }

        string Status()
        {
            string pad = $"You drive with  {Words.Pad(client.Pad)}";
            if (listed.Count > 0) return pad;
            if (Application.internetReachability == NetworkReachability.NotReachable) return "The Wi-Fi is off. Switch it on to play together.";
            if (!client.Finder.HasLooked) return "Looking for rooms...";
            string where = Places.Count > 1 ? "for everybody" : "on this Wi-Fi";
            return $"No open rooms yet. Quick race opens one {where}.\n{pad}";
        }

        void FindRooms()
        {
            listed.Clear();
            foreach (FoundServer server in client.Finder.Found())
            {
                if (!server.FitsThisVersion) continue;
                foreach (RoomCard room in server.card.rooms)
                    if (!room.plan.isPrivate && room.players > 0) listed.Add(new Listed { server = server, room = room });
            }

            // Rooms with free seats first, then the fullest, then the nearest.
            listed.Sort((a, b) => a.room.IsFull != b.room.IsFull ? a.room.IsFull.CompareTo(b.room.IsFull)
                : a.server.ping > SlowPing != b.server.ping > SlowPing ? a.server.ping.CompareTo(b.server.ping)
                : a.room.players != b.room.players ? b.room.players.CompareTo(a.room.players) : a.server.ping.CompareTo(b.server.ping));
        }

        // A server on the internet lets everybody find the room. A computer at home comes next, and else this headset does it.
        FoundServer BestServer()
        {
            FoundServer best = null;
            foreach (FoundServer server in client.Finder.Found())
            {
                if (!server.FitsThisVersion || server.card.load >= 100 || server.card.kind == ServerKind.Headset) continue;
                if (best == null || !server.IsOnWifi && best.IsOnWifi && server.ping < SlowPing) best = server;
            }
            return best;
        }

        void QuickRace()
        {
            FindRooms();
            foreach (Listed one in listed)
            {
                if (one.room.IsFull) continue;
                client.Join(one.server, one.room);
                return;
            }
            RoomPlan plan = PlayerFile.Plan;
            plan.isPrivate = false;
            Open(Places[0], plan);
        }

        // ------------------------------------------------------------------ where a new room can be

        enum Spot { Server, Relay, Home }

        // The best one first. A server of our own is the fairest. Through a relay one headset is the server, but friends anywhere can
        // come. And without the internet there is still the Wi-Fi.
        List<Spot> Places
        {
            get
            {
                var places = new List<Spot>();
                FoundServer best = BestServer();
                if (best != null && !best.IsOnWifi) places.Add(Spot.Server);
                else if (RelayRooms.Here != null && RelayRooms.Here.IsReady) places.Add(Spot.Relay);
                places.Add(Spot.Home);
                return places;
            }
        }

        void Open(Spot place, RoomPlan plan) => client.Open(place == Spot.Server ? BestServer() : place == Spot.Home ? HomeServer() : null, plan, place == Spot.Relay);

        string Name(Spot place)
        {
            switch (place)
            {
                case Spot.Server: return $"[globe] {BestServer()?.entry?.name}";
                case Spot.Relay: return "[globe] everywhere";
                default: return "[wifi] this Wi-Fi";
            }
        }

        // ------------------------------------------------------------------ opening a room

        IEnumerator MakeRoom()
        {
            RoomPlan plan = PlayerFile.Plan;
            bool isForAll = PlayerFile.IsForAll;
            var page = new CardPage { title = "Make a room", footer = "[B] Back" };
            stage.Card.Show(page);
            yield return null;
            for (;;)
            {
                List<Spot> places = Places;
                Spot place = places[isForAll ? 0 : places.Count - 1];
                page.text = isForAll && places.Count == 1 && RelayRooms.Here != null ? RelayRooms.Here.Trouble : null;
                page.items = new[] { "Open it", "Distance", "Sparks", "Night", "Who can come", "Where" };
                page.details = new[]
                {
                    null, $"{plan.metres} m", plan.hasSparks ? "on" : "off", plan.isNight ? "on" : "off", plan.isPrivate ? "[lock] with the code" : "everybody",
                    Name(place),
                };
                bool pressed = stage.MoveThrough(page);
                int side = pressed ? 1 : stage.Buttons.StepAside;
                if (stage.Buttons.Back)
                {
                    Sounds.Play(Sound.Undo);
                    yield break;
                }
                yield return null;
                if (side == 0) continue;
                if (!pressed) Sounds.Play(Sound.Move);
                switch (page.selected)
                {
                    case 0:
                        if (!pressed) continue;
                        PlayerFile.Plan = plan;
                        PlayerFile.IsForAll = isForAll;
                        Open(place, plan);
                        yield break;
                    case 1: plan.metres = NextDistance(plan.metres, side); break;
                    case 2: plan.hasSparks = !plan.hasSparks; break;
                    case 3: plan.isNight = !plan.isNight; break;
                    case 4: plan.isPrivate = !plan.isPrivate; break;
                    case 5:
                        if (places.Count > 1) isForAll = !isForAll;
                        else Sounds.Play(Sound.Denied);
                        break;
                }
            }
        }

        FoundServer HomeServer() => client.Finder.Found().Find(one => one.FitsThisVersion && one.IsOnWifi && one.card.kind == ServerKind.Computer && one.card.load < 100);

        public static ushort NextDistance(int metres, int side)
        {
            int count = RoomPlan.Distances.Length;
            int at = System.Array.IndexOf(RoomPlan.Distances, metres);
            return (ushort)RoomPlan.Distances[((at + side) % count + count) % count];
        }

        // ------------------------------------------------------------------ going in with a code

        IEnumerator EnterCode()
        {
            string typed = "";
            string message = "";
            var page = new CardPage
            {
                title = "Enter the code", columns = 3, selected = 4, footer = "[B] Back",
                items = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "[delete]", "0", "[check]" },
            };
            stage.Card.Show(page);
            yield return null;
            for (;;)
            {
                page.text = Spell(typed) + (message.Length > 0 ? "\n" + message : "\nYour friend sees it in the room.");
                bool pressed = stage.MoveThrough(page);
                if (stage.Buttons.Back)
                {
                    Sounds.Play(Sound.Undo);
                    client.Finder.LookFor(0);
                    yield break;
                }
                yield return null;
                if (!pressed) continue;
                message = "";
                if (page.selected == 9) typed = typed.Length > 0 ? typed.Substring(0, typed.Length - 1) : typed;
                else if (page.selected != 11 && typed.Length < CodeLength) typed += page.items[page.selected];
                if (typed.Length < CodeLength) continue;

                int code = int.Parse(typed);
                client.Finder.LookFor(code);
                float until = Time.unscaledTime + LongestSearch;
                while (Time.unscaledTime < until && !stage.Buttons.Back)
                {
                    page.text = Spell(typed) + "\nLooking for the room...";
                    FoundServer server = client.Finder.FindRoom(code, 0, out RoomCard room);
                    if (server != null && server.FitsThisVersion)
                    {
                        client.Join(server, room);
                        yield break;
                    }
                    yield return null;
                }
                client.Finder.LookFor(0);
                typed = "";
                message = "<danger>No room has this code. Is it still open?";
                Sounds.Play(Sound.Denied);
                yield return null;
            }
        }

        static string Spell(string typed)
        {
            var text = new System.Text.StringBuilder("<warm>");
            for (int i = 0; i < CodeLength; i++)
            {
                if (i == 3) text.Append("  ");
                text.Append(i < typed.Length ? typed[i] : '-').Append(' ');
            }
            return text.Append("<>").ToString();
        }

        // ------------------------------------------------------------------ the name

        IEnumerator ChooseName()
        {
            PlayerName name = client.Name;
            var page = new CardPage { title = "Who are you?", footer = "Nobody sees your real name.   [B] Back" };
            stage.Card.Show(page);
            yield return null;
            for (;;)
            {
                page.text = $"<warm>{name}";
                page.items = new[] { "First word", "Second word", "Surprise me", "OK" };
                page.details = new[] { PlayerName.First[name.FirstWord], PlayerName.Second[name.SecondWord], null, null };
                bool pressed = stage.MoveThrough(page);
                int side = pressed ? 1 : stage.Buttons.StepAside;
                bool isDone = stage.Buttons.Back || pressed && page.selected == 3;
                if (isDone)
                {
                    if (stage.Buttons.Back) Sounds.Play(Sound.Undo);
                    PlayerFile.Name = client.Name = name;
                    yield break;
                }
                yield return null;
                if (side == 0) continue;
                if (!pressed) Sounds.Play(Sound.Move);
                if (page.selected == 0) name = new PlayerName(name.FirstWord + side, name.SecondWord);
                else if (page.selected == 1) name = new PlayerName(name.FirstWord, name.SecondWord + side);
                else if (page.selected == 2 && pressed) name = PlayerName.Random(new System.Random());
            }
        }

        // ------------------------------------------------------------------ on the way

        IEnumerator GoIn()
        {
            var page = new CardPage { title = "Going in", items = new[] { "Cancel" } };
            stage.Card.Show(page);
            yield return null;
            while (client.State == LinkState.Connecting)
            {
                page.text = $"{(client.ServerKind == ServerKind.Internet ? $"[globe] {client.ServerName}" : client.ServerKind == ServerKind.Relay ? "[globe] Through the internet" : "[wifi] This Wi-Fi")}{Dots()}";
                if (stage.MoveThrough(page) || stage.Buttons.Back) client.Leave();
                yield return null;
            }
            stage.Card.Hide();
        }

        static string Dots() => new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
    }
}
