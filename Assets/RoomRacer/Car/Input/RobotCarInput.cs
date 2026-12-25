using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Drives by itself: it looks a little way ahead, steers for the middle of the track and slows down for bends.
    /// For trying out a track without a controller. The driving help uses the same eyes.
    /// </summary>
    [RequireComponent(typeof(CarOnTrack))]
    [AddComponentMenu("Room Racer/Robot Car Input")]
    public sealed class RobotCarInput : CarInput
    {
        // Uses this much of the grip in a bend, so there is some left for mistakes.
        const float Bravery = 0.55f;

        [Tooltip("1 drives at top speed wherever the bends allow it.")]
        [Range(0.1f, 1f)] [SerializeField] float gas = 1f;

        CarOnTrack racer;

        public override bool PutBackPressed => false;
        public override CarControls Controls => racer.Path.Length > 0f ? Drive(racer.Car, racer.Path, racer.Place, gas) : default;

        void Awake() => racer = GetComponent<CarOnTrack>();

        /// <summary>What to press, this many metres from the start of the track.</summary>
        public static CarControls Drive(Car car, TrackPath path, float place, float gas)
        {
            float speed = Mathf.Max(car.Speed, 0.2f);
            float wanted = Mathf.Min(gas * car.Settings.topSpeed, SafeSpeed(car, path, place));
            return new CarControls
            {
                steer = SteerForRoad(car, path, place),
                gas = wanted / car.Settings.topSpeed,
                brake = speed > wanted + 0.4f ? 0.4f : 0f,
            };
        }

        /// <summary>Where to push the stick to end up in the middle of the road, or this far to the right of it (metres).</summary>
        public static float SteerForRoad(Car car, TrackPath path, float place, float lane = 0f)
        {
            float speed = Mathf.Max(car.Speed, 0.2f);
            TrackSample ahead = path.Evaluate(place + 0.22f + 0.16f * speed);
            Vector3 aim = car.transform.InverseTransformPoint(ahead.position + ahead.right * Mathf.Clamp(lane, -ahead.half, ahead.half));
            aim.y = 0f;
            float bend = 2f * aim.x / Mathf.Max(aim.sqrMagnitude, 0.01f);
            return car.StickFor(Mathf.Atan(car.Wheelbase * bend) * Mathf.Rad2Deg);
        }

        /// <summary>How fast the car can go here without sliding off in the next bend (metres per second).</summary>
        public static float SafeSpeed(Car car, TrackPath path, float place)
        {
            float sharpest = 0.01f;
            for (float ahead = 0f; ahead < 0.3f + 0.4f * Mathf.Max(car.Speed, 0.2f); ahead += 0.05f)
                sharpest = Mathf.Max(sharpest, Mathf.Abs(path.Evaluate(place + ahead).bend));
            return Mathf.Sqrt(car.Settings.grip * Physics.gravity.magnitude * Bravery / sharpest);
        }
    }
}
