using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The car as a thing with weight: engine, brakes, steering and four wheels. It does what Controls says and knows
    /// nothing about controllers or laps.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    [AddComponentMenu("Room Racer/Car")]
    public sealed class Car : MonoBehaviour
    {
        // Something this small needs quick physics: at Unity's normal 50 steps a second it moves 4 cm in each.
        const float StepTime = 1f / 120f;

        const float Kilograms = 1.5f;

        // Slower than this counts as standing still (metres per second).
        const float Standstill = 0.12f;

        // Above 1, small movements of the stick steer extra gently.
        const float StickCurve = 1.4f;

        // How quickly the engine closes the gap to the speed you ask for.
        const float EngineResponse = 10f;

        // What the locked back wheels take away (metres per second, every second).
        const float HandbrakeDrag = 4f;

        // The track can lie a little lower than the scanned table it is on. For this long after the last touch of the
        // track, the body goes through the room, so it doesn't get stuck on that (seconds).
        const float LeaveRoadAfter = 0.2f;

        [SerializeField] CarSettings settings;
        [SerializeField] TrackSettings track;
        [SerializeField] Wheel[] wheels = new Wheel[0];

        [Tooltip("Width, height and length (metres).")]
        [SerializeField] Vector3 size = new Vector3(0.17f, 0.12f, 0.42f);

        Rigidbody body;
        float offRoadFor;
        float inAirFor;
        int roadLayers;

        /// <summary>What to do. Set this every frame.</summary>
        public CarControls Controls { get; set; }

        /// <summary>Metres per second. Below zero when it goes backwards.</summary>
        public float Speed { get; private set; }

        public int WheelsOnGround { get; private set; }

        /// <summary>At least one wheel is on the track.</summary>
        public bool IsOnRoad { get; private set; }

        public bool IsBraking { get; private set; }

        /// <summary>Somebody carries the car. It has no physics then, and no wheel touches the ground.</summary>
        public bool IsHeld { get; private set; }

        /// <summary>From the front axle to the back axle (metres).</summary>
        public float Wheelbase { get; private set; }

        /// <summary>Raised when it comes down after a jump, with the speed it fell at.</summary>
        public event Action<float> Landed;

        /// <summary>Raised when the body hits something, with how hard and where.</summary>
        public event Action<float, Vector3> Bumped;

        public Vector3 Velocity => body != null ? body.linearVelocity : Vector3.zero;

        /// <summary>For how long no wheel has touched the ground (seconds).</summary>
        public float InAirFor => inAirFor;

        public Wheel[] Wheels => wheels;
        public Vector3 Size => size;
        public CarSettings Settings => settings;

        /// <summary>Fills in the parts. The Room Racer menu does this when it makes a car.</summary>
        public void SetUp(CarSettings carSettings, TrackSettings trackSettings, Wheel[] allWheels, Vector3 carSize)
        {
            settings = carSettings;
            track = trackSettings;
            wheels = allWheels;
            size = carSize;
            body = null;
        }

        /// <summary>Switches the physics off, so that something else can move the car, or on again.</summary>
        public void Hold(bool held)
        {
            Prepare();
            if (IsHeld == held) return;
            IsHeld = held;
            if (held)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            // Smoothing would pull the car back to where the physics last had it. And Unity can only sweep a body
            // that moves by itself.
            body.interpolation = held ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            if (held) body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = held;
            if (!held) body.collisionDetectionMode = CollisionDetectionMode.Continuous;

            WheelsOnGround = 0;
            IsOnRoad = IsBraking = false;
            Speed = offRoadFor = inAirFor = 0f;
            foreach (Wheel wheel in wheels) wheel.TurnInTheAir(settings, 0f, 0f);
        }

        /// <summary>Puts the car somewhere, standing still. The position is the ground under its middle.</summary>
        public void Place(Vector3 position, Quaternion rotation)
        {
            Prepare();
            Hold(false);
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            offRoadFor = 0f;
            inAirFor = 0f;
            Speed = 0f;
            foreach (Wheel wheel in wheels) wheel.Reset();
        }

        /// <summary>Finds the ground below a spot. The track counts before the room around it.</summary>
        public bool TryFindGround(Vector3 from, float reach, out RaycastHit ground) =>
            Physics.Raycast(from, Vector3.down, out ground, reach, roadLayers, QueryTriggerInteraction.Ignore) ||
            Physics.Raycast(from, Vector3.down, out ground, reach, track.roomLayers, QueryTriggerInteraction.Ignore);

        void Awake() => Prepare();

        void OnEnable()
        {
            if (Time.fixedDeltaTime > StepTime) Time.fixedDeltaTime = StepTime;
        }

        void FixedUpdate()
        {
            if (!IsHeld) Step(Time.fixedDeltaTime);
            else PlayInTheAir(Time.fixedDeltaTime);
        }

        // In the hand the wheels still do what the player asks, like those of a real toy.
        void PlayInTheAir(float time)
        {
            Steer(time);
            float wanted = Controls.gas * settings.topSpeed - Controls.brake * settings.reverseSpeed;
            foreach (Wheel wheel in wheels) wheel.TurnInTheAir(settings, wanted, time);
        }

        /// <summary>One step of driving. Tests call this themselves.</summary>
        public void Step(float time)
        {
            Prepare();
            Speed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
            Steer(time);

            WheelsOnGround = 0;
            IsOnRoad = false;
            foreach (Wheel wheel in wheels)
            {
                wheel.FeelGround(body, settings, roadLayers, track.roomLayers);
                if (wheel.OnGround) WheelsOnGround++;
                if (wheel.OnRoad) IsOnRoad = true;
            }

            Pedals(out float drive, out float brakes);
            foreach (Wheel wheel in wheels)
            {
                bool locked = Controls.handbrake && !wheel.isFront;
                float grip = locked ? settings.grip * settings.handbrakeGrip : settings.grip;
                wheel.Push(body, settings, body.mass / wheels.Length, drive, locked ? Mathf.Max(brakes, HandbrakeDrag) : brakes, grip, time);
            }

            NoticeLanding(time);
            if (WheelsOnGround == 0) TurnLevel();
            StayOutOfRoom(time);
        }

        void Prepare()
        {
            if (body != null) return;
            body = GetComponent<Rigidbody>();
            body.mass = Kilograms;
            body.linearDamping = 0f;
            body.angularDamping = 0.5f;
            body.maxAngularVelocity = 30f;
            body.maxDepenetrationVelocity = 1f;
            body.sleepThreshold = 0f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;

            // The weight sits low, at the height of the wheels, so the car slides before it tips over.
            float radius = 0f;
            float front = 0f;
            float back = 0f;
            foreach (Wheel wheel in wheels)
            {
                radius += wheel.radius / wheels.Length;
                front = Mathf.Max(front, wheel.centre.z);
                back = Mathf.Min(back, wheel.centre.z);
            }
            Wheelbase = front - back;
            body.automaticCenterOfMass = false;
            body.centerOfMass = new Vector3(0f, radius, 0f);
            body.automaticInertiaTensor = false;
            body.inertiaTensorRotation = Quaternion.identity;
            body.inertiaTensor = new Vector3(
                size.y * size.y + size.z * size.z,
                size.x * size.x + size.z * size.z,
                size.x * size.x + size.y * size.y) * (Kilograms / 12f);

            int layer = LayerMask.NameToLayer(TrackView.LayerName);
            roadLayers = layer >= 0 ? 1 << layer : 0;
        }

        // Turns the front wheels towards what the player asks.
        void Steer(float time)
        {
            float wanted = Mathf.Sign(Controls.steer) * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(Controls.steer)), StickCurve) * FurthestSteer;
            foreach (Wheel wheel in wheels)
                if (wheel.isFront) wheel.SteerAngle = Mathf.MoveTowards(wheel.SteerAngle, wanted, settings.steerSpeed * time);
        }

        // Never further than the tyres can hold at this speed (degrees).
        float FurthestSteer
        {
            get
            {
                const float PastTheLimit = 1.15f;
                float holds = settings.grip * Physics.gravity.magnitude * PastTheLimit;
                return Mathf.Min(settings.steerAngle, Mathf.Atan(Wheelbase * holds / Mathf.Max(Speed * Speed, 0.01f)) * Mathf.Rad2Deg);
            }
        }

        /// <summary>Where the stick has to be for a steering angle in degrees. For drivers without a stick.</summary>
        public float StickFor(float angle) =>
            Mathf.Sign(angle) * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(angle) / FurthestSteer), 1f / StickCurve);

        void Pedals(out float drive, out float brakes)
        {
            bool backwards = Controls.brake > 0.05f && Controls.gas < 0.05f && Speed < Standstill;
            IsBraking = Controls.brake > 0.05f && !backwards;
            drive = brakes = 0f;

            if (IsBraking) brakes = Controls.brake * settings.brakes;
            else if (backwards) drive = Engine(-Controls.brake * settings.reverseSpeed);
            else if (Controls.boost) drive = Engine(settings.boostSpeed);
            else if (Controls.gas > 0.02f) drive = Engine(Controls.gas * settings.topSpeed);

            // Without gas the car rolls out, and then stays where it is, also on a ramp.
            else brakes = Mathf.Abs(Speed) < Standstill ? settings.brakes : settings.rollingDrag;
        }

        // The triggers set a speed, not a push. That makes it easy to go slowly.
        float Engine(float wanted)
        {
            float push = (wanted - Speed) * EngineResponse;
            return wanted >= 0f ? Mathf.Clamp(push, -settings.rollingDrag, settings.push) : Mathf.Clamp(push, -settings.push, settings.rollingDrag);
        }

        void NoticeLanding(float time)
        {
            const float ShortestJump = 0.12f;
            if (WheelsOnGround == 0)
            {
                inAirFor += time;
                return;
            }
            if (inAirFor > ShortestJump) Landed?.Invoke(Mathf.Max(0f, -body.linearVelocity.y));
            inAirFor = 0f;
        }

        void OnCollisionEnter(Collision collision) =>
            Bumped?.Invoke(collision.relativeVelocity.magnitude, collision.GetContact(0).point);

        void TurnLevel()
        {
            const float Pull = 70f;
            const float Calm = 7f;
            Vector3 tilt = Vector3.Cross(body.rotation * Vector3.up, Vector3.up);
            body.AddTorque((tilt * Pull - body.angularVelocity * Calm) * settings.levelInAir, ForceMode.Acceleration);
        }

        void StayOutOfRoom(float time)
        {
            offRoadFor = IsOnRoad ? 0f : offRoadFor + time;
            LayerMask ignored = offRoadFor < LeaveRoadAfter ? track.roomLayers : (LayerMask)0;
            if (body.excludeLayers != ignored) body.excludeLayers = ignored;
        }
    }
}
