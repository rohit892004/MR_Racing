using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The parts of the game, and the steps that every way to play needs: menus, drawing a road, taking the car. The Game
    /// makes one for its story and for free driving, and hands it to every Game Mode.
    /// </summary>
    public sealed class Stage
    {
        /// <summary>The car waits this far behind the start line (metres).</summary>
        public const float BehindStart = 0.32f;

        static readonly int[] HappyScale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };

        readonly HeldRemarks heldRemarks;
        readonly PadSign padSign;
        CarCopy visitor;
        int pointedAt = -1;
        bool wasHeld;
        bool isInAHurry;
        int timesPutDown;

        public Stage(Component game, GameLook look, TrackBuilder builder, CarOnTrack racer)
        {
            Look = look;
            Builder = builder;
            Racer = racer;
            Radio = game.GetComponentInChildren<Radio>();
            Music = game.GetComponentInChildren<Music>();
            Buttons = game.GetComponentInChildren<MenuButtons>();
            Room = game.GetComponentInChildren<RoomLight>();
            Tank = game.GetComponentInChildren<BoostTank>();
            Keeper = game.GetComponentInChildren<RoadKeeper>();
            Card = game.GetComponentInChildren<Card>();
            CarSign = game.GetComponentInChildren<CarSign>();
            padSign = game.GetComponentInChildren<PadSign>();
            RoadGlow = game.GetComponentInChildren<RoadGlow>();
            Arches = game.GetComponentInChildren<GateArches>();
            Sparks = game.GetComponentInChildren<SparkField>();
            Echo = game.GetComponentInChildren<Echo>();
            Portal = game.GetComponentInChildren<Portal>();
            Effects = game.GetComponentInChildren<CarEffects>();
            Modes = game.GetComponentsInChildren<GameMode>();

            Help = racer.GetComponent<DrivingHelp>();
            if (Help == null) Help = racer.gameObject.AddComponent<DrivingHelp>();
            Help.enabled = Progress.WantsHelp;
            Seat = new DriverSwitch(racer);
            Driver = racer.GetComponent<CarDriver>();
            Driver.Rules.Insert(0, Seat);

            Hand = racer.GetComponent<CarInHand>();
            if (Hand == null) Hand = racer.gameObject.AddComponent<CarInHand>();
            HoldInput = racer.GetComponent<HoldInput>();
            heldRemarks = new HeldRemarks(Radio);
            HoldGlow.Add(game.gameObject, look, racer, Hand);
            MenuBeam.Add(game.gameObject, look, Buttons, Card);
            Hand.CanTake = false;
            Hand.Taken += OnCarTaken;
            Hand.Released += OnCarReleased;
            Hand.Arrived += OnCarArrived;
            Hand.PutDown += OnCarPutDown;
            Builder.Built += OnBuilt;
        }

        public void Close()
        {
            Hand.Taken -= OnCarTaken;
            Hand.Released -= OnCarReleased;
            Hand.Arrived -= OnCarArrived;
            Hand.PutDown -= OnCarPutDown;
            Builder.Built -= OnBuilt;
        }

        public GameLook Look { get; }
        public Radio Radio { get; }
        public Music Music { get; }
        public MenuButtons Buttons { get; }
        public RoomLight Room { get; }
        public BoostTank Tank { get; }
        public RoadKeeper Keeper { get; }
        public Card Card { get; }
        public CarSign CarSign { get; }
        public RoadGlow RoadGlow { get; }
        public GateArches Arches { get; }
        public SparkField Sparks { get; }
        public Echo Echo { get; }
        public Portal Portal { get; }
        public CarEffects Effects { get; }
        public TrackBuilder Builder { get; }
        public CarOnTrack Racer { get; }
        public CarDriver Driver { get; }
        public DriverSwitch Seat { get; }
        public DrivingHelp Help { get; }
        public CarInHand Hand { get; }
        public HoldInput HoldInput { get; }

        /// <summary>The ways to play that were added to the story and free driving.</summary>
        public GameMode[] Modes { get; }

        /// <summary>What was chosen last, or -1 when the player went back.</summary>
        public int Picked { get; set; }

        public bool HasRoad => Builder.Layout.IsClosed && Builder.Path.Length > 1.5f;

        /// <summary>Raised when everything from the last race goes away.</summary>
        public event Action Cleaned;

        /// <summary>Call this once every frame.</summary>
        public void Update()
        {
            CarSign.ShowsWords = Hand.IsBusy || Hand.Invites;

            // The pause menu says it too when there is nothing to drive with.
            if (padSign != null) padSign.IsNeeded = Seat.Driver == RoomRacer.Driver.Player && Time.timeScale > 0f;
            if (Hand.IsInHand) heldRemarks.Watch(Racer.Car.transform, Camera.main.transform.position, Time.deltaTime);
        }

        /// <summary>Shows the buttons of the player's controller again, with one more line below them.</summary>
        public void ShowButtons(string more)
        {
            if (padSign != null) padSign.Announce(more);
        }

        /// <summary>Puts everything away that belongs to a race.</summary>
        public void CleanUp()
        {
            Cleaned?.Invoke();
            Builder.IsLocked = true;
            Builder.RoadWidth = RoadSize.For(Builder.Settings.width);
            Arches.Hide();
            Sparks.Clear();
            Echo.Vanish();
            Portal.Close();
            CarSign.Hide();
            Card.Hide();
            Card.IsAside = false;
            Music.Hurry(false);
            Room.Darkness = visitor != null ? 0.35f : 0f;
            Racer.Barrier = null;
            Racer.OffRoadLimit = float.PositiveInfinity;
            Racer.Home = Vector2.zero;
            Hand.CanTake = Hand.Invites = Hand.OnlyGrip = false;
            Seat.Driver = RoomRacer.Driver.Nobody;
        }

        // ------------------------------------------------------------------ menus

        /// <summary>Shows a list and waits until something is chosen. The number of it ends up in Picked, or -1 for back.</summary>
        public IEnumerator Choose(CardPage page, bool canGoBack = false)
        {
            Card.Show(page);
            yield return null;
            for (;;)
            {
                if (MoveThrough(page)) break;
                if (canGoBack && Buttons.Back)
                {
                    page.selected = -1;
                    Sounds.Play(Sound.Undo);
                    break;
                }
                yield return null;
            }
            Picked = page.selected;
            Card.Hide();
        }

        /// <summary>Moves through the items of a card that is shown. True when the player chooses the selected one.</summary>
        public bool MoveThrough(CardPage page)
        {
            if (page.goesWithGas && Driver.SteppedOnGas)
            {
                page.selected = 0;
                isInAHurry = true;
                Sounds.Play(Sound.Press);
                return true;
            }

            // A ray goes first, but only when it moves to another item. The stick can still go on from there.
            int before = pointedAt;
            pointedAt = Buttons.Ray.HasValue ? Card.ItemAt(Buttons.Ray.Value) : -1;
            if (pointedAt >= 0 && pointedAt != before && pointedAt != page.selected)
            {
                page.selected = pointedAt;
                Sounds.Play(Sound.Move, 1f, 0.6f);
            }
            int step = page.columns > 1 ? Buttons.Step * page.columns + Buttons.StepAside : Buttons.Step;
            if (step != 0 && page.items.Length > 1)
            {
                page.selected = (page.selected + step + page.items.Length) % page.items.Length;
                Sounds.Play(Sound.Move);
            }
            if (Buttons.PointPressed && pointedAt >= 0) page.selected = pointedAt;
            else if (!Buttons.Confirm) return false;
            Sounds.Play(Sound.Press);
            return true;
        }

        /// <summary>Somebody says these lines, one after the other. The card shows who.</summary>
        public IEnumerator Tell(params string[] lines)
        {
            foreach (string name in lines)
            {
                Line line = Radio.Story.Find(name);
                if (line == null) continue;
                Card.Show(new CardPage { line = line });
                yield return Radio.Say(Buttons, name);
            }
            Card.Hide();
        }

        public void SwitchHelp()
        {
            Help.enabled = !Help.enabled;
            Progress.WantsHelp = Help.enabled;
        }

        // ------------------------------------------------------------------ the visitor from the first chapter

        /// <summary>A car that stands in the room and isn't the player's yet.</summary>
        public CarCopy Visitor => visitor;

        public CarCopy Invite(Transform parent)
        {
            Racer.SetAway(true);
            return visitor = new CarCopy(Racer.Car, parent);
        }

        /// <summary>The visitor becomes the player's car.</summary>
        public void EndVisit()
        {
            if (visitor == null) return;
            Effects.Arrive(visitor.Transform.position);
            UnityEngine.Object.Destroy(visitor.Transform.gameObject);
            visitor = null;
            Racer.SetAway(false);
            Room.Darkness = 0f;
        }

        // ------------------------------------------------------------------ drawing the road

        /// <summary>
        /// Goes on as soon as there is a closed road: the one from last time, or a new one. Leaves -1 in Picked when the player
        /// keeps the old one after all.
        /// </summary>
        public IEnumerator NeedRoad(bool newOne)
        {
            if (HasRoad && !newOne)
            {
                // The road from last time is still here.
                bool isFirst = visitor != null;
                EndVisit();
                if (isFirst) yield return Tell("draw4");
                yield break;
            }
            CleanUp();
            wasHeld = isInAHurry = false;
            Music.Play(Tune.Calm);

            // Most players want to drive, and not to build something first. So the easy way comes first.
            bool canGoBack = HasRoad;
            yield return Choose(new CardPage
            {
                title = "Your road", text = "The game lays a road that fits into your room.\nOr you draw one yourself.", items = new[] { "Make one for me", "Draw it myself" },
                footer = canGoBack ? "[B] Keep the old one" : null,
            }, canGoBack);
            if (Picked < 0) yield break;
            if (Picked == 0)
            {
                yield return LetGameBuild();
                if (Picked == 0) yield break;
            }
            else Builder.Layout.Clear();
            yield return DrawRoad();
            Picked = 0;
        }

        // One press, and there is a road. Another press, and there is another one. Leaves 0 in Picked when the player likes it, and
        // 2 for changing it by hand.
        IEnumerator LetGameBuild()
        {
            Card.IsAside = true;
            var page = new CardPage { title = "What a road!", items = new[] { "Ready", "Another one", "Change it myself" }, goesWithGas = true };
            bool isFirst = true;
            do
            {
                MakeRoad();
                EndVisit();
                Seat.Driver = RoomRacer.Driver.Robot;
                if (isFirst) Radio.Remark("draw4", true);
                isFirst = false;
                page.text = $"{Builder.Path.Length:0} metres, made for this room.";
                page.footer = GasGoes("");
                yield return Choose(page);
            }
            while (Picked == 1);
            Seat.Driver = RoomRacer.Driver.Nobody;
            Card.IsAside = false;
        }

        /// <summary>The game lays a new road around the player, wide enough for all cars.</summary>
        public void MakeRoad()
        {
            Transform eyes = Camera.main.transform;
            Builder.MakeRoad(eyes.position, eyes.forward, Builder.RoadWidth);
        }

        IEnumerator DrawRoad()
        {
            Builder.IsLocked = false;
            Card.IsAside = true;
            var page = new CardPage();
            Card.Show(page);
            bool wasClosed = HasRoad;
            if (!wasClosed) Radio.Remark("draw1", true);

            bool saidClose = false;
            bool saidRed = false;
            for (;;)
            {
                int points = Builder.Layout.Points.Count;
                string red = Builder.Path.Issues == TrackIssue.None ? null : $"Red: {Describe(Builder.Path.Issues)}.";
                bool isDone = HasRoad && !Builder.IsMending;
                page.items = isDone ? new[] { "Ready" } : Builder.Layout.CanClose ? new[] { "Close the road" } : new string[0];
                page.footer = isDone ? GasGoes("[B] Undo") : "[B] Undo     Hold [B]: clear everything";
                if (HasRoad && !isDone)
                {
                    page.title = "One moment";
                    page.text = "The road finds its way around the things in your room.";
                }
                else if (!isDone)
                {
                    wasClosed = false;
                    page.title = "Draw a road";
                    page.text = Builder.Layout.IsClosed ? "That is too short for a car. [B] opens it again."
                        : points == 0 ? $"Point {Builder.Pointer} at the floor. Hold the trigger and pull the road along, once around and back to the start."
                        : Builder.IsPulling ? points < 3 ? "Keep holding the trigger, and draw a loop." : "Now back to the first ball. There the road closes by itself."
                        : points < 3 ? $"Hold the trigger to pull the road along, or pull it {(points == 1 ? "twice" : "once")} more for single balls."
                        : $"{(red == null ? "" : red + "\n")}Go on, or press [A]. Then the road closes by itself.";
                    if (points >= 3 && !saidClose)
                    {
                        saidClose = true;
                        Radio.Remark("draw2", true);
                    }
                }
                else
                {
                    if (!wasClosed)
                    {
                        wasClosed = true;
                        EndVisit();
                        if (red == null) Radio.Remark("draw4", true);
                    }
                    if (red != null && !saidRed && !Builder.IsDragging)
                    {
                        saidRed = true;
                        Radio.Remark("draw3", true);
                    }
                    page.title = red == null ? "What a road!" : "Almost";
                    page.text = red == null ? "Hold the trigger on a ball to move it." : $"{red} Hold the trigger on a ball to move it, or try it like this.";
                }
                if (isDone && Driver.SteppedOnGas)
                {
                    isInAHurry = true;
                    break;
                }
                if (Buttons.Confirm && !Builder.IsDragging && !Builder.IsPulling && !Builder.IsMending)
                {
                    if (isDone) break;
                    Builder.CloseLoop();
                }
                yield return null;
            }
            Sounds.Play(Sound.Press);
            Builder.IsLocked = true;
            Card.Hide();
            Card.IsAside = false;
            EndVisit();
        }

        // For whoever has a gamepad or a joystick in the hands.
        static string GasGoes(string before)
        {
            bool hasPedal = InHands.Kind == InputKind.Gamepad || InHands.Kind == InputKind.Joystick;
            return hasPedal ? $"{(before.Length > 0 ? before + "     " : "")}{InHands.Now.Label(PadUse.Gas)} Drive" : before.Length > 0 ? before : null;
        }

        static string Describe(TrackIssue issues)
        {
            var list = new List<string>();
            if ((issues & TrackIssue.TurnTooTight) != 0) list.Add("the bend is tight");
            if ((issues & TrackIssue.TooSteep) != 0) list.Add("too steep");
            if ((issues & TrackIssue.NotEnoughHeadroom) != 0) list.Add("too low to pass under");
            if ((issues & TrackIssue.SomethingInTheWay) != 0) list.Add("something is in the way");
            return string.Join(", ", list);
        }

        void OnBuilt(BuildAction action)
        {
            switch (action)
            {
                case BuildAction.PointAdded: Sounds.Play(Sound.Point, Note(Builder.Layout.Points.Count % HappyScale.Length)); break;
                case BuildAction.LoopClosed:
                    Sounds.Play(Sound.Road);
                    RoadGlow.SendWave();
                    break;
                case BuildAction.LoopMended:
                    Sounds.Play(Sound.Gate);
                    RoadGlow.SendWave();
                    break;
                case BuildAction.BallGrabbed: Sounds.Play(Sound.Move); break;
                case BuildAction.Undone:
                case BuildAction.Cleared: Sounds.Play(Sound.Undo); break;
                default: Sounds.Play(Sound.Denied); break;
            }
        }

        // ------------------------------------------------------------------ taking the car

        /// <summary>
        /// The player takes the car in the hand, looks at it from all sides and lets it go. Once for every road: after that it
        /// is still possible until the race starts, but nobody has to.
        /// </summary>
        public IEnumerator TakeCar()
        {
            if (wasHeld || HoldInput == null) yield break;
            wasHeld = true;

            // Whoever stepped on the gas already wants to drive.
            if (isInAHurry)
            {
                isInAHurry = false;
                yield break;
            }
            Seat.Driver = RoomRacer.Driver.Nobody;
            Hand.CanTake = Hand.Invites = true;
            Card.IsAside = true;
            Radio.Remark("hold1", true);
            var page = new CardPage { title = "Take the car" };
            Card.Show(page);
            int before = timesPutDown;
            while (timesPutDown == before)
            {
                page.text = Hand.IsBusy ? "Turn it around, look underneath. Let go, and it jumps to the start line." : HoldInput.HowTo;
                page.items = Hand.IsBusy ? new string[0] : new[] { "Put it there for me" };
                if (!Hand.IsBusy && (Buttons.Confirm || Driver.SteppedOnGas))
                {
                    Sounds.Play(Sound.Press);
                    break;
                }
                yield return null;
            }
            Hand.Invites = false;
            Card.Hide();
            Card.IsAside = false;
            if (timesPutDown == before) yield break;
            yield return Steps.Wait(0.6f);
            Radio.Remark("hold6", true);
            while (Radio.Current != null) yield return null;
        }

        void OnCarTaken()
        {
            Sounds.PlayAt(Sound.Take, Racer.Car.transform.position);
            Effects.Catch(Racer.Car.transform.position + Vector3.up * 0.06f, 14);
            heldRemarks.Begin(Racer.Car.transform);
        }

        void OnCarReleased() => Sounds.PlayAt(Sound.Fly, Racer.Car.transform.position);

        void OnCarArrived()
        {
            Sounds.PlayAt(Sound.Grow, Racer.Car.transform.position);
            Effects.Arrive(Racer.Car.transform.position);
        }

        void OnCarPutDown() => timesPutDown++;

        // ------------------------------------------------------------------ small things

        /// <summary>The pitch of a note that always sounds happy after the others.</summary>
        public static float Note(int step) => Mathf.Pow(2f, HappyScale[Mathf.Clamp(step, 0, HappyScale.Length - 1)] / 12f);

        public static int Notes => HappyScale.Length;

        /// <summary>Minutes and seconds.</summary>
        public static string Clock(float seconds) => $"{(int)(seconds / 60f)}:{seconds % 60f:00.0}";
    }
}
