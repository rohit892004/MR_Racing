using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Keeps the car and the track together: puts the car at the start as soon as there is a track, and puts it back
    /// when it falls off, rolls over, gets stuck or when the player asks.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CarDriver))]
    [AddComponentMenu("Room Racer/Car On Track")]
    public sealed class CarOnTrack : MonoBehaviour
    {
        // The car comes down from this height, so you see it land (metres).
        const float DropFrom = 0.03f;

        // Lying on its side, flying or stuck for this long, the car needs help (seconds).
        const float HelpAfter = 1.5f;

        // Falling this far below the track means there is no floor there (metres).
        const float DeepestFall = 1.5f;

        // Farther from the last spot than this, the car has jumped to another part of the track (metres).
        const float Near = 0.5f;

        // A car that stays within this circle while the player pushes a pedal is stuck (metres). On the road too: it can hang on the
        // edge, with its wheels in the air. Most players push the pedal again and again then, so for this long after a push they are
        // still trying (seconds).
        const float StuckWithin = 0.06f;
        const float StillTrying = 0.8f;

        [SerializeField] Car car;

        [Tooltip("Leave empty to use the one in the scene.")]
        [SerializeField] TrackBuilder builder;

        CarDriver driver;
        float place;
        float inTrouble;
        float offRoadFor;
        float triedAt = float.NegativeInfinity;
        Vector3 wasFreeAt;
        float lowest;
        bool hasDriven;
        bool isAway;

        /// <summary>How far along the track the car is (metres from the start).</summary>
        public float Place => place;

        public Car Car => car;
        public TrackPath Path => builder.Path;

        /// <summary>After this many seconds next to the road, the car goes back. Infinity lets it drive anywhere.</summary>
        public float OffRoadLimit { get; set; } = float.PositiveInfinity;

        /// <summary>Where the car waits before it drives: metres from the start line, and metres to the right.</summary>
        public Vector2 Home { get; set; }

        /// <summary>The car is never put back past this place, so it can't skip a gate. Null for no limit.</summary>
        public float? Barrier { get; set; }

        /// <summary>Raised after the car was put back. True when the player asked for it.</summary>
        public event Action<bool> WasPutBack;

        void Awake()
        {
            driver = GetComponent<CarDriver>();
            if (builder == null) builder = FindAnyObjectByType<TrackBuilder>();
            car.gameObject.SetActive(false);
            if (builder != null) return;
            Debug.LogError("The car needs a Track Builder in the scene.", this);
            enabled = false;
        }

        void OnEnable()
        {
            if (builder != null) builder.TrackChanged += OnTrackChanged;
        }

        void OnDisable()
        {
            if (builder != null) builder.TrackChanged -= OnTrackChanged;
        }

        void Update()
        {
            if (!car.gameObject.activeSelf || car.IsHeld || Time.deltaTime <= 0f) return;

            inTrouble = NeedsHelp() ? inTrouble + Time.deltaTime : 0f;
            offRoadFor = car.IsOnRoad ? 0f : offRoadFor + Time.deltaTime;
            bool fell = car.transform.position.y < lowest - DeepestFall;
            if (driver.PutBackPressed || fell || inTrouble > HelpAfter || offRoadFor > OffRoadLimit)
            {
                PutBack(place);
                WasPutBack?.Invoke(driver.PutBackPressed);
            }
            else FollowCar();
        }

        /// <summary>Puts the car on the track, this many metres from the start. Across is metres to the right.</summary>
        public void PutBack(float metres, float across = 0f, float dropFrom = DropFrom)
        {
            if (Path.IsClosed && Barrier.HasValue && Mathf.Repeat(metres - Barrier.Value, Path.Length) < Path.Length * 0.5f)
                metres = Barrier.Value - Margin;
            Pose spot = SpotAt(metres, across, dropFrom, out place);
            car.Place(spot.position, spot.rotation);
            inTrouble = offRoadFor = 0f;
        }

        /// <summary>Puts the car where it waits before it drives.</summary>
        public void PutHome(float dropFrom = DropFrom) => PutBack(Home.x, Home.y, dropFrom);

        /// <summary>The spot this high above the place where the car waits. It looks along the road.</summary>
        public Pose AboveHome(float height) => SpotAt(Home.x, Home.y, height, out _);

        // Half a car and a bit, so it never hangs over the end of an open road.
        float Margin => car.Size.z * 0.6f;

        Pose SpotAt(float metres, float across, float above, out float onRoad)
        {
            onRoad = Path.IsClosed ? Mathf.Repeat(metres, Path.Length) : Mathf.Clamp(metres, Margin, Path.Length - Margin);
            TrackSample road = Path.Evaluate(onRoad);
            return new Pose(road.position + road.right * across + road.up * above, Quaternion.LookRotation(road.forward, road.up));
        }

        /// <summary>Takes the car out of the room, or brings it back.</summary>
        public void SetAway(bool away)
        {
            isAway = away;
            if (away) car.gameObject.SetActive(false);
            else OnTrackChanged();
        }

        // A new track starts with the car at the start. Once you have driven it, the car stays where it was.
        void OnTrackChanged()
        {
            TrackPath path = builder.Path;
            bool fits = path.Length > car.Size.z * 1.5f;
            bool wasThere = car.gameObject.activeSelf;

            // While a ball is dragged, the road you see is not solid yet. A car in the hand doesn't need it.
            car.gameObject.SetActive(fits && !isAway && (car.IsHeld || !builder.IsDragging));
            if (!fits) hasDriven = false;
            if (!car.gameObject.activeSelf) return;

            lowest = float.MaxValue;
            for (int i = 0; i < path.Samples.Count; i++) lowest = Mathf.Min(lowest, path.Samples[i].position.y);

            if (car.IsHeld) return;
            if (!hasDriven) PutBack(0f);
            else if (!wasThere || car.IsOnRoad) PutBack(path.Nearest(car.transform.position));
        }

        void FollowCar()
        {
            if (driver.IsDriving && Mathf.Abs(car.Speed) > 0.1f) hasDriven = true;
            if (!car.IsOnRoad || car.WheelsOnGround < 3) return;

            // Where two parts of the track cross, stay on the one the car was on.
            Vector3 spot = car.transform.position;
            float next = builder.Path.Nearest(spot, place, 1f);
            if (Vector3.Distance(builder.Path.Evaluate(next).position, spot) > Near) next = builder.Path.Nearest(spot);
            place = next;
        }

        bool NeedsHelp()
        {
            // Gas and brake together, or the handbrake, keep it on the spot on purpose.
            CarControls pedals = car.Controls;
            bool wantsToGo = (pedals.gas > 0.1f || pedals.boost) != (pedals.brake > 0.1f) && !pedals.handbrake;
            if (wantsToGo) triedAt = Time.time;
            Vector3 here = car.transform.position;
            bool isFree = Time.time > triedAt + StillTrying || Vector3.Distance(here, wasFreeAt) > StuckWithin;
            if (isFree) wasFreeAt = here;
            return !isFree || car.WheelsOnGround == 0 || car.transform.up.y < 0.3f;
        }
    }
}
