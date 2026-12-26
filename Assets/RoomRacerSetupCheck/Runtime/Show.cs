// Temporary. Written by Claude to play the game by itself and take pictures. Goes away with the Setup Check folder.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Presses A every now and then.</summary>
    public sealed class AutoButtons : MenuInput
    {
        public float every = 1.1f;
        public bool rests;
        float next;
        bool press;

        readonly Queue<string> wishes = new Queue<string>();
        string now = "";
        float wishAt;

        public override bool ConfirmPressed => press || now == "ok";
        public override bool BackPressed => now == "back";
        public override bool MenuPressed => now == "menu";
        public override float Stick => now == "down" ? -1f : now == "up" ? 1f : 0f;
        public override float StickAside => now == "left" ? -1f : now == "right" ? 1f : 0f;

        public void PressOnce() => next = 0f;

        /// <summary>One after the other, a moment apart: ok, back, menu, up, down, left, right.</summary>
        public void Do(params string[] what)
        {
            foreach (string one in what) wishes.Enqueue(one);
        }

        public bool IsBusy => wishes.Count > 0 || now != "";

        void Update()
        {
            now = "";
            if (wishes.Count > 0 && Time.unscaledTime > wishAt)
            {
                now = wishes.Dequeue();
                wishAt = Time.unscaledTime + 0.13f;
            }
            press = !rests && Time.unscaledTime > next || next == 0f;
            if (press) next = Time.unscaledTime + every;
        }
    }

    /// <summary>Points at a spot on the floor, and holds the trigger or not.</summary>
    public sealed class PullingHand : TrackInput
    {
        public Vector3 from, at;
        int pressedAt = -1;
        bool holds;

        public void Press()
        {
            pressedAt = Time.frameCount + 1;
            holds = true;
        }

        public void LetGo() => holds = false;

        public override bool PlacePressed => Time.frameCount == pressedAt;
        public override bool PlaceHeld => holds && Time.frameCount >= pressedAt;
        public override bool UndoPressed => false;
        public override bool ClearPressed => false;

        public override bool TryGetRay(out Ray ray)
        {
            ray = new Ray(from, at - from);
            return true;
        }
    }

    /// <summary>A gamepad with nothing but a gas pedal.</summary>
    public sealed class PretendPedal : CarInput
    {
        public float gas;

        public override CarControls Controls => new CarControls { gas = gas };
        public override bool PutBackPressed => false;
        public override InputKind Kind => InputKind.Gamepad;
        public override bool IsThere => true;
        public override bool IsUsed => true;
        public override string Name => "Pretend pedal";
        public override PadBrand Brand => PadBrand.Xbox;
        public override string Label(PadUse use) => "[RT]";
    }

    public sealed class Show : MonoBehaviour
    {
        public static Action<string> Shoot;
        public static Action Finished;
        /// <summary>Starts and stops programs by a list, see Scenario in the Editor part.</summary>
        public static Action<string> RunScenario;
        public static Action<string> Say = text => Debug.Log("show: " + text);

        static string what;
        Game game;
        TrackBuilder builder;
        CarOnTrack racer;
        AutoButtons buttons;
        Transform eyes;
        bool looksAtCar;
        int errors;
        float slowest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            string file = Application.isEditor ? "Logs/RoomRacer/show.txt" : Path.Combine(Application.persistentDataPath, "demo.txt");
            if (!File.Exists(file)) return;
            what = File.ReadAllText(file).Trim();
            if (Application.isEditor) File.Delete(file);
#if UNITY_EDITOR
            // The trailer is filmed in a drawn living room. It has to stand there before the game looks for its floor.
            if (what.Contains("film")) FilmRoom.Build();
#endif
            if (what.Length > 0) new GameObject("Show").AddComponent<Show>();
        }

        void Start()
        {
            game = FindAnyObjectByType<Game>();
            builder = FindAnyObjectByType<TrackBuilder>();
            racer = FindAnyObjectByType<CarOnTrack>();
            buttons = game.gameObject.AddComponent<AutoButtons>();
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type == LogType.Log || type == LogType.Warning || text.Contains("On-Tile") || text.Contains("UnityConnect") || text.Contains("Spatial")) return;
                if (errors++ < 12) Say($"[{type}] {text}\n{stack}");
            };
            if (Camera.main != null) eyes = Camera.main.transform;
            if (Application.isEditor && what.Contains("quest"))
            {
                // Without a headset the whole camera rig moves instead of the eyes.
                eyes = eyes.root;
                eyes.position = new Vector3(0.2f, 1.45f, -0.35f);
                eyes.rotation = Quaternion.Euler(28f, 0f, 0f);
            }
            if (what.StartsWith("forget")) { Progress.ForgetStory(); Say("forgot the story"); Finished?.Invoke(); return; }
