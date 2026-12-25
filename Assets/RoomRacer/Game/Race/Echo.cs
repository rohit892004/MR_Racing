using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The rival: a ghost of the player's own car that glides along the road. It slows down for bends like a real car.
    /// Far ahead it takes it easy, far behind it hurries, so a race stays close.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Echo")]
    public sealed class Echo : MonoBehaviour
    {
        // It keeps to the right side, next to the player (metres).
        const float Lane = 0.1f;
        const float AboveRoad = 0.004f;
        const float Push = 5f;
        const float Brakes = 7f;
        const float AppearTime = 1.2f;

        static readonly int Visible = Shader.PropertyToID("_Visible");
        static readonly int Tear = Shader.PropertyToID("_Tear");

        [SerializeField] GameLook look;

        [Tooltip("This far ahead or behind, it slows down or hurries up the most (metres).")]
        [Range(0.5f, 10f)] [SerializeField] float closeRace = 3f;

        [Tooltip("How much slower or faster that is.")]
        [Range(0f, 0.5f)] [SerializeField] float giveAndTake = 0.22f;

        CarSettings settings;
        CarCopy copy;
        Lamp glow;
        TrailRenderer trail;
        Material paint;
        TrackPath path;
        float topSpeed;
        float distance;
        float visible;
        bool isWanted;

        /// <summary>Metres from the start line. Below zero while it waits behind it.</summary>
        public float Distance => distance;

        public float Speed { get; private set; }
        public bool IsRacing { get; set; }

        void Start()
        {
            var racer = FindAnyObjectByType<CarOnTrack>();
            if (racer == null)
            {
                enabled = false;
                return;
            }
            settings = racer.Car.Settings;
            paint = new Material(look.hologram);
            copy = new CarCopy(racer.Car, transform, paint);
            glow = Lamp.Add(copy.Transform.gameObject, "Echo Glow", look.rival, 0.55f, 0.55f, 0.3f);
            glow.transform.localPosition = new Vector3(0f, 0.1f, 0f);

            trail = new GameObject("Trail", typeof(TrailRenderer)).GetComponent<TrailRenderer>();
            trail.transform.SetParent(copy.Transform, false);
            trail.transform.localPosition = new Vector3(0f, 0.045f, -racer.Car.Size.z * 0.45f);
            trail.sharedMaterial = look.beam;
            trail.time = 0.5f;
            trail.widthMultiplier = 0.07f;
            trail.minVertexDistance = 0.02f;
            trail.startColor = new Color(look.rival.r, look.rival.g, look.rival.b, 0.55f);
            trail.endColor = new Color(look.rival.r, look.rival.g, look.rival.b, 0f);
            copy.Show(false);
        }

        void OnDestroy() => Destroy(paint);

        /// <summary>Puts it next to the player, behind the start line. Speed is compared to the car's top speed.</summary>
        public void Appear(TrackPath road, float behindStart, float speed)
        {
            path = road;
            topSpeed = speed * settings.topSpeed;
            distance = -behindStart;
            Speed = 0f;
            IsRacing = false;
            isWanted = true;
            trail.Clear();
        }

        public void Vanish()
        {
            isWanted = false;
            IsRacing = false;
        }

        /// <summary>One frame of racing. Tell it how far the player has come, to keep the race close.</summary>
        public void Race(float time, float playerDistance)
        {
            float lead = Mathf.Clamp((distance - playerDistance) / closeRace, -1f, 1f);
            float wanted = topSpeed * (1f - lead * giveAndTake);
            Speed = Mathf.MoveTowards(Speed, Mathf.Min(wanted, SafeSpeed()), (Speed < wanted ? Push : Brakes) * time);
            distance += Speed * time;
        }

        // Looks ahead for the sharpest bend.
        float SafeSpeed()
        {
            const float Bravery = 0.5f;
            float sharpest = 0.01f;
            for (float ahead = 0f; ahead < 0.2f + 0.35f * Speed; ahead += 0.06f)
                sharpest = Mathf.Max(sharpest, Mathf.Abs(path.Evaluate(distance + ahead).bend));
            return Mathf.Sqrt(settings.grip * Physics.gravity.magnitude * Bravery / sharpest);
        }

        void LateUpdate()
        {
            visible = Mathf.MoveTowards(visible, isWanted ? 1f : 0f, Time.deltaTime / AppearTime);
            bool shown = visible > 0f && path != null && path.Length > 0f;
            copy.Show(shown);
            if (!shown) return;

            // Leaning on the average of a bit of road keeps it smooth over the edges of ramps.
            TrackSample here = path.Evaluate(distance);
            TrackSample ahead = path.Evaluate(distance + 0.1f);
            TrackSample behind = path.Evaluate(distance - 0.1f);
            Vector3 forward = (ahead.position - behind.position).normalized;
            Vector3 up = (ahead.up + here.up + behind.up).normalized;
            float float_ = AboveRoad + 0.004f * Mathf.Sin(Time.time * 5f);
            copy.MoveTo(here.position + here.right * Lane + up * float_, Quaternion.LookRotation(forward, up), Speed * Time.deltaTime);

            paint.SetFloat(Visible, visible);
            paint.SetFloat(Tear, visible < 1f ? 1f : 0.3f);
            glow.Strength = visible * (0.85f + 0.15f * Mathf.Sin(Time.time * 13f));
        }
    }
}
