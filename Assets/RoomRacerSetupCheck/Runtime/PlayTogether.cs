// Temporary. Written by Claude to play the online part by itself, against robot players in other programs.
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using RoomRacer.Online;
using UnityEngine;

namespace RoomRacer
{
    public sealed class PlayTogether : MonoBehaviour
    {
        Game game;
        TrackBuilder builder;
        CarOnTrack racer;
        AutoButtons buttons;
        Func<string, IEnumerator> snap;
        Together together;
        OnlineSettings settings;
        string serversBefore;
        StreamWriter notes;
        float noteAt;
        readonly float[] fastest = new float[Room.MostPlayers];
        readonly float[] before = new float[Room.MostPlayers];

        static object Get(object from, string name) => from?.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(from);

        CardPage Page() => game.Stage?.Card.Page;
        string Title() => Page() == null ? "" : Page().title ?? "";
        RoomClient Client => together.Client;
        RoadRun Run => Get(Get(together, "visit"), "race") is object race ? (RoadRun)race.GetType().GetProperty("Run").GetValue(race) : null;

        public void Begin(Game game, TrackBuilder builder, CarOnTrack racer, AutoButtons buttons, string what, Func<string, IEnumerator> snap, Action makeRoad, Action<bool> look, Action done)
        {
            this.game = game;
            this.builder = builder;
            this.racer = racer;
            this.buttons = buttons;
            this.snap = what.Contains("film") ? NoPicture : snap;
            buttons.rests = true;
            StartCoroutine(Show.Guard(Play(what, makeRoad, look, done), done));
            StartCoroutine(StopAfter(300f, done));
        }

        // A picture takes a moment, and a film of the race shouldn't stumble.
        static IEnumerator NoPicture(string name)
        {
            yield break;
        }

        static bool Try(Func<bool> ready)
        {
            try
            {
                return ready();
            }
            catch (NullReferenceException)
            {
                return false;
            }
        }

        IEnumerator Until(Func<bool> ready, float most, string why)
        {
            float start = Time.unscaledTime;
            while (!Try(ready) && Time.unscaledTime < start + most) yield return null;
            if (!Try(ready)) Show.Say($"!! waited {most} s for: {why}. Card: {Title()} | {Page()?.text}");
        }

        static IEnumerator StopAfter(float seconds, Action done)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Show.Say($"!! stopped after {seconds} s");
            done();
        }

        IEnumerator Choose(string item)
        {
            CardPage page = Page();
            int at = page == null ? -1 : Array.FindIndex(page.items, one => one.Contains(item));
            if (at < 0)
            {
                Show.Say($"!! no item {item} on {Title()}: {(page == null ? "" : string.Join(" / ", page.items))}");
                yield break;
            }
            for (int i = 0; i < 12 && Page() == page && page.selected != at; i++)
            {
                buttons.Do(page.selected < at ? "down" : "up");
                yield return new WaitForSecondsRealtime(0.2f);
                at = Array.FindIndex(page.items, one => one.Contains(item));
            }
            buttons.Do("ok");
            yield return new WaitForSecondsRealtime(0.35f);
        }

