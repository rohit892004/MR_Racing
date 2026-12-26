using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Lets the player pick the car up. In the hand it is a small toy without physics. Let go, and it flies to its place
    /// on the road, grows with a small bounce and drops on its wheels. What carries the car is up to the device: Meta's
    /// Interaction SDK on the headset, the mouse in the test room. That calls Take and LetGo, and moves the car.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CarOnTrack))]
    [DefaultExecutionOrder(-60)]
    [AddComponentMenu("Room Racer/Car In Hand")]
    public sealed class CarInHand : MonoBehaviour
    {
        enum Stage { OnRoad, InHand, Flying, Growing }

        const float ShrinkTime = 0.16f;
        const float GrowTime = 0.35f;

        // How far it grows too big before it has the right size. 0 is no bounce.
        const float Bounce = 2.4f;

        // It grows this far above the road and then falls (metres).
        const float DropFrom = 0.09f;

        [Tooltip("How big the car is in the hand. 1 is as big as on the road, 0.45 makes it 19 cm long.")]
        [Range(0.2f, 1f)] [SerializeField] float sizeInHand = 0.45f;

        CarOnTrack racer;
        Stage stage;
        float progress;
        float flightTime;
        Pose from;
        Vector3 over;

        /// <summary>The game switches this off when a race starts. A car that is already in the hand stays there.</summary>
        public bool CanTake { get; set; } = true;

        /// <summary>The player drives, so the trigger of a Quest controller means go. Then only its grip button takes the car.</summary>
        public bool OnlyGrip { get; set; }

        /// <summary>The game asks the player to take the car now.</summary>
        public bool Invites { get; set; }

        /// <summary>Where the hand is that points at the car, or null. The device sets this every frame.</summary>
        public Vector3? PointedFrom { get; set; }

        /// <summary>Compared to its size on the road.</summary>
        public float SizeInHand => sizeInHand;

        public bool IsInHand => stage == Stage.InHand;

        /// <summary>Let go, and on its way to the road.</summary>
        public bool IsFlying => stage == Stage.Flying;

        /// <summary>From the moment somebody takes the car until it is back on the road.</summary>
        public bool IsBusy => stage != Stage.OnRoad;

        public Car Car => racer.Car;

        public event Action Taken;
        public event Action Released;

        /// <summary>Raised when it has flown to its place and starts to grow.</summary>
        public event Action Arrived;

        /// <summary>Raised when it has its full size and falls on the road.</summary>
        public event Action PutDown;

        void Awake() => racer = GetComponent<CarOnTrack>();

        /// <summary>From now on the hand moves the car. False when it can't be taken now.</summary>
        public bool Take()
        {
            // Going from one hand to the other is nothing new.
            if (IsInHand) return true;
            if (!Car.gameObject.activeInHierarchy || !CanTake) return false;
            Car.Hold(true);
            GoTo(Stage.InHand);
            Taken?.Invoke();
            return true;
        }

        /// <summary>The hand opens. The car flies home by itself.</summary>
        public void LetGo()
        {
            if (!IsInHand) return;
            from = new Pose(Car.transform.position, Car.transform.rotation);
            Pose home = racer.AboveHome(DropFrom);
            float far = Vector3.Distance(from.position, home.position);
            over = (from.position + home.position) * 0.5f + Vector3.up * (0.08f + 0.18f * far);
            flightTime = Mathf.Clamp(0.24f + 0.07f * far, 0.28f, 0.5f);
            GoTo(Stage.Flying);
            Released?.Invoke();
        }

        /// <summary>Puts the car where it waits before it drives, also out of somebody's hand.</summary>
        public void SendHome()
        {
            if (IsInHand) LetGo();
            else if (!IsBusy) racer.PutHome();
        }

        void Update()
        {
            if (!IsBusy) return;

            // The road is gone, or something else put the car on the road in the meantime.
            if (!Car.gameObject.activeInHierarchy || !Car.IsHeld)
            {
                Finish();
                return;
            }

            progress += Time.deltaTime;
            if (IsInHand)
            {
                float size = Car.transform.localScale.x;
                Resize(Mathf.MoveTowards(size, sizeInHand, (1f - sizeInHand) * Time.deltaTime / ShrinkTime));
            }
        }

        void LateUpdate()
        {
            if (stage == Stage.Flying) Fly(progress / flightTime);
            else if (stage == Stage.Growing) Grow(progress / GrowTime);
        }

        void Fly(float t)
        {
            // The road can still change under it.
            Pose home = racer.AboveHome(DropFrom);
            float way = Mathf.SmoothStep(0f, 1f, t);
            Vector3 up = Vector3.Lerp(from.position, over, way);
            Vector3 down = Vector3.Lerp(over, home.position, way);
            Car.transform.SetPositionAndRotation(Vector3.Lerp(up, down, way), Quaternion.Slerp(from.rotation, home.rotation, way));
            if (t < 1f) return;
            GoTo(Stage.Growing);
            Arrived?.Invoke();
        }

        void Grow(float t)
        {
            Pose home = racer.AboveHome(DropFrom);
            Car.transform.SetPositionAndRotation(home.position, home.rotation);

            // Past the end and back: that is the bounce.
            float left = Mathf.Clamp01(t) - 1f;
            Resize(Mathf.LerpUnclamped(sizeInHand, 1f, 1f + left * left * ((Bounce + 1f) * left + Bounce)));
            if (t < 1f) return;
            Finish();
            racer.PutHome(DropFrom);
            PutDown?.Invoke();
        }

        void GoTo(Stage next)
        {
            stage = next;
            progress = 0f;
        }

        void Finish()
        {
            GoTo(Stage.OnRoad);
            Resize(1f);
            Car.Hold(false);
        }

        void Resize(float size) => Car.transform.localScale = Vector3.one * size;
    }
}
