using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    public enum BuildAction { PointAdded, LoopClosed, BallGrabbed, Undone, Cleared, Refused }

    /// <summary>
    /// The track editor the player uses. Each frame it aims, reads the buttons and changes the layout.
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
        RoadMaker maker;
        int roadNumber;
        bool showingPreview;
        bool pathChanged;
        bool settingsChanged;

        /// <summary>The placed points. Save these to save the track.</summary>
        public TrackLayout Layout { get; } = new TrackLayout();

        /// <summary>The finished road, without the preview. The car will follow this.</summary>
        public TrackPath Path { get; } = new TrackPath();

        public TrackSettings Settings => settings;

        /// <summary>True while the player drags a ball. The solid road waits until it is let go.</summary>
        public bool IsDragging => dragged >= 0;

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
            Built?.Invoke(BuildAction.LoopClosed);
            return true;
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
            Rebuild();
        }

        void Update()
        {
            if (settingsChanged) Refresh();
            if (IsLocked)
            {
                StopDragging();
                DrawLocked();
                return;
            }

            if (input.ClearPressed)
            {
                StopDragging();
                if (Layout.Points.Count > 0) Built?.Invoke(BuildAction.Cleared);
                Layout.Clear();
            }
            else if (input.UndoPressed)
            {
                StopDragging();
                bool undone = Layout.Undo();
                Built?.Invoke(undone ? BuildAction.Undone : BuildAction.Refused);
            }

            Aim aim = TakeAim();
            if (dragged >= 0) Drag(aim);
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
                done = BuildAction.LoopClosed;
            }
            else if (aim.ball >= 0)
            {
                dragged = aim.ball;
                draggedSince = Time.unscaledTime;
                done = BuildAction.BallGrabbed;
            }
            else if (aim.addsPoint)
            {
                Layout.Add(aim.spot);
                done = BuildAction.PointAdded;
            }
            input.Feedback(done != BuildAction.Refused);
            Built?.Invoke(done);
        }

        void Drag(Aim aim)
        {
            if (!input.PlaceHeld) StopDragging();
            else if (Time.unscaledTime > draggedSince + HoldToDrag && aim.canStand && HasGap(dragged, aim.spot)) Layout.Move(dragged, aim.spot);
        }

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
            preview.Build(previewPoints, aim.closesLoop, settings, room);
            view.Show(preview, Layout.Points.Count - 1);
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
        bool NearFirstPoint(Vector3 spot) =>
            Vector3.Distance(spot, Layout.Points[0]) < Mathf.Max(settings.closeDistance, settings.width);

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