        IEnumerator Play(string what, Action makeRoad, Action<bool> look, Action done)
        {
            Progress.HasMetMira = true;
            PlayerPrefs.DeleteKey("RoomRacer.online.agreed");
            bool isRelay = what.Contains("relay");
            bool hosts = what.Contains("host") || isRelay;
            yield return new WaitForSeconds(1f);
            if (builder.Layout.Points.Count == 0) makeRoad();
            together = FindAnyObjectByType<Together>();
            if (together == null)
            {
                Show.Say("!! the game has no Together");
                done();
                yield break;
            }
            settings = (OnlineSettings)Get(together, "settings");
            serversBefore = settings.servers;
            settings.servers = hosts ? "" : what.Contains("bad") ? "1|Mumbai|127.0.0.1|7901" : "1|Mumbai|127.0.0.1|7801\n2|Frankfurt|127.0.0.1|7811";
            Directory.CreateDirectory("Logs/RoomRacer/net");
            yield return Until(() => Title() == "ROOM RACER", 20f, "the main menu");
            Show.RunScenario?.Invoke(what.Contains("film") ? "scenario_film.txt" : isRelay ? "scenario_togetherrelay.txt" : hosts ? "scenario_togetherhost.txt" : what.Contains("bad") ? "scenario_togetherbad.txt" : "scenario_together.txt");
            yield return snap("01_menu");
            yield return Choose("Settings");
            yield return snap("02_settings");
            buttons.Do("back");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Choose("Play together");

            // The first time it asks whether it may go online.
            yield return Until(() => Page() != null && Page().items.Length == 2, 5f, "the question before going online");
            yield return snap("02_question");
            yield return Choose("That's fine");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return snap("03_looking");
            if (!hosts)
            {
                yield return Choose("Enter a code");
                buttons.Do("ok", "right", "ok", "down", "ok");
                yield return new WaitForSecondsRealtime(1f);
                yield return snap("04_code");
                buttons.Do("back");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Choose("My name");
                yield return snap("05_name");
                buttons.Do("back");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Until(() => Page() != null && Page().items.Length > 4, 30f, "a room in the list");
                yield return new WaitForSecondsRealtime(3f);
                yield return snap("06_rooms");
                yield return Choose("Quick race");
            }
            else
            {
                if (isRelay) yield return Until(() => RelayRooms.Here != null && RelayRooms.Here.IsReady, 20f, "the cloud");
                yield return Choose("Make a room");
                yield return new WaitForSecondsRealtime(0.5f);
                yield return snap("04_make");
                yield return Choose("Open it");
            }
            yield return Until(() => Client != null && Client.State == LinkState.InRoom && Title().StartsWith("Room"), 25f, "the lobby");
            notes = new StreamWriter("Logs/RoomRacer/net/me.notes", false);
            Show.Say($"in room {Client.Sheet?.code}, seat {Client.MySeat}, server {Client.ServerName} {Client.ServerKind}, host {Client.IsHost}");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return snap("10_lobby");
            look(true);
            racer.gameObject.AddComponent<RobotCarInput>();
            yield return Choose("Drive around");
            yield return Until(() => Client.Sheet != null && Client.Sheet.seats.Count > (hosts && !what.Contains("film") ? 2 : 3), 60f, "the others in the room");
            yield return new WaitForSecondsRealtime(4f);
            yield return snap("11_drive");
            yield return new WaitForSecondsRealtime(2f);
            yield return snap("12_drive");
            buttons.Do("menu");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Choose("I'm ready");
            yield return snap("13_ready");
#if UNITY_EDITOR
            if (what.Contains("film")) gameObject.AddComponent<FilmRace>().Begin(() => Client, () => Run);
#endif
            yield return Until(() => Client.Sheet.phase == RoomPhase.ToTheStart, 25f, "the way to the start");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return snap("20_start");
            yield return Until(() => Client.Sheet.phase == RoomPhase.CountDown, 30f, "the countdown");
            yield return Until(() => Client.RoomTime > Client.Sheet.startsAt - 1.6, 6f, "two");
            yield return snap("21_count");
            yield return Until(() => Client.RoomTime > Client.Sheet.startsAt + 0.3, 6f, "go");
            yield return snap("22_go");
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSecondsRealtime(2.7f);
                yield return snap($"3{i}_race");
                if (i != 1 || what.Contains("film")) continue;

                // Meta's menu in the middle of a race with others: nobody waits, and the car rolls out.
                var driver = racer.GetComponent<CarDriver>();
                Show.Say($"away: speed {racer.Car.Speed:0.0}");
                Show.Meta("InputFocusLost");
                yield return new WaitForSecondsRealtime(2f);
                bool isRight = Time.timeScale == 1f && !AudioListener.pause && Client.State == LinkState.InRoom && !driver.IsDriving && driver.Wish.gas == 0f;
                Show.Say($"{(isRight ? "right" : "!! WRONG")}: the race goes on without the player. Speed {racer.Car.Speed:0.0}, card {Title()}, time {Time.timeScale}");
                yield return snap("32_away");
                Show.Meta("InputFocusAcquired");
                yield return new WaitForSecondsRealtime(1.5f);
                Show.Say($"{(racer.Car.Speed > 0.3f ? "right" : "!! WRONG")}: back again. Speed {racer.Car.Speed:0.0}");
            }
            if (!what.Contains("film"))
            {
                buttons.Do("menu");
                yield return new WaitForSecondsRealtime(0.5f);
                yield return snap("35_menu");
                buttons.Do("back");
            }
            yield return Until(() => Client.Sheet.phase == RoomPhase.Results || Run != null && Run.HasFinished, 90f, "my finish");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return snap("40_finish");
            yield return Until(() => Client.Sheet.phase == RoomPhase.Results, 60f, "the results");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return snap("41_results");
            if (Client.Sheet != null && Client.Sheet.Find(Client.MySeat, out SeatSheet me)) Show.Say($"my place {me.place}, time {me.finishedAt:0.00}, ping {Client.Ping * 1000.0:0} ms, epoch {Client.Sheet.epoch}");
            yield return Choose("Leave the room");
            yield return new WaitForSecondsRealtime(1f);
            yield return snap("50_after");
            Show.Say($"after leaving: {Client?.State}, card {Title()}");
            if (isRelay && !what.Contains("film"))
            {
                // Settings > Privacy > Delete my number, with the number that this computer just got.
                Show.Say($"the cloud knows this computer: {RelayRooms.Here.IsKnown}");
                buttons.Do("back");
                yield return Until(() => Title() == "ROOM RACER", 5f, "the main menu again");
                yield return Choose("Settings");
                yield return Choose("Privacy");
                yield return snap("60_privacy");
                yield return Choose("Delete my number");
                yield return snap("61_ask");
                yield return Choose("Delete it");
                yield return Until(() => Page() != null && Page().items.Length == 1, 25f, "the number to be deleted");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return snap("62_deleted");
                Show.Say($"it says: {Page()?.text} The cloud still knows this computer: {RelayRooms.Here.IsKnown}, agreed: {PlayerPrefs.GetInt("RoomRacer.online.agreed", 0)}");
            }
            settings.servers = serversBefore;
            notes.Dispose();
            notes = null;
            done();
        }

        void OnDestroy()
        {
            if (settings != null) settings.servers = serversBefore;
            notes?.Dispose();
        }

        // The same lines as the robots write, so the same tool can compare them.
        RoomClient told;

        void LateUpdate()
        {
            if (together != null && Client != null && told != Client)
            {
                told = Client;
                Client.Log = text => Show.Say("net: " + text);
            }
            if (notes == null || Client == null) return;
            for (int seat = 0; seat < Room.MostPlayers; seat++)
            {
                if (seat == Client.MySeat || !Client.ShowCar(seat, out CarReport car)) continue;
                fastest[seat] = Mathf.Max(fastest[seat], Mathf.Abs(car.way - before[seat]) / Mathf.Max(Time.unscaledDeltaTime, 0.004f));
                before[seat] = car.way;
            }
            if (Time.unscaledTime < noteAt) return;
            noteAt = Time.unscaledTime + 0.1f;
            var line = new System.Text.StringBuilder();
            void Add(FormattableString text) => line.Append(text.ToString(CultureInfo.InvariantCulture));
            Add($"{DateTime.UtcNow.TimeOfDay.TotalSeconds:0.000} {Client.RoomTime:0.000} {Client.State} {(Client.Sheet == null ? "-" : Client.Sheet.phase.ToString())} {(Client.Sheet == null ? 0 : Client.Sheet.epoch)} {Client.MySeat} {(Run == null ? 0f : Run.Way):0.000} {Client.Ping * 1000.0:0}");
            for (int seat = 0; seat < Room.MostPlayers; seat++)
            {
                if (seat != Client.MySeat && Client.ShowCar(seat, out CarReport car)) Add($" {seat}:{car.time:0.000}:{car.way:0.000}:{fastest[seat]:0.0}");
                fastest[seat] = 0f;
            }
            notes.WriteLine(line);
        }
    }
}
