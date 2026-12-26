// Temporary. Written by Claude to play the game with pretended Quest controllers: only the right one, both, none, and only the
// left one. Everything here goes through them, the menus as well as the driving.
using System;
using System.Collections;
using System.Reflection;
using RoomRacer.Online;
using UnityEngine;

namespace RoomRacer
{
    public sealed class PlayQuest : MonoBehaviour
    {
        // The card hangs 17 degrees down. The pointer goes along with the head here, and must not touch it by accident.
        const float LooksAtCard = 12f;
        const float LooksAtFloor = 52f;

        Game game;
        TrackBuilder builder;
        CarOnTrack racer;
        Func<string, IEnumerator> snap;
        Action<bool> look;
        QuestPad left, right;
        bool usesLeft;
        Transform rig;
        OnlineSettings settings;
        string serversBefore;
        int wrong;

        public void Begin(Game game, TrackBuilder builder, CarOnTrack racer, Func<string, IEnumerator> snap, Action makeRoad, Action<bool> look, Action done)
        {
            this.game = game;
            this.builder = builder;
            this.racer = racer;
            this.snap = snap;
            this.look = look;
            rig = Camera.main.transform.root;
            QuestPads.Source = isLeft => isLeft ? left : right;
            right.isThere = true;
            StartCoroutine(Show.Guard(Play(makeRoad, done), done));
            StartCoroutine(StopAfter(240f, done));
        }

        static IEnumerator StopAfter(float seconds, Action done)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Show.Say($"!! WRONG: stopped after {seconds} s");
            done();
        }