#if UNITY_EDITOR
            if (what.StartsWith("film"))
            {
                gameObject.AddComponent<Film>().Begin(game, builder, racer, buttons, what, Done);
                return;
            }
            if (what.StartsWith("pads"))
            {
                gameObject.AddComponent<PlayPads>().Begin(game, racer, buttons, Snap, MakeRoad, looks => looksAtCar = looks, Done);
                return;
            }
#endif
            if (what.StartsWith("together"))
            {
                gameObject.AddComponent<PlayTogether>().Begin(game, builder, racer, buttons, what, Snap, MakeRoad, looks => looksAtCar = looks, Done);
                return;
            }
            if (what.StartsWith("one"))
            {
                buttons.rests = true;
                gameObject.AddComponent<PlayQuest>().Begin(game, builder, racer, Snap, MakeRoad, looks => looksAtCar = looks, Done);
                return;
            }
            StartCoroutine(Guard(what.StartsWith("free") ? Free() : what.StartsWith("hold") ? Hold() : what.StartsWith("road") ? Road() : what.StartsWith("away") ? Away() : what.StartsWith("stuck") ? Stuck() : Story(), Done));
        }

        /// <summary>Runs steps, and steps in steps. When one of them breaks, it says so and the show ends, instead of standing still.</summary>
        public static IEnumerator Guard(IEnumerator steps, Action done)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(steps);
            while (stack.Count > 0)
            {
                object next;
                try
                {
                    if (!stack.Peek().MoveNext())
                    {
                        stack.Pop();
                        continue;
                    }
                    next = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    Say("!! WRONG: it broke. " + e);
                    done();
                    yield break;
                }
                // Unity's own waits are steps too, but only Unity may run them.
                if (next is IEnumerator inner && !(next is CustomYieldInstruction)) stack.Push(inner);
                else yield return next;
            }
        }

        void LateUpdate()
        {
            if (Time.timeSinceLevelLoad > 3f) slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            if (!Application.isEditor || eyes == null) return;
            if (!looksAtCar || !racer.Car.gameObject.activeInHierarchy) return;
            Quaternion look = Quaternion.LookRotation(racer.Car.transform.position + Vector3.up * 0.12f - eyes.position);
            eyes.rotation = Quaternion.Slerp(eyes.rotation, look, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        static T Get<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(from);

        IEnumerator Until(Func<bool> done, float most)
        {
            for (float t = 0f; t < most && !done(); t += Time.unscaledDeltaTime) yield return null;
            if (!done()) Say($"waited {most} s for nothing");
        }

        IEnumerator Snap(string name)
        {
            yield return new WaitForEndOfFrame();
            Shoot?.Invoke(name);
        }

        CardPage Page() => game.Stage?.Card.Page;
        bool Asks(string word)
        {
            CardPage page = Page();
            return page != null && page.items.Length > 0 && (page.items[0].Contains(word) || (page.title ?? "").Contains(word));
        }

        void MakeRoad()
        {
            var points = new List<Vector3>();
#if UNITY_EDITOR
            if (what.Contains("film"))
            {
                builder.Layout.Set(FilmRoom.Road(), true);
                return;
            }
#endif
            if (GameObject.Find("Room") != null)
            {
                foreach (Vector3 point in TestRoomTrack()) points.Add(point);
            }
            else
            {
                for (int i = 0; i < 9; i++)
                {
                    float turn = i / 9f * Mathf.PI * 2f;
                    points.Add(new Vector3(Mathf.Sin(turn) * 1.0f, 0.015f, 1.5f - Mathf.Cos(turn) * 1.15f));
                }
            }
            builder.Layout.Set(points, true);
        }

        static IEnumerable<Vector3> TestRoomTrack()
        {
            Type plan = Type.GetType("RoomRacer.TestRoomPlan, RoomRacer.TestRoom");
            return (List<Vector3>)plan.GetMethod("ExampleTrack").Invoke(null, new object[] { 0.015f });
        }

        // A wall across the road, which the car can't push away. Without help it would stand there for ever.
        IEnumerator Stuck()
        {
            Progress.HasMetMira = true;
            buttons.rests = true;
            looksAtCar = true;
            yield return Until(() => Page() != null && Page().title == "ROOM RACER", 30f);
            MakeRoad();
            yield return new WaitForSeconds(0.5f);
            float wallAt = builder.Path.Length * 0.35f;
            TrackSample at = builder.Path.Evaluate(wallAt);

            // On the road the car drives through everything that belongs to the room. This layer doesn't.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.layer = 2;
            wall.transform.SetPositionAndRotation(at.position + Vector3.up * 0.1f, Quaternion.LookRotation(at.forward));
            wall.transform.localScale = new Vector3(1.4f, 0.3f, 0.05f);
            Say($"road of {builder.Path.Length:0.0} m, a wall at {wallAt:0.0} m");

            int help = 0;
            float stands = 0f, longest = 0f, nextLine = 0f;
            racer.WasPutBack += asked => { help++; Say($"put back to {racer.Place:0.0} m"); };
            for (float t = 0f; t < 25f; t += Time.deltaTime)
            {
                stands = Mathf.Abs(racer.Car.Speed) < 0.05f ? stands + Time.deltaTime : 0f;
                longest = Mathf.Max(longest, stands);
                if (t >= nextLine)
                {
                    Vector3 spot = racer.Car.transform.position;
                    Say($"{t:00} s: place {racer.Place:0.0}, at {spot.x:0.00} {spot.y:0.00} {spot.z:0.00}, speed {racer.Car.Speed:0.0}, wheels {racer.Car.WheelsOnGround}, on road {racer.Car.IsOnRoad}");
                    nextLine += 2.5f;
                }
                yield return null;
            }
            yield return Snap("01_stuck");
            Say($"in 25 s: put back {help} times, the longest stand {longest:0.0} s");
            Expect(help >= 3, "somebody helps the car each time");
            Expect(longest < 3f, "it never stands for long");

            // Whoever only waits, or slides on the spot with the handbrake, isn't stuck.
            Destroy(wall);
            racer.PutHome();
            help = 0;
            Get<Steps>(game, "steps").Run((IEnumerator)typeof(Game).GetMethod("FreeDrive", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null));
            yield return new WaitForSeconds(5f);
            Expect(help == 0, "nobody helps a car that just waits");
            Done();
        }

        // ------------------------------------------------------------------ away for a moment

        /// <summary>As if Meta's menu opened or closed, or the headset came off. In the Quest scene Meta's own events do that.</summary>
        public static void Meta(string what)
        {
            if (FindAnyObjectByType<HeadsetAttention>() == null)
            {
                Attention.IsHere = what.EndsWith("Acquired") || what.EndsWith("Mounted") && !what.EndsWith("Unmounted");
                return;
            }
            var all = (Action)typeof(OVRManager).GetField(what, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            if (all == null) Say($"!! WRONG: nobody listens to {what}");
            all?.Invoke();
        }

        void Expect(bool isRight, string what)
        {
            if (!isRight) errors++;
            Say((isRight ? "right: " : "!! WRONG: not ") + what);
        }

        IEnumerator Away()
        {
            Progress.HasMetMira = true;
            buttons.rests = true;
            yield return Until(() => Page() != null && Page().title == "ROOM RACER", 30f);
            if (builder.Layout.Points.Count == 0) MakeRoad();
            looksAtCar = true;
            yield return new WaitForSeconds(2.5f);
            Say($"in the main menu, the robot drives with {racer.Car.Speed:0.0}");

            // Meta's menu over the main menu: everything stands still, no button counts, and then it goes on by itself.
            CardPage menu = Page();
            Meta("InputFocusLost");
            yield return new WaitForSecondsRealtime(0.2f);
            Vector3 spot = racer.Car.transform.position;
            buttons.Do("down", "ok", "menu");
            yield return new WaitForSecondsRealtime(1f);
            Expect(Time.timeScale == 0f && AudioListener.pause, "time and sound stand still in the main menu");
            Expect(Page() == menu && menu.selected == 0, "the buttons do nothing there");
            Expect(Vector3.Distance(spot, racer.Car.transform.position) < 0.003f, "the car stands still there");
            Meta("InputFocusAcquired");
            yield return new WaitForSecondsRealtime(0.8f);
            Expect(Time.timeScale == 1f && !AudioListener.pause, "it goes on by itself");
            Expect(Page() == menu, "the main menu is still there");
            Expect(Vector3.Distance(spot, racer.Car.transform.position) > 0.05f, "the robot drives on");

            // While driving: the pause menu comes, and it waits until the player says so.
            Get<Steps>(game, "steps").Run((IEnumerator)typeof(Game).GetMethod("FreeDrive", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null));
            var pad = racer.gameObject.AddComponent<PretendPedal>();
            yield return new WaitForSeconds(1.5f);
            pad.gas = 1f;
            yield return Until(() => racer.Car.Speed > 0.6f, 12f);
            Say($"free driving with {racer.Car.Speed:0.0}. Card: {(Page() == null ? "none" : Page().title)}");
            foreach (string way in new[] { "InputFocus", "HMD" })
            {
                bool isMenu = way == "InputFocus";
                Meta(isMenu ? "InputFocusLost" : "HMDUnmounted");
                yield return new WaitForSecondsRealtime(isMenu ? 0.15f : 0.8f);
                spot = racer.Car.transform.position;
                Expect(Page() != null && Page().title == "Pause", $"the pause menu is there ({way})");
                buttons.Do("ok");
                yield return new WaitForSecondsRealtime(1f);
                Expect(Page() != null && Page().title == "Pause" && Time.timeScale == 0f && AudioListener.pause, "it waits while the player is away");
                Expect(Vector3.Distance(spot, racer.Car.transform.position) < 0.003f, "the car waits too");
                yield return Snap(isMenu ? "01_menu_open" : "02_headset_off");
                Meta(isMenu ? "InputFocusAcquired" : "HMDMounted");
                buttons.Do("ok");
                yield return new WaitForSecondsRealtime(0.2f);
                Expect(Page() != null && Page().title == "Pause", "the press that closed Meta's menu doesn't count");
                yield return new WaitForSecondsRealtime(0.6f);
                Expect(Page() != null && Page().title == "Pause" && Time.timeScale == 0f, "it still waits after that");
                buttons.Do("ok");
                yield return new WaitForSecondsRealtime(0.5f);
                Expect((Page() == null || Page().title != "Pause") && Time.timeScale == 1f && !AudioListener.pause, "it goes on after Go on");
                yield return new WaitForSecondsRealtime(1.2f);
                Expect(racer.Car.Speed > 0.3f, "the car drives again");
            }

            // Somebody only pushes the headset up a little.
            Meta("HMDUnmounted");
            yield return new WaitForSecondsRealtime(0.15f);
            Meta("HMDMounted");
            yield return new WaitForSecondsRealtime(0.5f);
            Expect(FindAnyObjectByType<HeadsetAttention>() == null || Page() == null || Page().title != "Pause", "a blink is no pause");
            Destroy(pad);
            Done();
        }

        // Takes the car with pretend hands in the Quest scene.
        IEnumerator Hold()
        {
            Progress.HasMetMira = true;
            buttons.rests = true;
            yield return new WaitForSeconds(2.5f);
            if (builder.Layout.Points.Count == 0) MakeRoad();
            yield return new WaitForSeconds(0.6f);
            Get<Steps>(game, "steps").Run((IEnumerator)typeof(Game).GetMethod("FreeDrive", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null));
            yield return new WaitForSeconds(1.2f);
            Say("card: " + (Page() != null ? Page().title + " | " + Page().text : "none"));
            yield return HoldCheck.Run(racer, Camera.main.transform, Snap);
            yield return new WaitForSeconds(2f);
            Say("card: " + (Page() != null ? Page().title + " | " + Page().text : "none"));
            Done();
        }

        IEnumerator Free()
        {
            Progress.HasMetMira = true;
            buttons.rests = true;
            yield return new WaitForSeconds(2.5f);
            if (builder.Layout.Points.Count == 0) MakeRoad();
            yield return new WaitForSeconds(1f);
            looksAtCar = true;
            yield return Snap("menu");
            var steps = Get<Steps>(game, "steps");
            steps.Run((IEnumerator)typeof(Game).GetMethod("FreeDrive", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null));
            racer.gameObject.AddComponent<RobotCarInput>();
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSeconds(2.2f);
                yield return Snap("free" + i);
            }
            Done();
        }

        IEnumerator Choose(string item)
        {
            CardPage page = Page();
            int at = page == null ? -1 : Array.FindIndex(page.items, one => one.Contains(item));
            if (at < 0)
            {
                Say($"!! WRONG: there is no '{item}' on {(page == null ? "no page" : page.title + ": " + string.Join(", ", page.items))}");
                yield break;
            }
            for (int i = 0; i < 12 && Page() == page && page.selected != at; i++)
            {
                buttons.Do(page.selected < at ? "down" : "up");
                yield return new WaitForSecondsRealtime(0.2f);
            }
            buttons.Do("ok");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        void SayRoad(string what)
        {
            float low = float.MaxValue, high = float.MinValue, narrow = float.MaxValue;
            foreach (TrackSample one in builder.Path.Samples)
            {
                low = Mathf.Min(low, one.position.y);
                high = Mathf.Max(high, one.position.y);
                narrow = Mathf.Min(narrow, one.half * 2f);
            }
            CardPage page = Page();
            Say($"{what}: {builder.Layout.Points.Count} balls, closed {builder.Layout.IsClosed}, {builder.Path.Length:0.0} m, height {low:0.00} to {high:0.00}, width from {narrow:0.00}, issues {builder.Path.Issues}. Card: {(page == null ? "none" : $"{page.title} | {page.text} | {string.Join(", ", page.items)} | {page.footer}")}".Replace("\n", " / "));
        }

        // The pages about the road: one that the game lays, another one, one drawn by hand, and wider ones for several players.
        IEnumerator Road()
        {
            Progress.HasMetMira = true;
            buttons.rests = true;
            eyes.position = new Vector3(0.3f, 1.62f, -1.6f);
            eyes.rotation = Quaternion.Euler(34f, 0f, 0f);
            yield return Until(() => Page() != null && Page().title == "ROOM RACER", 30f);
            yield return Snap("01_menu");
            yield return Choose("New road");
            SayRoad("your road");
            yield return Snap("02_yourroad");
            yield return Choose("Make one for me");
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(0.8f);
                SayRoad("made " + i);
                yield return Snap("03_made" + i);
                if (i < 3) yield return Choose("Another one");
            }
            yield return Choose("Ready");
            yield return new WaitForSeconds(0.8f);
            SayRoad("free driving");
            yield return Snap("04_drive");
            buttons.Do("menu");
            yield return new WaitForSecondsRealtime(0.6f);
            SayRoad("pause");
            yield return Choose("Main menu");
            yield return Until(() => Page() != null && Page().title == "ROOM RACER", 5f);

            yield return Choose("New road");
            yield return Choose("Draw it myself");
            SayRoad("draw");
            yield return Snap("05_draw");

            // A pretend hand holds the trigger and pulls the road along, through the legs of the table and back to the first ball.
            var hand = gameObject.AddComponent<PullingHand>();
            var slot = typeof(TrackBuilder).GetField("input", BindingFlags.Instance | BindingFlags.NonPublic);
            object mouse = slot.GetValue(builder);
            slot.SetValue(builder, hand);
            var way = new[] { new Vector3(1.3f, 0f, -0.6f), new Vector3(-1.0f, 0f, -0.7f), new Vector3(-1.4f, 0f, 1.0f), new Vector3(-1.1f, 0f, 2.6f), new Vector3(0.9f, 0f, 2.9f), new Vector3(1.4f, 0f, 1.2f), new Vector3(1.3f, 0f, -0.55f) };
            hand.from = eyes.position + new Vector3(0.2f, -0.3f, 0.3f);
            hand.at = way[0];
            yield return null;
            hand.Press();
            for (int i = 1; i < way.Length && !builder.Layout.IsClosed; i++)
            {
                while (hand.at != way[i] && !builder.Layout.IsClosed)
                {
                    hand.at = Vector3.MoveTowards(hand.at, way[i], 1.6f * Time.deltaTime);
                    yield return null;
                }
                SayRoad($"pulled to {i}");
                if (i == 2 || i == 5) yield return Snap("06_pulled" + i);
            }
            hand.LetGo();
            Say($"closed by itself: {builder.Layout.IsClosed}, mending {builder.IsMending}");
            yield return null;
            SayRoad("just closed");
            yield return Snap("07_closed");
            float mended = Time.unscaledTime;
            yield return Until(() => !builder.IsMending, 8f);
            yield return new WaitForSeconds(0.3f);
            SayRoad($"mended in {Time.unscaledTime - mended - 0.3f:0.0} s");
            yield return Snap("08_after");
            slot.SetValue(builder, mouse);

            // Somebody with a gamepad steps on the gas, and that is enough.
            var pad = racer.gameObject.AddComponent<PretendPedal>();
            yield return new WaitForSeconds(0.3f);
            SayRoad("with a gamepad in the hand");
            yield return Snap("08_gamepad");
            pad.gas = 1f;
            yield return new WaitForSeconds(1.2f);
            SayRoad("after the gas");
            Say(Page() == null ? $"it drives, speed {racer.Car.Speed:0.0}" : "!! WRONG: the gas did nothing");
            yield return Snap("08_drives");
            Destroy(pad);
            buttons.Do("menu");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Choose("Main menu");
            yield return Until(() => Page() != null && Page().title == "ROOM RACER", 5f);

            // Wider for several players, as a room does it.
            foreach (float width in new[] { 0.75f, 0.9f, 1.1f })
            {
                builder.RoadWidth = width;
                game.Stage.MakeRoad();
                yield return new WaitForSeconds(0.5f);
                SayRoad($"for a width of {width}");
                yield return Snap($"09_wide{width * 100f:0}");
            }
            builder.RoadWidth = 0f;
            Done();
        }

        IEnumerator Story()
        {
            Progress.ForgetStory();
            buttons.rests = true;
            if (!what.Contains("again"))
            {
                Progress.SetRoad("test", "");
                builder.Layout.Clear();
            }
            if (Application.isEditor && !what.Contains("quest"))
            {
                eyes.position = new Vector3(1.05f, 1.62f, -1.05f);
                eyes.rotation = Quaternion.Euler(24f, 262f, 0f);
            }
            Portal portal = game.Stage.Portal;
            yield return Until(() => portal.IsOpen, 12f);
            yield return Snap("01_portal");
            yield return new WaitForSeconds(0.55f);
            yield return Snap("02_arrival");
            Radio radio = game.Stage.Radio;
            yield return Until(() => radio.Current != null, 8f);
            yield return new WaitForSeconds(1.2f);
            yield return Snap("03_mira");
            buttons.rests = false;
            if (!what.Contains("again"))
            {
                yield return Until(() => Page() != null && Page().title == "Your road", 20f);
                buttons.rests = true;
                yield return new WaitForSeconds(0.8f);
                yield return Snap("04_yourroad");
                buttons.Do("ok");
                yield return Until(() => Page() != null && Page().title == "What a road!", 5f);
                yield return new WaitForSeconds(0.45f);
                yield return Snap("05_made");
                buttons.Do("down", "ok");
                yield return new WaitForSeconds(1.2f);
                yield return Snap("06_another");
                Say($"made a road of {builder.Path.Length:0.0} m, {builder.Path.Issues}");

                // The robots know this road.
                MakeRoad();
                buttons.Do("up", "ok");
                yield return new WaitForSeconds(1f);
            }
            looksAtCar = true;
            racer.gameObject.AddComponent<RobotCarInput>();
            buttons.rests = false;

            for (int chapter = 1; chapter <= 5; chapter++)
            {
                float started = Time.time;
                slowest = 0f;
                yield return Until(() => Asks("Start"), 40f);
                buttons.rests = true;
                yield return new WaitForSeconds(0.9f);
                yield return Snap($"1{chapter}_task");
                buttons.rests = false;
                yield return Until(() => game.Race != null && game.Race.Seconds > 0.4f, 12f);
                yield return Snap($"2{chapter}_go");
                yield return new WaitForSeconds(3f);
                yield return Snap($"3{chapter}_race");
                yield return new WaitForSeconds(4f);
                yield return Snap($"4{chapter}_race");
                if (chapter == 2)
                {
                    // The robot stays in the middle and misses some.
                    yield return new WaitForSeconds(9f);
                    while (game.Race != null && !game.Race.IsOver) game.Race.CatchSpark();
                }
                yield return Until(() => game.Race == null || game.Race.IsOver, 150f);
                Race race = game.Race;
                if (race != null) Say($"chapter {chapter}: won {race.HasWon} laps {race.LapsDone}/{race.Laps} gates {race.GatesPassed}/{race.GatesToPass} sparks {race.SparksCaught}/{race.SparksToCatch} time {race.Seconds:0.0} left {race.TimeLeft:0.0} best {race.BestLap:0.0} length {builder.Path.Length:0.0} slowest frame {slowest * 1000f:0} ms");
                yield return new WaitForSeconds(0.5f);
                yield return Snap($"5{chapter}_end");
                if (race != null && !race.HasWon) chapter--;
                if (chapter == 5) break;
                if (race != null && race.HasWon)
                {
                    buttons.rests = true;
                    yield return new WaitForSeconds(1.9f);
                    buttons.rests = false;
                    yield return Until(() => Asks("Next"), 15f);
                    yield return new WaitForSeconds(0.3f);
                    yield return Snap($"6{chapter}_stars");
                }
            }
            yield return Until(() => portal.IsOpen, 12f);
            yield return Snap("71_portal");
            yield return new WaitForSeconds(2.5f);
            yield return Snap("72_wayhome");
            yield return Until(() => !portal.IsOpen, 60f);
            yield return Snap("73_flash");
            yield return Until(() => Asks("THE END"), 40f);
            buttons.rests = true;
            yield return new WaitForSeconds(0.8f);
            yield return Snap("74_end");
            Say($"story done after {Time.timeSinceLevelLoad:0} s, errors {errors}");
            Done();
        }

        void Done()
        {
            Say("finished, errors " + errors);
            Finished?.Invoke();
        }
    }
}
