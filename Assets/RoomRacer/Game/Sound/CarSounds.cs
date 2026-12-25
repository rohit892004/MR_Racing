using UnityEngine;

namespace RoomRacer
{
    /// <summary>The motor, the tyres and the boost. All of it comes from where the car is in the room.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Car Sounds")]
    public sealed class CarSounds : MonoBehaviour
    {
        [SerializeField] SoundBook sounds;

        CarOnTrack racer;
        CarDriver driver;
        AudioSource motor;
        AudioSource whine;
        AudioSource roll;
        AudioSource skid;
        AudioSource jet;
        float effort;
        bool wasBoosting;
        float nextBump;

        void Start()
        {
            racer = FindAnyObjectByType<CarOnTrack>();
            if (racer == null)
            {
                enabled = false;
                return;
            }
            driver = racer.GetComponent<CarDriver>();
            motor = Sounds.AddSource(gameObject, sounds.motor);
            whine = Sounds.AddSource(gameObject, sounds.whine);
            roll = Sounds.AddSource(gameObject, sounds.roll);
            skid = Sounds.AddSource(gameObject, sounds.skid);
            jet = Sounds.AddSource(gameObject, sounds.jet);
            racer.Car.Landed += OnLanded;
            racer.Car.Bumped += OnBumped;
        }

        void OnDestroy()
        {
            if (racer == null) return;
            racer.Car.Landed -= OnLanded;
            racer.Car.Bumped -= OnBumped;
        }

        void Update()
        {
            Car car = racer.Car;
            bool there = car.gameObject.activeInHierarchy;
            if (there) transform.position = car.transform.position;

            float speed = there ? Mathf.Abs(car.Speed) / car.Settings.topSpeed : 0f;
            bool boosting = there && car.Controls.boost && car.Speed > 0.1f;

            // At a red light the player can already play with the gas.
            float gas = Mathf.Max(driver.Wish.gas, car.Controls.brake * 0.5f);
            effort = Mathf.MoveTowards(effort, boosting ? 1.3f : gas, Time.deltaTime * 5f);
            float slip = 0f;
            float onGround = 0f;
            foreach (Wheel wheel in car.Wheels)
            {
                slip = Mathf.Max(slip, wheel.Slip);
                if (wheel.OnGround) onGround += 1f / car.Wheels.Length;
            }

            float level = there ? sounds.car * Volumes.Effects : 0f;
            Set(motor, level * (0.16f + 0.2f * effort + 0.12f * Mathf.Min(speed, 1.5f)), 0.55f + 0.85f * speed + 0.3f * effort);
            Set(whine, level * 0.13f * Mathf.Clamp01(effort * 0.6f + speed * 0.5f), 0.5f + 0.75f * speed + 0.18f * effort);
            Set(roll, level * 0.3f * onGround * Mathf.Clamp01(speed), 0.7f + 0.4f * speed);
            Set(skid, level * 0.34f * slip * onGround, 0.9f + 0.18f * speed);
            Set(jet, level * (boosting ? 0.5f : 0f), 0.9f + 0.25f * speed);

            if (boosting && !wasBoosting) Sounds.PlayAt(Sound.Boost, transform.position, Random.Range(0.95f, 1.05f));
            wasBoosting = boosting;
        }

        static void Set(AudioSource source, float volume, float pitch)
        {
            float follow = 1f - Mathf.Exp(-14f * Time.deltaTime);
            source.volume = Mathf.Lerp(source.volume, volume, follow);
            source.pitch = Mathf.Lerp(source.pitch, pitch, follow);
            bool heard = source.volume > 0.003f;
            if (heard && !source.isPlaying && source.clip != null) source.Play();
            else if (!heard && volume <= 0f && source.isPlaying) source.Pause();
        }

        void OnLanded(float speed)
        {
            if (speed > 0.25f) Sounds.PlayAt(Sound.Land, transform.position, Random.Range(0.9f, 1.1f), Mathf.InverseLerp(0.1f, 2f, speed));
        }

        void OnBumped(float speed, Vector3 spot)
        {
            if (speed < 0.25f || Time.time < nextBump) return;
            nextBump = Time.time + 0.12f;
            Sounds.PlayAt(Sound.Bump, spot, Random.Range(0.85f, 1.15f), Mathf.InverseLerp(0.1f, 2f, speed));
        }
    }
}
