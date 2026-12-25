using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// A helping hand for the player. It steers along with the road, more so near the edge, and takes some gas away
    /// before a bend that is too sharp. The player still decides where to go and how fast.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CarOnTrack), typeof(CarDriver))]
    [AddComponentMenu("Room Racer/Driving Help")]
    public sealed class DrivingHelp : MonoBehaviour, ICarRule
    {
        // Farther than this from the road, the player is on their own (metres).
        const float Reach = 0.6f;

        // The road that the numbers below are made for, from the middle to the edge (metres).
        const float UsualHalf = 0.225f;

        [Tooltip("How much it steers in the middle of the road.")]
        [Range(0f, 1f)] [SerializeField] float inTheMiddle = 0.4f;

        [Tooltip("How much it steers at the edge of the road.")]
        [Range(0f, 1f)] [SerializeField] float atTheEdge = 0.85f;

        [Tooltip("How much faster than safe the car may go into a bend. 1 never slides.")]
        [Range(1f, 3f)] [SerializeField] float daring = 1.3f;

        [Tooltip("From the middle of the road to its edge (metres).")]
        [Range(0.05f, 0.5f)] [SerializeField] float halfRoad = 0.2f;

        CarOnTrack racer;
        CarDriver driver;
        float lane;

        /// <summary>
        /// The player keeps the side of the road that the car is on. For a wide road with several cars. Otherwise the help pulls
        /// everybody to the middle.
        /// </summary>
        public bool KeepsLane { get; set; }

        void Awake()
        {
            racer = GetComponent<CarOnTrack>();
            driver = GetComponent<CarDriver>();
        }

        void OnEnable() => driver.Rules.Insert(0, this);
        void OnDisable() => driver.Rules.Remove(this);

        public CarControls Apply(CarControls wish)
        {
            Car car = racer.Car;
            bool goes = wish.gas > 0.05f || wish.boost;
            if (!goes || !car.gameObject.activeInHierarchy || racer.Path.Length <= 0f) return wish;

            TrackSample road = racer.Path.Evaluate(racer.Place);
            Vector3 offset = car.transform.position - road.position;
            float across = Mathf.Abs(Vector3.Dot(offset, road.right));

            // Going the other way around is allowed too, but then this can't help.
            if (offset.magnitude > Reach || Vector3.Dot(car.transform.forward, road.forward) < 0.2f) return wish;

            float edge = Mathf.Max(halfRoad, road.half - (UsualHalf - halfRoad));
            float hand = Mathf.Lerp(inTheMiddle, atTheEdge, Mathf.InverseLerp(0.35f, 1f, across / edge));

            // While the player steers, the lane goes along with the car.
            float side = Mathf.Clamp(Vector3.Dot(offset, road.right), -edge * 0.75f, edge * 0.75f);
            lane = !KeepsLane ? 0f : Mathf.Abs(wish.steer) > 0.15f ? side : Mathf.MoveTowards(lane, side, 0.05f * Time.deltaTime);
            wish.steer = Mathf.Lerp(wish.steer, RobotCarInput.SteerForRoad(car, racer.Path, racer.Place, lane), hand);

            float limit = RobotCarInput.SafeSpeed(car, racer.Path, racer.Place) * daring;
            if (limit < car.Settings.boostSpeed) wish.boost &= limit > car.Settings.topSpeed * 1.2f;
            wish.gas = Mathf.Min(wish.gas, limit / car.Settings.topSpeed);
            if (car.Speed > limit + 0.3f) wish.brake = Mathf.Max(wish.brake, 0.5f);
            return wish;
        }
    }
}