        CardPage Page() => game.Stage?.Card.Page;
        string Title() => Page() == null ? "" : Page().title ?? "";
        float Speed => racer.Car.Speed;
        static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);
        static object Get(object from, string name) => from?.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(from);

        void Check(bool isRight, string what)
        {
            if (!isRight) wrong++;
            Show.Say($"{(isRight ? "ok" : "!! WRONG")}: {what}");
        }

        IEnumerator Until(Func<bool> ready, float most, string why)
        {
            for (float t = 0f; t < most && !ready(); t += Mathf.Min(Time.unscaledDeltaTime, 0.1f)) yield return null;
            Check(ready(), why + (ready() ? "" : $". Card: {Title()} | {Page()?.text}"));
        }

        void Turn(float down) => rig.rotation = Quaternion.Euler(down, 0f, 0f);

        IEnumerator Picture(string name)
        {
            Turn(LooksAtCard);
            yield return Wait(0.6f);
            yield return snap(name);
            Turn(LooksAtFloor);
            yield return Wait(0.1f);
        }

        IEnumerator Tap(Action<bool> button, float seconds = 0.12f)
        {
            button(true);
            yield return Wait(seconds);
            button(false);
            yield return Wait(0.22f);
        }

        void Lower(bool on)
        {
            if (usesLeft) left.lower = on;
            else right.lower = on;
        }

        void Upper(bool on)
        {
            if (usesLeft) left.upper = on;
            else right.upper = on;
        }

        void Stick(Vector2 to)
        {
            if (usesLeft) left.stick = to;
            else right.stick = to;
        }

        void Trigger(float to)
        {
            if (usesLeft) left.trigger = to;
            else right.trigger = to;
        }

        // Goes through the menu with the stick, and presses A, or X on the left one.
        IEnumerator Choose(string item)
        {
            CardPage page = Page();
            int at = page == null ? -1 : Array.FindIndex(page.items, one => one.Contains(item));
            if (at < 0)
            {
                Check(false, $"there is '{item}' on {Title()}: {(page == null ? "" : string.Join(" / ", page.items))}");
                yield break;
            }
            for (int i = 0; i < 14 && Page() == page && page.selected != at; i++)
            {
                bool goesDown = page.selected < at;
                yield return Tap(on => Stick(on ? new Vector2(0f, goesDown ? -1f : 1f) : Vector2.zero));
            }
            Check(Page() == page && page.selected == at, $"the stick reaches '{item}'");
            yield return Tap(Lower);
            yield return Wait(0.2f);
        }

        IEnumerator Drives(string who, float seconds = 1.1f)
        {
            Trigger(1f);
            yield return Wait(seconds);
            Check(Speed > 0.3f, $"{who}: the trigger drives the car, {Speed:0.0} m/s");
            Trigger(0f);
        }

        // Until it stands. The grip would drive backwards after that.
        IEnumerator Brakes(Action<float> grip)
        {
            grip(1f);
            float started = Time.unscaledTime;
            while (Speed > 0.15f && Time.unscaledTime < started + 3f) yield return null;
            grip(0f);
            float took = Time.unscaledTime - started;
            yield return Wait(0.9f);
            Check(Mathf.Abs(Speed) < 0.25f, $"the grip stops it after {took:0.0} s, now {Speed:0.00} m/s");
        }

        IEnumerator Play(Action makeRoad, Action done)
        {
            Progress.HasMetMira = true;
            PlayerPrefs.DeleteKey("RoomRacer.online.agreed");
            Turn(LooksAtFloor);
            yield return Until(() => Title() == "ROOM RACER", 30f, "the main menu is there");
            if (builder.Layout.Points.Count == 0) makeRoad();
            yield return Wait(0.6f);

            // ---- only the right one
            Check(InHands.Kind == InputKind.QuestControllers && InHands.Now.Name == "Right Quest controller", $"found: {InHands.Now?.Name}");
            Show.Say("   " + PadMenu.Keys().Replace("\n", " | "));
            yield return Picture("01_right");
            yield return Choose("Settings");
            yield return Choose("Controllers");
            Check(Title() == "Controllers", $"on the page {Title()}");
            yield return Picture("02_page");
            yield return Choose("Try it out");
            right.trigger = 0.7f;
            right.stick = new Vector2(-0.6f, 0f);
            right.lower = true;
            yield return Wait(0.3f);
            Check(InHands.Now.Read(PadUse.Gas) > 0.65f && InHands.Now.Read(PadUse.Steer) < -0.5f && InHands.Now.Read(PadUse.Boost) > 0.5f, "gas, steering and boost show up");
            yield return Picture("03_try");
            right = new QuestPad { isThere = true };
            yield return Tap(Upper, 1.3f);
            Check(Title() == "Controllers", $"holding B goes back, now {Title()}");
            yield return Tap(Upper);
            yield return Tap(Upper);
            Check(Title() == "ROOM RACER", $"B twice, now {Title()}");

            // ---- free driving with one hand
            int putBacks = 0;
            racer.WasPutBack += asked => putBacks += asked ? 1 : 0;
            look(true);
            var steps = (Steps)Get(game, "steps");
            steps.Run((IEnumerator)typeof(Game).GetMethod("FreeDrive", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null));
            yield return Until(() => Title() == "Take the car", 10f, "the car can be taken");
            yield return Wait(0.6f);
            yield return Tap(Lower);
            yield return Until(() => game.Stage.Seat.Driver == Driver.Player, 10f, "free driving has begun");
            yield return Wait(0.5f);
            Check(builder.IsLocked, "with one hand the road stays as it is");
            yield return snap("10_free");
            yield return Drives("right hand");
            yield return snap("11_free");
            yield return Tap(on => right.stickPressed = on);
            Check(putBacks == 1, $"pressing the stick puts the car back: {putBacks}");
            yield return Wait(0.6f);
            yield return Drives("right hand again");
            yield return Brakes(to => right.grip = to);
            yield return Tap(Upper, 0.3f);
            Check(!game.IsPaused, "a short B doesn't pause");
            right.upper = true;
            yield return Wait(1.1f);
            Check(game.IsPaused, "holding B pauses");
            right.upper = false;
            yield return Wait(0.3f);
            yield return snap("12_pause");
            right.upper = true;
            yield return Wait(1.4f);
            Check(!game.IsPaused, "B goes on, and doesn't pause again while it is held");
            right.upper = false;
            yield return Wait(0.3f);

            // ---- both
            left.isThere = true;
            yield return Wait(0.5f);
            Check(!builder.IsLocked, "with both hands the road can be changed again");
            Check(InHands.Now.Name == "Quest controllers", $"found: {InHands.Now.Name}");
            right.trigger = 1f;
            yield return Wait(0.8f);
            right.trigger = 0f;
            Check(Mathf.Abs(Speed) < 0.25f, $"now the right hand draws, and the car stands: {Speed:0.0} m/s");
            usesLeft = true;
            yield return Drives("left hand");
            yield return snap("13_both");

            // ---- none
            left = right = default;
            yield return Wait(0.6f);
            Check(game.IsPaused, "it waits when nothing is there to drive with");
            yield return Wait(3f);
            yield return snap("14_nothing");

            // ---- only the left one
            left.isThere = true;
            yield return Wait(0.5f);
            yield return snap("15_left");
            Check(InHands.Now != null && InHands.Now.Name == "Left Quest controller", $"found: {InHands.Now?.Name}");
            yield return Tap(Lower);
            Check(!game.IsPaused, "X goes on");
            yield return Drives("left hand alone");
            yield return Tap(on => left.menu = on);
            Check(game.IsPaused, "its menu button pauses");
            yield return Wait(0.3f);
            look(false);
            Turn(LooksAtFloor);
            yield return Wait(0.4f);
            yield return Choose("Main menu");
            yield return Until(() => Title() == "ROOM RACER", 5f, "the left hand alone gets to the main menu");

            // ---- a race with others, again with the right hand alone
            left = default;
            usesLeft = false;
            right.isThere = true;
            yield return Wait(0.6f);
            var together = FindAnyObjectByType<Together>();
            settings = (OnlineSettings)Get(together, "settings");
            serversBefore = settings.servers;
            settings.servers = "1|Mumbai|127.0.0.1|7801\n2|Frankfurt|127.0.0.1|7811";
            Show.RunScenario?.Invoke("scenario_together.txt");
            yield return Wait(6f);
            yield return Choose("Play together");
            yield return Until(() => Page() != null && Page().items.Length == 2, 5f, "it asks before it goes online");
            yield return Choose("That's fine");
            yield return Until(() => Page() != null && Page().items.Length > 4, 30f, "a room is in the list");
            yield return Choose("Quick race");
            yield return Until(() => together.Client != null && together.Client.State == LinkState.InRoom && Title().StartsWith("Room"), 25f, "the lobby");
            yield return Wait(0.8f);
            yield return Picture("20_lobby");
            yield return Choose("I'm ready");
            look(true);
            yield return Until(() => together.Client.Sheet != null && together.Client.Sheet.phase == RoomPhase.CountDown, 60f, "the countdown");
            yield return Until(() => together.Client.Sheet.phase == RoomPhase.Racing || together.Client.RoomTime > together.Client.Sheet.startsAt + 0.2, 12f, "GO");
            Check(builder.IsLocked && racer.Car.gameObject.activeInHierarchy, "the car is on the road");
            yield return Drives("the race with others, right hand alone", 1.6f);
            yield return snap("21_race");
            Show.Say($"quest finished, {wrong} wrong");
            done();
        }

        void OnDestroy()
        {
            if (settings != null) settings.servers = serversBefore;
            QuestPads.UseReal();
        }
    }
}
