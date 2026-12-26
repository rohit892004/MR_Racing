using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Runs the game from the first hello to the end: the story, the menus, the races and free driving. What happens is
    /// written below as steps, from top to bottom. The words and the chapters are in the story asset.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Game")]
    public sealed class Game : MonoBehaviour
    {
        const float RivalLane = 0.1f;

        // Next to the road for this long, the car goes back during a race (seconds).
        const float OffRoadLimit = 2.2f;

        const float LongestWaitForFloor = 14f;

        // While the headset changes between hands and controllers, nothing is there for a blink (seconds).
        const float LongestGap = 0.6f;

        // In free driving the car can be picked up after it has stood still for this long (seconds).
        const float StandsStillFor = 1.2f;

        // Each lost try makes the next one this much easier.
        const float EasierPerTry = 0.12f;

        [SerializeField] GameLook look;

        readonly Steps steps = new Steps();
        readonly Course course = new Course();
        readonly SettingsMenu settings = new SettingsMenu();
        Stage stage;
        GameMode[] modes;
        Race race;
        int putBacks;
        int inARow;
        float lastCatch;
        float idleFor;
        float nextBeep;
        float stillFor;
        bool wasAhead;
        bool roadChanged;
        bool wasLocked;
        bool wasAside;
        bool padIsMissing;
        bool handsAreEmpty = true;
        float lastInHands = float.NegativeInfinity;
        bool isTurnedAway;
        bool isWaiting;
        CardPage pausePage;
        CardPage pageBefore;
        IEnumerator startAgain;

        public bool IsPaused => pausePage != null;

        /// <summary>The race that is going on, or null.</summary>
        public Race Race => race;

        /// <summary>The parts of the game. There from the first frame on.</summary>
        public Stage Stage => stage;

        Story Story => stage.Radio.Story;

        void Start()
        {
            var builder = FindAnyObjectByType<TrackBuilder>();
            var racer = FindAnyObjectByType<CarOnTrack>();
            if (builder == null || racer == null)
            {
                Debug.LogError("The game needs a Track Builder and a car in the scene. The Room Racer menu adds both.", this);
                enabled = false;
                return;
            }
            stage = new Stage(this, look, builder, racer);
            modes = GetComponentsInChildren<GameMode>();
            stage.Cleaned += OnCleaned;
            stage.Hand.PutDown += OnRoadChanged;
            stage.Builder.TrackChanged += OnRoadChanged;
            stage.Racer.WasPutBack += OnPutBack;
            stage.Racer.Car.Landed += OnLanded;
            stage.Sparks.Caught += OnSparkCaught;
            steps.Run(Begin());
        }

        void OnDestroy()
        {
            if (stage == null) return;
            stage.Hand.PutDown -= OnRoadChanged;
            stage.Builder.TrackChanged -= OnRoadChanged;
            stage.Racer.WasPutBack -= OnPutBack;
            stage.Racer.Car.Landed -= OnLanded;
            stage.Sparks.Caught -= OnSparkCaught;
            stage.Close();
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Update()
        {
            if (!isTurnedAway && StorePass.Here != null && StorePass.Here.Answer == StoreAnswer.No)
            {
                isTurnedAway = true;
                if (pausePage != null) GoOn();
                startAgain = null;
                steps.Run(TurnAway());
            }
            if (pausePage != null) RunPauseMenu();
            else if (startAgain != null && !Attention.IsHere) Pause();
            else if (startAgain != null && (stage.Buttons.Menu || HasLostPad()))
            {
                Sounds.Play(Sound.Press);
                Pause();
            }
            else steps.Update();
            WaitForPlayer();
            stage.Update();
        }

        // In the main menu, or while a road is made, there is nothing to pause. Everything just stands still until the player is
        // back, and then it goes on. Only others don't wait.
        void WaitForPlayer()
        {
            bool waits = !Attention.IsHere && pausePage == null && !System.Array.Exists(modes, mode => mode.IsWithOthers);
            if (waits == isWaiting) return;
            isWaiting = waits;

            // The pause menu stops the time by itself.
            if (pausePage != null) return;
            Time.timeScale = waits ? 0f : 1f;
            AudioListener.pause = waits;
        }

        // ------------------------------------------------------------------ the story

        IEnumerator Begin()
        {
            stage.Builder.IsLocked = true;
            stage.Music.Play(Tune.Calm);

            // The headset needs a moment to find the floor, and the road that was on it.
            yield return Steps.Wait(1.5f);
            for (float waited = 0f; waited < LongestWaitForFloor && !HasFloor(); waited += Time.deltaTime)
            {
                if (waited > 0.7f) stage.Card.Show(new CardPage { title = "Look at the floor", text = "Move your head around slowly. The headset is measuring it." });
                yield return null;
            }
            stage.Card.Hide();
            if (!Progress.HasMetMira)
            {
                yield return Arrival();
                Progress.HasMetMira = true;
                yield return PlayFrom(0);
            }
            for (;;) yield return MainMenu();
        }

        // The store says that this player doesn't own the game.
        IEnumerator TurnAway()
        {
            stage.CleanUp();
            yield return stage.Choose(new CardPage
            {
                title = "Get your own car", text = "This account doesn't own Room Racer yet. You find the game in the Meta Horizon Store.", items = new[] { "Close the game" },
            });
            Application.Quit();
        }

        bool HasFloor() => Physics.Raycast(Camera.main.transform.position, Vector3.down, 5f, stage.Builder.Settings.roomLayers, QueryTriggerInteraction.Ignore);

        // A light on the floor, a door that opens, and a very small car.
        IEnumerator Arrival()
        {
            stage.CleanUp();
            Transform eyes = Camera.main.transform;
            Vector3 ahead = Vector3.ProjectOnPlane(eyes.forward + eyes.up * 0.001f, Vector3.up).normalized;
            Vector3 spot = FindFloor(eyes.position, ahead);
            CarCopy arrived = stage.Invite(transform);
            arrived.Show(false);

            stage.Room.Darkness = 0.75f;
            yield return Steps.Wait(1.4f);
            Sounds.PlayAt(Sound.Zap, spot);
            stage.Effects.Arrive(spot);
            yield return Steps.Wait(0.8f);
            stage.Portal.Open(spot, -ahead, Vector3.up);
            yield return Steps.Wait(1.25f);

            arrived.Show(true);
            Lamp arrivedLight = Lamp.Add(arrived.Transform.gameObject, "Headlight", look.light, 1.6f, 0.9f, 0.9f);
            arrivedLight.angle = 42f;
            arrivedLight.transform.localPosition = new Vector3(0f, 0.06f, stage.Racer.Car.Size.z * 0.22f);
            arrivedLight.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            const float DriveOut = 1.1f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / DriveOut)
            {
                float way = 1f - (1f - t) * (1f - t);
                arrived.Transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(t * 1.8f));
                arrived.MoveTo(spot - ahead * Mathf.Lerp(-0.1f, 0.42f, way), Quaternion.LookRotation(-ahead), 0.008f * (1f - t));
                yield return null;
            }
            arrived.Transform.localScale = Vector3.one;
            stage.Portal.Close();
            yield return Steps.Wait(0.9f);
            stage.Room.Darkness = 0.35f;
            yield return stage.Tell("open1", "open2", "open3", "open4", "open5");
        }

        Vector3 FindFloor(Vector3 eyes, Vector3 ahead)
        {
            for (float far = 1.4f; far > 0.6f; far -= 0.2f)
            {
                Vector3 over = eyes + ahead * far;
                if (Physics.Raycast(over, Vector3.down, out RaycastHit hit, 4f, stage.Builder.Settings.roomLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.9f)
                    return hit.point;
            }
            return new Vector3(eyes.x, 0f, eyes.z) + ahead * 1.4f;
        }

        IEnumerator PlayFrom(int chapter)
        {
            for (int i = chapter; i < Story.chapters.Length; i++)
            {
                yield return PlayChapter(i, true);
                if (stage.Picked != 0) yield break;
            }
        }

        // Leaves 0 in picked when the player goes on with the next chapter.
        IEnumerator PlayChapter(int number, bool tellStory)
        {
            Chapter chapter = Story.chapters[number];
            yield return stage.NeedRoad(false);
            startAgain = PlayFromMenu(number);

            for (int tries = 0; ; tries++)
            {
                SetUp(chapter, tries);
                yield return Steps.Wait(0.6f);
                yield return stage.TakeCar();
                stage.Hand.CanTake = true;
                if (tellStory) yield return stage.Tell(chapter.before);
                tellStory = false;
                yield return ShowTask(number, chapter);
                yield return CountDown();
                yield return Drive(chapter);
                if (race.HasWon) break;

                Sounds.Play(Sound.Lose);
                stage.Seat.Driver = Driver.Nobody;
                stage.CarSign.Hide();
                yield return Steps.Wait(1.3f);
                yield return stage.Tell(chapter.lost);
                stage.Buttons.Rest(0.6f);
                yield return stage.Choose(new CardPage { small = NameOf(number), title = "So close!", items = new[] { "Try again", "Main menu" } });
                if (stage.Picked == 1) yield break;
            }

            if (Progress.OpenChapters < number + 2) Progress.OpenChapters = Mathf.Min(number + 2, Story.chapters.Length);
            int stars = CountStars(chapter);
            Progress.SetStars(number, stars);
            yield return Celebrate();
            if (chapter.portal)
            {
                yield return WayHome(chapter);
                yield break;
            }
            yield return stage.Tell(chapter.won);

            string lap = race.BestLap > 0f ? $"     Best lap {Stage.Clock(race.BestLap)}" : "";
            stage.Buttons.Rest(0.6f);
            yield return stage.Choose(new CardPage
            {
                small = NameOf(number), title = "Done!", stars = stars, text = $"Time {Stage.Clock(race.Seconds)}{lap}",
                items = number + 1 < Story.chapters.Length ? new[] { "Next chapter", "Play again", "Main menu" } : new[] { "Main menu", "Play again" },
                footer = stars == 3 ? "Perfect!" : "Stars: finish, stay on the road, be fast",
            });
            int choice = stage.Picked;
            stage.CleanUp();
            if (choice == 1)
            {
                yield return PlayChapter(number, false);
                yield break;
            }
            stage.Picked = choice;
        }

        IEnumerator PlayFromMenu(int chapter)
        {
            yield return PlayFrom(chapter);
            for (;;) yield return MainMenu();
        }

        void SetUp(Chapter chapter, int tries)
        {
            stage.CleanUp();
            TrackPath path = stage.Builder.Path;
            float easier = 1f + EasierPerTry * tries;
            float topSpeed = stage.Racer.Car.Settings.topSpeed;
            course.LayOut(path);
            race = new Race(course, chapter.goal) { Laps = course.LapsFor(chapter.metres) };
            race.GatePassed += OnGatePassed;
            race.LapDone += OnLapDone;

            int count = Mathf.Clamp(Mathf.RoundToInt(course.Length * 0.5f), 3, 10);
            if (chapter.goal == Goal.Sparks)
            {
                count = race.SparksToCatch = Mathf.Clamp(Mathf.RoundToInt(course.Length * 1.5f), 8, 24);
                race.TimeLeft = (10f + Mathf.Max(chapter.metres, course.Length * 2f) / (0.55f * topSpeed)) * easier;
            }
            if (chapter.goal == Goal.Gates)
            {
                race.TimePerGate = course.Length / course.Gates.Count / (0.45f * topSpeed) * easier;
                race.TimeLeft = race.MostTime = 9f * easier;
            }

            bool hasRival = chapter.goal == Goal.Race;
            if (hasRival) stage.Echo.Appear(path, Stage.BehindStart, chapter.rivalSpeed / easier);
            stage.Sparks.Spread(path, count);
            stage.Arches.Show(course);
            stage.RoadGlow.SendWave();
            stage.Room.Darkness = chapter.night ? 1f : 0f;
            if (chapter.night) Sounds.Play(Sound.LightsOut);
            stage.Music.Play(chapter.night ? Tune.Dark : Tune.Calm);
            stage.Tank.Set(0.5f);
            stage.Seat.Driver = Driver.Nobody;
            stage.Racer.Barrier = 0f;
            stage.Racer.OffRoadLimit = OffRoadLimit;
            stage.Racer.Home = new Vector2(course.Length - Stage.BehindStart, hasRival ? -RivalLane : 0f);
            stage.Hand.SendHome();
            putBacks = 0;
            idleFor = 0f;
            wasAhead = true;
        }

        IEnumerator ShowTask(int number, Chapter chapter)
        {
            int amount = chapter.goal == Goal.Sparks ? race.SparksToCatch : chapter.goal == Goal.Gates ? race.GatesToPass : race.Laps;
            yield return stage.Choose(new CardPage { small = NameOf(number), title = chapter.title, text = string.Format(chapter.task, amount), items = new[] { "Start" }, footer = PadMenu.Keys(), goesWithGas = true });
        }

        IEnumerator CountDown()
        {
            // From now on the hands stay off the car.
            stage.Hand.CanTake = false;
            if (stage.Hand.IsInHand) stage.Hand.SendHome();
            while (stage.Hand.IsBusy) yield return null;
            for (int i = 1; i <= 3; i++)
            {
                stage.Arches.SetLamps(i, false);
                Sounds.Play(Sound.Count);
                stage.CarSign.Shout((4 - i).ToString(), look.light, 0.8f, 0.13f);
                yield return Steps.Wait(0.85f);
            }
            stage.Arches.SetLamps(3, true);
            Sounds.Play(Sound.Go);
            stage.CarSign.Shout("GO!", look.good, 1f, 0.15f);
            stage.Seat.Driver = Driver.Player;
        }

        IEnumerator Drive(Chapter chapter)
        {
            stage.Music.Play(chapter.portal ? Tune.Final : chapter.night ? Tune.Dark : Tune.Race);
            bool hasRival = chapter.goal == Goal.Race;
            bool saidHalf = false;
            while (!race.IsOver)
            {
                Vector3 car = stage.Racer.Car.transform.position;
                race.Tick(Time.deltaTime, car);
                stage.Sparks.Catch(car, chapter.goal == Goal.Sparks ? float.PositiveInfinity : 12f);
                if (hasRival)
                {
                    stage.Echo.Race(Time.deltaTime, race.DistanceDriven(stage.Racer.Place));
                    if (stage.Echo.Distance >= race.Laps * course.Length) race.RivalFinished();
                }
                if (!saidHalf && race.Done >= 0.5f)
                {
                    saidHalf = true;
                    stage.Radio.Remark(chapter.halfway, true);
                }
                Comment(hasRival);
                ShowScore();
                yield return null;
            }
        }

        // What Mira says about what she sees.
        void Comment(bool hasRival)
        {
            idleFor = Mathf.Abs(stage.Racer.Car.Speed) < 0.1f ? idleFor + Time.deltaTime : 0f;
            if (idleFor > 7f)
            {
                idleFor = 0f;
                stage.Radio.Remark("idle");
            }

            if (hasRival && race.HasStarted)
            {
                float lead = race.DistanceDriven(stage.Racer.Place) - stage.Echo.Distance;
                if (wasAhead && lead < -0.5f)
                {
                    wasAhead = false;
                    stage.Radio.Remark("behind");
                }
                else if (!wasAhead && lead > 0.4f)
                {
                    wasAhead = true;
                    stage.Radio.Remark("ahead");
                }
            }

            const float Low = 6f;
            if (race.TimeLeft > Low || Time.time < nextBeep) return;
            nextBeep = Time.time + (race.TimeLeft < 3f ? 0.5f : 1f);
            Sounds.Play(Sound.LowBattery);
            stage.Radio.Remark("low");
        }

        void ShowScore()
        {
            var page = new CarSignPage { boost = stage.Tank.Level };
            switch (race.Goal)
            {
                case Goal.Sparks:
                    page.left = $"[spark] {race.SparksCaught}/{race.SparksToCatch}";
                    page.right = $"[clock] {race.TimeLeft:0.0}";
                    page.isUrgent = race.TimeLeft < 6f;
                    break;
                case Goal.Gates:
                    page.left = $"[gate] {race.GatesPassed}/{race.GatesToPass}";
                    page.right = $"[clock] {race.TimeLeft:0.0}";
                    page.isUrgent = race.TimeLeft < 4f;
                    break;
                case Goal.Race:
                    page.left = $"LAP {Mathf.Min(race.LapsDone + 1, race.Laps)}/{race.Laps}";
                    page.right = race.DistanceDriven(stage.Racer.Place) >= stage.Echo.Distance ? "<good>1st" : "<rival>2nd";
                    break;
                default:
                    page.left = $"LAP {Mathf.Min(race.LapsDone + 1, race.Laps)}/{race.Laps}";
                    page.right = Stage.Clock(race.Seconds);
                    break;
            }
            stage.CarSign.Show(page);
        }

        IEnumerator Celebrate()
        {
            Sounds.Play(Sound.Win);
            stage.Music.Hurry(false);
            stage.CarSign.Shout(race.Goal == Goal.Race ? "YOU WIN!" : "DONE!", look.warm, 1.8f, 0.12f);
            stage.CarSign.Hide();
            stage.Effects.Celebrate(stage.Racer.Car.transform.position + Vector3.up * 0.1f);
            stage.Effects.Celebrate(course.Gates[0].position + Vector3.up * 0.3f);
            stage.RoadGlow.SendWave();
            stage.Echo.Vanish();

            // The car drives a lap of honour by itself.
            stage.Seat.Driver = Driver.Robot;
            stage.Racer.Barrier = null;
            stage.Racer.OffRoadLimit = float.PositiveInfinity;
            yield return Steps.Wait(2.2f);
        }

        int CountStars(Chapter chapter)
        {
            float distance = race.Laps * course.Length;
            bool fast;
            switch (chapter.goal)
            {
                case Goal.Sparks: fast = race.TimeLeft > 0.3f * (race.TimeLeft + race.Seconds); break;
                case Goal.Gates: fast = race.TimeLeft > 0.45f * race.MostTime; break;
                case Goal.Race: fast = stage.Echo.Distance < distance - 1f; break;
                default: fast = distance / Mathf.Max(race.Seconds, 0.1f) > 0.5f * stage.Racer.Car.Settings.topSpeed; break;
            }
            return 1 + (putBacks == 0 ? 1 : 0) + (fast ? 1 : 0);
        }

        // The last chapter ends with a drive through the stage.Portal.
        IEnumerator WayHome(Chapter chapter)
        {
            TrackSample start = stage.Builder.Path.Evaluate(0f);
            stage.Arches.Hide();
            stage.Sparks.Clear();
            stage.Seat.Driver = Driver.Player;
            stage.Racer.PutBack(stage.Racer.Car.Size.z);
            stage.Portal.Open(start.position, start.forward, start.up);
            stage.Tank.Set(1f);
            foreach (string line in chapter.won) stage.Radio.Remark(line, true);
            Vector3 before = stage.Racer.Car.transform.position;
            while (!stage.Portal.Passes(before, stage.Racer.Car.transform.position))
            {
                before = stage.Racer.Car.transform.position;
                stage.Sparks.Catch(before);
                float left = Mathf.Repeat(-stage.Racer.Place, stage.Builder.Path.Length);
                stage.CarSign.Show(new CarSignPage { left = "WAY HOME", right = $"{left:0.0} m", boost = stage.Tank.Level });
                yield return null;
            }

            // A flash that lights up the whole room, and then silence.
            Sounds.Play(Sound.Flash);
            stage.Music.Play(Tune.None);
            stage.Effects.Celebrate(start.position + start.up * 0.2f);
            stage.CarSign.Hide();
            stage.Racer.SetAway(true);
            stage.Portal.Close();
            stage.Room.Darkness = 0f;
            Lamp flash = Lamp.Add(gameObject, "Flash", Color.white, 5f, 1.8f, 1f);
            flash.transform.position = start.position + start.up * 0.3f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.6f)
            {
                flash.Strength = (1f - t) * (1f - t);
                yield return null;
            }
            Destroy(flash.gameObject);
            yield return Steps.Wait(1.8f);
            yield return stage.Tell("end1", "end2", "end3");

            // Something falls out of the air: a toy, and it is yours.
            stage.Effects.Arrive(start.position + start.up * 0.35f);
            Sounds.PlayAt(Sound.Zap, start.position);
            stage.Seat.Driver = Driver.Nobody;
            stage.Racer.SetAway(false);
            stage.Racer.PutBack(0f, 0f, 0.35f);
            yield return Steps.Wait(1.2f);
            stage.Music.Play(Tune.Calm);
            yield return stage.Tell("end4");
            Progress.HasFinished = true;
            yield return stage.Choose(new CardPage { title = "THE END", text = "Thank you for playing.\nThe toy is yours now. Drive it wherever you like.", items = new[] { "Free drive", "Main menu" } });
            int choice = stage.Picked;
            stage.CleanUp();
            if (choice == 0) yield return FreeDrive();
            stage.Picked = 1;
        }

        // ------------------------------------------------------------------ menus

        IEnumerator MainMenu()
        {
            stage.CleanUp();
            startAgain = null;
            stage.EndVisit();
            stage.Music.Play(Tune.Calm);
            int selected = 0;
            for (;;)
            {
                stage.Seat.Driver = Driver.Robot;
                stage.Hand.CanTake = true;
                var items = new List<string> { "Play alone" };
                foreach (GameMode mode in modes) items.Add(mode.Title);
                items.Add("New road");
                items.Add("Settings");
                yield return stage.Choose(new CardPage { title = "ROOM RACER", isLogo = true, text = "Small car, big room", selected = selected, items = items.ToArray() });
                selected = stage.Picked;
                if (selected == 0) yield return PlayAlone();
                else if (selected <= modes.Length) yield return modes[selected - 1].Play(stage);
                else if (selected == modes.Length + 1)
                {
                    yield return stage.NeedRoad(true);
                    if (stage.Picked < 0) continue;
                    yield return FreeDrive();
                }
                else
                {
                    yield return settings.Show(stage);
                    continue;
                }
                if (stage.Picked >= 0) yield break;
            }
        }

        // Leaves -1 in Picked when the player goes back.
        IEnumerator PlayAlone()
        {
            int next = Mathf.Min(Progress.OpenChapters, Story.chapters.Length) - 1;
            int selected = 0;
            for (;;)
            {
                yield return stage.Choose(new CardPage
                {
                    title = "Play alone", selected = selected, footer = "[B] Back",
                    items = new[] { Progress.HasFinished ? "Play the story again" : $"Story: {Story.chapters[next].title}", "Choose a chapter", "Free drive" },
                }, true);
                selected = stage.Picked;
                switch (selected)
                {
                    case 0:
                        // Until the first chapter is won, the story starts with the light on the floor.
                        bool isNew = Progress.HasFinished || Progress.Stars(0) == 0;
                        if (isNew) yield return Arrival();
                        yield return PlayFrom(isNew ? 0 : next);
                        yield break;
                    case 1:
                        yield return ChooseChapter();
                        if (stage.Picked < 0) break;
                        yield return PlayFrom(stage.Picked);
                        yield break;
                    case 2:
                        yield return FreeDrive();
                        yield break;
                    default: yield break;
                }
            }
        }

        // Leaves -1 in Picked when the player goes back.
        IEnumerator ChooseChapter()
        {
            var items = new string[Story.chapters.Length];
            for (int i = 0; i < items.Length; i++)
            {
                string stars = "";
                for (int k = 0; k < Progress.Stars(i); k++) stars += "[star]";
                items[i] = i < Progress.OpenChapters ? $"{i + 1}. {Story.chapters[i].title}  {stars}" : $"{i + 1}. Not open yet";
            }
            do yield return stage.Choose(new CardPage { title = "Chapters", items = items, selected = Mathf.Max(stage.Picked, 0) % items.Length, footer = "[B] Back" }, true);
            while (stage.Picked >= Progress.OpenChapters);
        }

        // A car that nobody can steer any more shouldn't drive into the wall. Each time it goes away, this happens once.
        bool HasLostPad()
        {
            if (InHands.Now != null) lastInHands = Time.unscaledTime;
            bool isEmpty = Time.unscaledTime > lastInHands + LongestGap;
            bool isNew = Pad.IsMissing && !padIsMissing || isEmpty && !handsAreEmpty;
            padIsMissing = Pad.IsMissing;
            handsAreEmpty = isEmpty;
            return isNew && stage.Seat.Driver == Driver.Player;
        }

        void Pause()
        {
            pausePage = new CardPage { title = "Pause", items = PauseItems() };
            pageBefore = stage.Card.Page;
            wasLocked = stage.Builder.IsLocked;
            stage.Builder.IsLocked = true;
            wasAside = stage.Card.IsAside;
            stage.Card.IsAside = false;
            stage.Card.Show(pausePage);
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        string[] PauseItems() => new[] { "Go on", "Start again", $"Driving help: {(stage.Help.enabled ? "on" : "off")}", "Main menu" };

        void RunPauseMenu()
        {
            if (PadMenu.IsMissing) pausePage.text = PadMenu.Missing;
            else if (pausePage.text != null) pausePage.text = PadMenu.Found;
            bool goOn = stage.Buttons.Menu || stage.Buttons.Back;
            if (!goOn && !stage.MoveThrough(pausePage)) return;
            int choice = goOn ? 0 : pausePage.selected;
            if (choice == 2)
            {
                stage.SwitchHelp();
                pausePage.items = PauseItems();
                return;
            }

            GoOn();
            if (choice == 0) return;
            IEnumerator next = choice == 1 ? startAgain : ToMainMenu();
            stage.Radio.Stop();
            stage.CleanUp();
            steps.Run(next);
        }

        // The end of the pause.
        void GoOn()
        {
            pausePage = null;
            stage.Card.Show(pageBefore);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            stage.Builder.IsLocked = wasLocked;
            stage.Card.IsAside = wasAside;
        }

        IEnumerator ToMainMenu()
        {
            for (;;) yield return MainMenu();
        }

        // ------------------------------------------------------------------ free driving

        // Laps against the clock, on the road or over the whole floor. The road can be changed at any time, except by a player who
        // has only one Quest controller: that one drives.
        IEnumerator FreeDrive()
        {
            yield return stage.NeedRoad(false);
            startAgain = FreeDriveFromMenu();
            stage.Racer.Home = new Vector2(-Stage.BehindStart, 0f);
            stage.Hand.SendHome();
            yield return stage.TakeCar();
            stage.Radio.Remark("free", true);
            stage.Music.Play(Tune.Race);
            stage.Builder.IsLocked = false;
            stage.Hand.OnlyGrip = true;
            stage.Seat.Driver = Driver.Player;
            roadChanged = true;
            for (;;)
            {
                bool keepsRoad = InHands.Now != null && InHands.Now.HasNoHandToDraw;
                if (keepsRoad != stage.Builder.IsLocked && !stage.Builder.IsDragging)
                {
                    stage.Builder.IsLocked = keepsRoad;
                    if (keepsRoad) stage.ShowButtons("To change the road, take the left one too");
                }
                if (roadChanged && !stage.Builder.IsDragging)
                {
                    roadChanged = false;
                    race = null;
                    if (stage.HasRoad) SetUpFreeLaps();
                    else
                    {
                        stage.Arches.Hide();
                        stage.Sparks.Clear();
                    }
                }
                // Standing still is the moment to pick it up. While it drives, a hand could take it by accident.
                bool isStill = !stage.Driver.IsDriving && Mathf.Abs(stage.Racer.Car.Speed) < 0.05f && !stage.Builder.IsDragging;
                stillFor = isStill ? stillFor + Time.deltaTime : 0f;
                stage.Hand.CanTake = stillFor > StandsStillFor;
                if (race != null && !stage.Hand.IsBusy)
                {
                    Vector3 car = stage.Racer.Car.transform.position;
                    race.Tick(Time.deltaTime, car);
                    stage.Sparks.Catch(car, 9f);
                    float best = Progress.BestLap(stage.Keeper.RoadName);
                    stage.CarSign.Show(new CarSignPage { left = Stage.Clock(race.LapTime), right = best > 0f ? $"[flag] {Stage.Clock(best)}" : "[flag] --", boost = stage.Tank.Level });
                }
                yield return null;
            }
        }

        IEnumerator FreeDriveFromMenu()
        {
            yield return FreeDrive();
        }

        void SetUpFreeLaps()
        {
            course.LayOut(stage.Builder.Path);
            race = new Race(course, Goal.Laps) { Laps = int.MaxValue / 100 };
            race.GatePassed += OnGatePassed;
            race.LapDone += OnFreeLapDone;
            stage.Arches.Show(course);
            stage.Sparks.Spread(stage.Builder.Path, Mathf.Clamp(Mathf.RoundToInt(course.Length * 0.6f), 3, 12));
        }

        void OnFreeLapDone()
        {
            Sounds.Play(Sound.Lap);
            float best = Progress.BestLap(stage.Keeper.RoadName);
            bool isRecord = best <= 0f || race.LastLap < best;
            stage.CarSign.Shout(Stage.Clock(race.LastLap), isRecord ? look.warm : look.light, 1.4f, 0.1f);
            if (!isRecord) return;
            Progress.SetBestLap(stage.Keeper.RoadName, race.LastLap);
            if (best <= 0f) return;
            stage.Effects.Celebrate(stage.Racer.Car.transform.position + Vector3.up * 0.1f);
            stage.Radio.Remark("record", true);
        }

        // ------------------------------------------------------------------ what happens on the way

        void OnCleaned() => race = null;

        void OnGatePassed(int gate)
        {
            stage.Arches.Pass(gate, race.NextGate);
            stage.Racer.Barrier = float.IsInfinity(stage.Racer.OffRoadLimit) ? (float?)null : course.Gates[race.NextGate].place;
            stage.Tank.Fill(0.06f);
            stage.Effects.Catch(course.Gates[gate].position + course.Gates[gate].up * 0.1f, 8);
            if (gate != 0) Sounds.PlayAt(Sound.Gate, course.Gates[gate].position, Stage.Note(gate % 8));
        }

        void OnLapDone()
        {
            Sounds.Play(Sound.Lap);
            int left = race.Laps - race.LapsDone;
            if (race.Goal == Goal.Sparks || left <= 0) return;
            stage.CarSign.Shout(left == 1 ? "LAST LAP" : $"LAP {race.LapsDone + 1}", look.light, 1.1f, 0.085f);
            if (left != 1 || race.Laps < 3) return;
            stage.Music.Hurry(true);
            stage.Radio.Remark("last", true);
        }

        void OnSparkCaught(Vector3 spot)
        {
            // Sparks caught quickly after each other sound higher and higher.
            inARow = Time.time - lastCatch < 1.6f ? Mathf.Min(inARow + 1, Stage.Notes - 1) : 0;
            lastCatch = Time.time;
            Sounds.PlayAt(Sound.Spark, spot, Stage.Note(inARow));
            stage.Effects.Catch(spot);
            stage.Tank.Fill(0.2f);
            race?.CatchSpark();
        }

        void OnPutBack(bool asked)
        {
            race?.ForgetSpot();
            putBacks++;
            if (race != null && !race.IsOver) stage.Radio.Remark("back" + Random.Range(1, 4));
        }

        void OnLanded(float speed)
        {
            if (race != null && race.HasStarted && speed > 1.1f && stage.Seat.Driver == Driver.Player) stage.Radio.Remark("jump");
        }

        void OnRoadChanged() => roadChanged = true;

        string NameOf(int chapter) => $"Chapter {chapter + 1} of {Story.chapters.Length}";
    }
}
