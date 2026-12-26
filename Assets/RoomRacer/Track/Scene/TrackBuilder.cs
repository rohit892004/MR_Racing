using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    public enum BuildAction { PointAdded, LoopClosed, BallGrabbed, Undone, Cleared, Refused, LoopMended }

    /// <summary>
    /// The track editor the player uses. Each frame it aims, reads the buttons and changes the layout. A press puts a ball on the
    /// floor. Whoever holds the button pulls the road along, once around the room and back to the first ball.
    /// The view, the balls and the pointer only draw what it tells them.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Track Builder")]
    public sealed class TrackBuilder : MonoBehaviour
    {
        // How close the ray has to pass to a ball to pick it (metres).
        const float PickRadius = 0.06f;

        // The first ball closes the loop, and it is often far away. So it is easier to hit: this much for every metre.
        const float PickFirstPerMetre = 0.13f;

        // Only somebody who holds the trigger wants to move a ball. A short pull next to one does nothing (seconds).
        const float HoldToDrag = 0.22f;

        // A road that is pulled along gets another ball every so far. It doesn't jump up on a table on its way, and shorter than
        // this it doesn't close by itself (metres).
        const float PulledStep = 0.55f;
        const float PulledRise = 0.25f;
        const float ShortestPulled = 2.4f;

        // So long the mender may work in one frame (milliseconds). The rest waits for the next one.
        const double MendingTime = 4.0;

        [SerializeField] TrackSettings settings;
        [SerializeField] TrackInput input;
        [SerializeField] TrackView view;
        [SerializeField] TrackPointer pointer;
        [SerializeField] PointMarkers markers;

        readonly TrackPath preview = new TrackPath();
        readonly List<Vector3> previewPoints = new List<Vector3>();
        readonly List<Vector3> balls = new List<Vector3>();
        PhysicsSurfaceProbe room;
        int dragged = -1;
        float draggedSince;
        Vector3 draggedFrom;
        bool isPulling;
        readonly Stack<int> pulls = new Stack<int>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        RoadMender mender;
        bool isMendingNow;
        RoadMaker maker;
        int roadNumber;
        bool showingPreview;
        bool pathChanged;
        bool settingsChanged;

        /// <summary>The placed points. Save these to save the track.</summary>
        public TrackLayout Layout { get; } = new TrackLayout();

        /// <summary>Paints the chequered line this many metres from the first ball. A race can begin and end somewhere else.</summary>
        public void MarkStart(float metres) => view.MarkStart(Path, metres);

        /// <summary>The finished road, without the preview. The car will follow this.</summary>
        public TrackPath Path { get; } = new TrackPath();

        public TrackSettings Settings => settings;

        /// <summary>True while the player drags a ball. The solid road waits until it is let go.</summary>
        public bool IsDragging => dragged >= 0;

        /// <summary>True while the player holds the button and pulls the road along.</summary>
        public bool IsPulling => isPulling;

        /// <summary>The road was just closed or changed, and it looks for a way past things that are in the way.</summary>
        public bool IsMending => mender != null && mender.IsBusy;

        /// <summary>
        /// How wide the finished road should be (metres). Several cars side by side need more than one. It gets as wide as
        /// there is room for. 0 is the width from the settings.
        /// </summary>
        public float RoadWidth
        {
            get => Path.WantedWidth;
            set
            {
                if (Mathf.Approximately(Path.WantedWidth, value)) return;
                Path.WantedWidth = value;
                if (room != null) Rebuild();
            }
        }

        /// <summary>The road is one that Make Road laid, and nobody changed it since.</summary>
        public bool IsMadeByGame { get; private set; }

        /// <summary>Raised after the finished road changes.</summary>
        public event Action TrackChanged;

        /// <summary>Raised when the player does something, for sounds and hints.</summary>
        public event Action<BuildAction> Built;

        /// <summary>Locked, nobody can change the road, and the balls and the pointer are gone. For during a race.</summary>
        public bool IsLocked { get; set; }

        /// <summary>What the player draws with, for a sign.</summary>
        public string Pointer => input != null ? input.Pointer : "";

        /// <summary>How far there is nothing real in the way, for things that float in front of the player (metres).</summary>
        public float SeeAlong(Ray ray, float range) => input != null ? input.SeeAlong(ray, range, settings.roomLayers) : range;

        /// <summary>
        /// Lays a road by itself, on the free floor around the player. Every time another one. Width is for several cars side by
        /// side (metres), or 0.
        /// </summary>
        public void MakeRoad(Vector3 eyes, Vector3 ahead, float width = 0f)
        {
            StopDragging();
            maker ??= new RoadMaker(settings, room);
            if (roadNumber == 0) roadNumber = UnityEngine.Random.Range(1, 100000);
            Layout.Set(maker.Make(eyes, ahead, ++roadNumber, width), true);
            IsMadeByGame = true;
            Built?.Invoke(BuildAction.LoopClosed);
        }

        /// <summary>The road goes from the last ball straight back to the first one. False with less than three balls.</summary>
        public bool CloseLoop()
        {
            if (!Layout.CanClose) return false;
            StopDragging();
            Layout.Close();
            Finish();
            return true;
        }

        // The loop is closed. Where it is red, it gets mended, so nobody has to look for the ball that is wrong.
        void Finish()
        {
            isPulling = false;
            pulls.Clear();
            Built?.Invoke(BuildAction.LoopClosed);
            Mend();
        }

        void Mend()
        {
            if (!Layout.IsClosed || Path.Issues == TrackIssue.None) return;
            mender ??= new RoadMender(settings, room);
            mender.Begin(Layout.Points);
        }

        void GoOnMending()
        {
            clock.Restart();
            while (mender.Step() && clock.Elapsed.TotalMilliseconds < MendingTime) { }
            if (mender.IsBusy || !mender.HasChanged) return;
            isMendingNow = true;
            Layout.Set(new List<Vector3>(mender.Points), true);
            isMendingNow = false;
            Built?.Invoke(BuildAction.LoopMended);
        }

        /// <summary>Measures the room again and rebuilds the road. Call this if the room changes under a finished track.</summary>
        public void Refresh()
        {
            settingsChanged = false;
            Path.ForgetRoom();
            preview.ForgetRoom();
            Rebuild();
        }

        void Awake()
        {
            if (settings == null || view == null || pointer == null || markers == null || input == null)
            {
                Debug.LogError("Track Builder has an empty slot in the Inspector. The Room Racer menu creates one that is ready to use.", this);
                enabled = false;
                return;
            }
            room = new PhysicsSurfaceProbe(settings);
        }

        void OnEnable()
        {
            Layout.Changed += OnLayoutChanged;
            settings.Changed += OnSettingsChanged;
        }

        void OnDisable()
        {
            Layout.Changed -= OnLayoutChanged;
            if (settings != null) settings.Changed -= OnSettingsChanged;
        }

        void OnSettingsChanged() => settingsChanged = true;

        void OnLayoutChanged()
        {
            IsMadeByGame = false;

            // Somebody else changed the road in the meantime, so what the mender found out is about another one.
            if (!isMendingNow) mender?.Stop();
            Rebuild();
        }

        void Update()
        {
            if (settingsChanged) Refresh();
            if (IsLocked)
            {
                StopDragging();
                isPulling = false;
                mender?.Stop();
                DrawLocked();
                return;
            }
            if (IsMending) GoOnMending();

            if (input.ClearPressed)
            {
                StopDragging();
                isPulling = false;
                pulls.Clear();
                if (Layout.Points.Count > 0) Built?.Invoke(BuildAction.Cleared);
                Layout.Clear();
            }
            else if (input.UndoPressed)
            {
                StopDragging();
                isPulling = false;
                bool undone = Undo();
                Built?.Invoke(undone ? BuildAction.Undone : BuildAction.Refused);
            }

            Aim aim = TakeAim();
            if (dragged >= 0) Drag(aim);
            else if (isPulling) Pull(aim);
            else if (input.PlacePressed) Press(aim);

            // Aim again: the press may have changed what the next one would do.
            Draw(TakeAim());
        }

        Aim TakeAim()
        {
            var aim = new Aim { ball = -1 };
            if (!input.TryGetRay(out aim.ray)) return aim;

            float reach = settings.pointerRange;
            if (input.TryHitRoom(aim.ray, reach, settings.roomLayers, out aim.surface, out aim.surfaceUp))
            {
                reach = Vector3.Distance(aim.ray.origin, aim.surface);
                aim.hitsRoom = true;
                aim.spot = aim.surface + Vector3.up * settings.lift;
                aim.canStand = Vector3.Angle(aim.surfaceUp, Vector3.up) <= settings.steepestSurface;
                if (dragged < 0) aim.spot = PullOntoRoad(aim.spot);
            }

            aim.ball = FindBall(aim.ray, reach);
            aim.closesLoop = Layout.CanClose && (aim.ball == 0 || aim.canStand && NearFirstPoint(aim.spot));
            aim.addsPoint = !Layout.IsClosed && !aim.closesLoop && aim.ball < 0 && aim.canStand && HasGap(Layout.Points.Count, aim.spot);
            return aim;
        }

        void Press(Aim aim)
        {
            BuildAction done = BuildAction.Refused;
            if (aim.closesLoop)
            {
                Layout.Close();
                input.Feedback(true);
                Finish();
                return;
            }
            if (aim.ball >= 0)
            {
                dragged = aim.ball;
                draggedSince = Time.unscaledTime;
                draggedFrom = Layout.Points[dragged];
                done = BuildAction.BallGrabbed;
            }
            else if (aim.addsPoint)
            {
                pulls.Push(Layout.Points.Count);
                Layout.Add(aim.spot);
                draggedSince = Time.unscaledTime;
                isPulling = true;
                done = BuildAction.PointAdded;
            }
            input.Feedback(done != BuildAction.Refused);
            Built?.Invoke(done);
        }

        void Drag(Aim aim)
        {
            if (!input.PlaceHeld)
            {
                bool wasMoved = Layout.Points[dragged] != draggedFrom;
                StopDragging();
                if (wasMoved) Mend();
                return;
            }
            if (Time.unscaledTime <= draggedSince + HoldToDrag || !aim.canStand) return;

            int last = Layout.Points.Count - 1;
            bool isEnd = !Layout.IsClosed && (dragged == 0 || dragged == last);
            if (isEnd && Layout.Points.Count > 3 && IsNear(aim.spot, Layout.Points[last - dragged]))
            {
                // One end comes back to the other one. Two balls on the same spot would be a bend that no car can take.
                if (dragged == 0) Layout.Move(0, Layout.Points[last]);
                dragged = -1;
                Layout.CloseWithout(last);
                input.Feedback(true);
                Finish();
            }
            else if (isEnd && dragged == last && FromAbove(aim.spot - draggedFrom) >= PulledStep)
            {
                // Whoever pulls so far at the end of the road wants more road.
                int end = dragged;
                dragged = -1;
                Layout.Move(end, draggedFrom);
                pulls.Push(Layout.Points.Count);
                isPulling = true;
                Pull(aim);
            }
            else if (HasGap(dragged, aim.spot)) Layout.Move(dragged, aim.spot);
        }

        // The button is still down after a ball was put on the floor. The road follows the pointer, and closes by itself when it comes
        // back to the first ball.
        void Pull(Aim aim)
        {
            bool isHeld = input.PlaceHeld;
            if (!isHeld) isPulling = false;
            if (Layout.IsClosed || !aim.canStand || Time.unscaledTime < draggedSince + HoldToDrag) return;

            Vector3 step = aim.spot - Layout.Points[Layout.Points.Count - 1];
            if (Layout.CanClose && NearFirstPoint(aim.spot) && Path.Length + step.magnitude > ShortestPulled)
            {
                Layout.Close();
                input.Feedback(true);
                Finish();
                return;
            }

            // Where the player lets go, the road ends.
            float far = FromAbove(step);
            if (far < (isHeld ? PulledStep : settings.minPointGap) || Mathf.Abs(step.y) > Mathf.Max(PulledRise, far * 0.5f)) return;
            Layout.Add(aim.spot);
            input.Feedback(true);
            Built?.Invoke(BuildAction.PointAdded);
        }

        // Takes back everything that was pulled in one go, and otherwise one ball. A closed loop only opens.
        bool Undo()
        {
            int start = pulls.Count > 0 && !Layout.IsClosed ? pulls.Pop() : -1;
            if (start < 0 || start >= Layout.Points.Count) return Layout.Undo();
            var left = new List<Vector3>();
            for (int i = 0; i < start; i++) left.Add(Layout.Points[i]);
            Layout.Set(left, false);
            return true;
        }

        static float FromAbove(Vector3 gap) => new Vector2(gap.x, gap.z).magnitude;

        void StopDragging()
        {
            if (dragged < 0) return;
            dragged = -1;
            view.MakeSolid(Path);
            TrackChanged?.Invoke();
        }

        void Rebuild()
        {
            // Another script can load or clear a track in the middle of a drag.
            if (dragged >= Layout.Points.Count) dragged = -1;

            Path.Build(Layout.Points, Layout.IsClosed, settings, room);
            pathChanged = true;

            balls.Clear();
            for (int i = 0; i < Layout.Points.Count; i++)
                balls.Add(Path.Samples.Count > 0 ? Path.AtPoint(i) : Layout.Points[i]);

            if (dragged < 0) view.MakeSolid(Path);
            TrackChanged?.Invoke();
        }

        void Draw(Aim aim)
        {
            bool previewing = dragged < 0 && Layout.Points.Count > 0 && (aim.addsPoint || aim.closesLoop);
            if (previewing) ShowPreview(aim);
            else if (showingPreview || pathChanged) view.Show(Path);
            showingPreview = previewing;
            pathChanged = false;

            int highlighted = dragged >= 0 ? dragged : aim.closesLoop ? 0 : aim.ball;
            // Somebody who isn't pointing at anything is not drawing, so the balls are not in the way then.
            markers.Show(aim.hitsRoom || dragged >= 0 ? balls : (IReadOnlyList<Vector3>)Array.Empty<Vector3>(), highlighted);

            if (aim.hitsRoom) pointer.Show(aim.ray.origin, aim.surface, aim.surfaceUp, aim.canStand, input.ShowsRay);
            else pointer.Hide();
        }

        void DrawLocked()
        {
            if (showingPreview || pathChanged) view.Show(Path);
            showingPreview = pathChanged = false;
            markers.Show(Array.Empty<Vector3>(), -1);
            pointer.Hide();
        }

        // The road as it would be after the next press, with the new part drawn faintly.
        void ShowPreview(Aim aim)
        {
            previewPoints.Clear();
            for (int i = 0; i < Layout.Points.Count; i++) previewPoints.Add(Layout.Points[i]);
            if (!aim.closesLoop) previewPoints.Add(aim.spot);
            // As wide as the road will be, or it jumps when the ball is there, and its glow lies beside it.
            preview.WantedWidth = Path.WantedWidth;
            preview.Build(previewPoints, aim.closesLoop, settings, room);

            // What is pulled along is already there, as far as the player is concerned.
            if (isPulling) view.Show(preview);
            else view.Show(preview, Layout.Points.Count - 1);
        }

        int FindBall(Ray ray, float reach)
        {
            int nearest = -1;
            float nearestGap = 1f;
            for (int i = 0; i < balls.Count; i++)
            {
                Vector3 toBall = balls[i] - ray.origin;
                float along = Vector3.Dot(toBall, ray.direction);
                float radius = i == 0 && Layout.CanClose ? Mathf.Max(PickRadius, along * PickFirstPerMetre) : PickRadius;
                if (along < 0f || along > reach + radius) continue;

                // The one that is hit best, for its size.
                float gap = (toBall - ray.direction * along).magnitude / radius;
                if (gap >= nearestGap) continue;
                nearest = i;
                nearestGap = gap;
            }
            return nearest;
        }

        // A new point on or right next to the road goes to the middle of it. That way the two parts join cleanly.
        Vector3 PullOntoRoad(Vector3 spot)
        {
            const float SameLevel = 0.1f;
            const float SkipLastStretch = 1f;
            float nearest = settings.width * 0.6f;
            Vector3 result = spot;
            for (int i = 0; i < Path.Samples.Count; i++)
            {
                TrackSample road = Path.Samples[i];
                if (Path.Length - road.distance < SkipLastStretch) break;

                Vector3 gap = road.position - spot;
                if (Mathf.Abs(gap.y) > SameLevel) continue;
                gap.y = 0f;
                if (gap.magnitude >= nearest) continue;
                nearest = gap.magnitude;
                result = road.position;
            }
            return result;
        }

        // Any closer than the width of the road, the two ends would lie on top of each other.
        bool NearFirstPoint(Vector3 spot) => IsNear(spot, Layout.Points[0]);

        bool IsNear(Vector3 spot, Vector3 end) => Vector3.Distance(spot, end) < Mathf.Max(settings.closeDistance, settings.width);

        // Keeps a new or dragged point away from the ones before and after it. Measured from above, because a road
        // can't go straight up.
        bool HasGap(int index, Vector3 spot)
        {
            int count = Layout.Points.Count;
            for (int step = -1; step <= 1; step += 2)
            {
                int other = Layout.IsClosed ? (index + step + count) % count : index + step;
                if (other < 0 || other >= count) continue;

                Vector3 gap = Layout.Points[other] - spot;
                gap.y = 0f;
                if (gap.magnitude < settings.minPointGap) return false;
            }
            return true;
        }

        struct Aim
        {
            public Ray ray;
            public bool hitsRoom;
            public bool canStand;
            public Vector3 surface;
            public Vector3 surfaceUp;
            public Vector3 spot;
            public int ball;
            public bool closesLoop;
            public bool addsPoint;
        }
    }
}
