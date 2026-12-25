#if ROOMRACER_ISDK
using Oculus.Interaction;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The way from the road to the hand. The Interaction SDK asks for it when somebody takes the car from a distance.
    /// The car flies in a quick bow and turns on the way. It arrives level, and shows its front and one side.
    /// </summary>
    [AddComponentMenu("Room Racer/Fly To Hand")]
    public sealed class FlyToHand : MonoBehaviour, IMovementProvider
    {
        // From straight away from the player to where the nose points (degrees).
        const float NoseTurn = 125f;

        // How high the bow is, for each metre of the way.
        const float Bow = 0.1f;

        [Tooltip("Seconds from the road to the hand.")]
        [Range(0.05f, 1f)] [SerializeField] float seconds = 0.2f;

        [Tooltip("Where the middle of the car ends up, seen from a controller (metres).")]
        [SerializeField] Vector3 fromHand;

        [Tooltip("In a bare hand the car stands on the palm, or hangs from the fingers when the palm looks down.")]
        [SerializeField] bool isBareHand = true;

        Car car;
        Transform eyes;

        public void SetUp(Vector3 offset, bool bareHand)
        {
            fromHand = offset;
            isBareHand = bareHand;
        }

        void Awake() => car = GetComponentInParent<Car>(true);

        public IMovement CreateMovement() => new Way(this);

        Quaternion WantedTurn(Vector3 hand)
        {
            if (eyes == null && Camera.main != null) eyes = Camera.main.transform;
            if (eyes == null) return car.transform.rotation;
            Vector3 away = Vector3.ProjectOnPlane(hand - eyes.position, Vector3.up);
            if (away.sqrMagnitude < 0.0001f) away = Vector3.ProjectOnPlane(eyes.forward + eyes.up * 0.01f, Vector3.up);

            // The nose points to the middle: to the left in the right hand.
            bool isRight = Vector3.Dot(hand - eyes.position, eyes.right) > 0f;
            return Quaternion.LookRotation(away, Vector3.up) * Quaternion.Euler(0f, isRight ? -NoseTurn : NoseTurn, 0f);
        }

        Vector3 WantedOffset(Quaternion hand)
        {
            if (!isBareHand) return fromHand;
            float palmDown = Mathf.InverseLerp(-0.5f, 0.5f, (hand * Vector3.up).y);
            float height = car.Size.y * SizeInHand;
            return Quaternion.Inverse(hand) * Vector3.up * ((0.5f - palmDown) * height);
        }

        float SizeInHand
        {
            get
            {
                var racer = car.GetComponentInParent<CarInHand>();
                return racer != null ? racer.SizeInHand : 1f;
            }
        }

        sealed class Way : IMovement
        {
            readonly FlyToHand settings;
            Pose from;
            Pose to;
            Pose now;
            Quaternion turn = Quaternion.identity;
            Vector3 offset;
            float bow;
            float done = 1f;

            public Way(FlyToHand settings) => this.settings = settings;

            public Pose Pose => now;
            public bool Stopped => done >= 1f;

            public void StopAndSetPose(Pose pose)
            {
                from = now = pose;
                done = 1f;
            }

            public void MoveTo(Pose target)
            {
                // The car turns along with this pose. So this is how far the pose has to turn, next to what the hand does.
                Quaternion wanted = settings.WantedTurn(target.position);
                turn = Quaternion.Inverse(target.rotation) * wanted * Quaternion.Inverse(settings.car.transform.rotation) * from.rotation;
                offset = settings.WantedOffset(target.rotation);
                bow = Bow * Vector3.Distance(from.position, target.position);
                to = target;
                done = 0f;
            }

            public void UpdateTarget(Pose target) => to = target;

            public void Tick()
            {
                done = Mathf.Min(done + Time.deltaTime / settings.seconds, 1f);
                float way = 1f - (1f - done) * (1f - done);
                Vector3 end = to.position + to.rotation * offset;
                now.position = Vector3.Lerp(from.position, end, way) + Vector3.up * (4f * way * (1f - way) * bow);
                now.rotation = Quaternion.Slerp(from.rotation, to.rotation * turn, way);
            }
        }
    }
}
#endif
