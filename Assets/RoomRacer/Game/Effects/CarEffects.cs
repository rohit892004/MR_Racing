using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Smoke, dust, flames and sparks around the car. How each one looks is in its particle system, a child of this
    /// object: change it there. This only says when and where.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Car Effects")]
    public sealed class CarEffects : MonoBehaviour
    {
        const float SmokePerSecond = 45f;
        const float DustPerSecond = 26f;
        const float FlamesPerSecond = 150f;

        [SerializeField] ParticleSystem smoke;
        [SerializeField] ParticleSystem dust;
        [SerializeField] ParticleSystem flame;
        [SerializeField] ParticleSystem hits;
        [SerializeField] ParticleSystem catches;
        [SerializeField] ParticleSystem confetti;
        [SerializeField] ParticleSystem arrival;

        CarOnTrack racer;
        Car car;
        BoostTank tank;
        float smokeDue;
        float dustDue;
        float flameDue;

        void Start()
        {
            racer = FindAnyObjectByType<CarOnTrack>();
            tank = FindAnyObjectByType<BoostTank>();
            if (racer == null)
            {
                enabled = false;
                return;
            }
            car = racer.Car;
            car.Landed += OnLanded;
            car.Bumped += OnBumped;
            racer.WasPutBack += OnPutBack;
        }

        void OnDestroy()
        {
            if (racer == null) return;
            car.Landed -= OnLanded;
            car.Bumped -= OnBumped;
            racer.WasPutBack -= OnPutBack;
        }

        /// <summary>For a caught spark or a gate.</summary>
        public void Catch(Vector3 spot, int count = 12) => Burst(catches, spot, Vector3.up, count);

        /// <summary>For a win.</summary>
        public void Celebrate(Vector3 spot) => Burst(confetti, spot, Vector3.up, 90);

        /// <summary>For something that appears.</summary>
        public void Arrive(Vector3 spot) => Burst(arrival, spot, Vector3.up, 26);

        static void Burst(ParticleSystem system, Vector3 spot, Vector3 up, int count)
        {
            system.transform.SetPositionAndRotation(spot, Quaternion.FromToRotation(Vector3.forward, up));
            system.Emit(count);
        }

        void Update()
        {
            if (!car.isActiveAndEnabled || Time.deltaTime <= 0f) return;
            foreach (Wheel wheel in car.Wheels)
            {
                if (!wheel.OnGround) continue;
                if (wheel.Slip > 0.15f) Puff(smoke, ref smokeDue, SmokePerSecond * wheel.Slip, wheel);
                else if (!wheel.OnRoad && Mathf.Abs(car.Speed) > 0.4f && !wheel.isFront) Puff(dust, ref dustDue, DustPerSecond * Mathf.Abs(car.Speed), wheel);
            }
            if (tank != null && tank.IsBurning) Burn();
        }

        void Puff(ParticleSystem system, ref float due, float perSecond, Wheel wheel)
        {
            due += perSecond * Time.deltaTime;
            for (; due >= 1f; due -= 1f)
            {
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = wheel.Contact + wheel.GroundUp * 0.012f,
                    velocity = car.Velocity * 0.25f + (wheel.GroundUp * 0.12f + Random.insideUnitSphere * 0.1f),
                    applyShapeToPosition = false,
                }, 1);
            }
        }

        // Two flames, where the exhausts would be.
        void Burn()
        {
            Transform body = car.transform;
            flameDue += FlamesPerSecond * Time.deltaTime;
            for (; flameDue >= 1f; flameDue -= 1f)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                var spot = new Vector3(side * car.Size.x * 0.26f, car.Size.y * 0.32f, -car.Size.z * 0.49f);
                flame.Emit(new ParticleSystem.EmitParams
                {
                    position = body.TransformPoint(spot) + car.Velocity * (Time.deltaTime * Random.value),
                    velocity = car.Velocity * 0.75f - body.forward * Random.Range(0.35f, 0.7f) + Random.insideUnitSphere * 0.05f,
                }, 1);
            }
        }

        void OnLanded(float speed)
        {
            if (speed < 0.35f) return;
            foreach (Wheel wheel in car.Wheels)
                if (wheel.OnGround)
                    for (int i = 0; i < 4; i++)
                        dust.Emit(new ParticleSystem.EmitParams { position = wheel.Contact, velocity = Random.insideUnitSphere * 0.4f + car.Velocity * 0.3f }, 1);
        }

        void OnBumped(float speed, Vector3 spot)
        {
            if (speed > 0.4f) Burst(hits, spot, (car.transform.position - spot).normalized, Mathf.RoundToInt(6f + 6f * Mathf.Min(speed, 3f)));
        }

        void OnPutBack(bool asked)
        {
            Arrive(car.transform.position);
            Sounds.PlayAt(Sound.PutBack, car.transform.position);
        }
    }
}
