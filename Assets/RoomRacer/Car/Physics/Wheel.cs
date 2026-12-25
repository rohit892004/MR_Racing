using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// One wheel: a spring that feels for the ground, and a tyre that holds on to it. It pushes the car with forces,
    /// so the car can lean, slide and jump. Unity's own Wheel Colliders shake at toy size.
    /// </summary>
    [Serializable]
    public sealed class Wheel
    {
        // The ray starts this far above the wheel, so a step in the ground doesn't end up behind it (metres).
        const float LookFromAbove = 0.05f;

        // The tyre works like a row of small brushes. Pushed sideways they bend and push back, and while the wheel
        // rolls they straighten out again. Bent too far they slip. This also keeps a parked car from creeping.
        const float BrushStiffness = 2500f;
        const float BrushDamping = 45f;
        const float BrushLength = 0.04f;

        // Past the end of its travel a spring gets this much stiffer.
        const float StopStiffness = 3f;

        // A hard landing pushes no harder than this (metres per second, every second).
        const float HardestPush = 80f;

        [Tooltip("The middle of the wheel while the car stands still, seen from the car.")]
        public Vector3 centre;
        public float radius = 0.03f;
        public bool isFront;

        float squeeze;
        float sideBend;
        float rollBend;
        float rollSpeed;

        public bool OnGround { get; private set; }

        /// <summary>On the ground, and that ground is the track.</summary>
        public bool OnRoad { get; private set; }

        /// <summary>Where the tyre touches the ground.</summary>
        public Vector3 Contact { get; private set; }

        /// <summary>Straight up from the ground at that spot.</summary>
        public Vector3 GroundUp { get; private set; } = Vector3.up;

        /// <summary>How far the wheel is above its place at rest (metres). Below zero when it hangs down.</summary>
        public float Height { get; private set; }

        /// <summary>Degrees. Positive is right.</summary>
        public float SteerAngle { get; set; }

        /// <summary>How far the wheel has turned (degrees).</summary>
        public float RollAngle { get; private set; }

        /// <summary>0 while the tyre holds, 1 when it slides. Use it for smoke and sound.</summary>
        public float Slip { get; private set; }

        public void Reset()
        {
            sideBend = rollBend = rollSpeed = 0f;
            SteerAngle = 0f;
            Slip = 0f;
        }

        /// <summary>Looks for the ground under the wheel. The track counts before the room around it.</summary>
        public void FeelGround(Rigidbody body, CarSettings settings, int road, int room)
        {
            Vector3 up = body.rotation * Vector3.up;
            Vector3 from = body.position + body.rotation * centre + up * (settings.travel + LookFromAbove);
            float hanging = settings.travel + settings.Sag;
            float reach = LookFromAbove + hanging + radius;

            OnRoad = Physics.Raycast(from, -up, out RaycastHit hit, reach, road, QueryTriggerInteraction.Ignore);
            OnGround = OnRoad || Physics.Raycast(from, -up, out hit, reach, room, QueryTriggerInteraction.Ignore);
            if (!OnGround)
            {
                HangDown(settings);
                return;
            }

            squeeze = reach - hit.distance;
            Height = Mathf.Min(squeeze - settings.Sag, settings.travel);
            Contact = hit.point;
            GroundUp = hit.normal;
        }

        /// <summary>For a car in somebody's hand: the wheel touches nothing, and turns as fast as the motor wants.</summary>
        public void TurnInTheAir(CarSettings settings, float wantedSpeed, float time)
        {
            const float MotorResponse = 2.5f;
            OnRoad = OnGround = false;
            HangDown(settings);
            rollSpeed = Mathf.Lerp(rollSpeed, wantedSpeed, 1f - Mathf.Exp(-MotorResponse * time));
            Roll(time);
        }

        void HangDown(CarSettings settings)
        {
            squeeze = sideBend = rollBend = 0f;
            Height = -settings.Sag;
            Slip = 0f;
        }

        void Roll(float time) => RollAngle = Mathf.Repeat(RollAngle + rollSpeed * time / radius * Mathf.Rad2Deg, 360f);

        /// <summary>
        /// Pushes the car. Drive and brakes are how much the wheel should speed it up or slow it down, in metres per
        /// second, every second. The tyre can only pass on as much as it can hold.
        /// </summary>
        public void Push(Rigidbody body, CarSettings settings, float mass, float drive, float brakes, float grip, float time)
        {
            if (!OnGround)
            {
                Roll(time);
                return;
            }

            Vector3 velocity = body.GetPointVelocity(Contact);
            float spring = squeeze * settings.SpringForce;
            float tooFar = squeeze - settings.Sag - settings.travel;
            if (tooFar > 0f) spring += tooFar * settings.SpringForce * StopStiffness;
            float weight = Mathf.Clamp(spring - Vector3.Dot(velocity, GroundUp) * settings.DamperForce, 0f, HardestPush);

            Vector3 heading = body.rotation * Quaternion.Euler(0f, SteerAngle, 0f) * Vector3.forward;
            Vector3 ahead = Vector3.ProjectOnPlane(heading, GroundUp).normalized;
            Vector3 side = Vector3.Cross(GroundUp, ahead);
            float slideSpeed = Vector3.Dot(velocity, side);
            rollSpeed = Vector3.Dot(velocity, ahead);
            Roll(time);

            // Holding the line comes first. The engine and the brakes get the grip that is left, so the car still
            // steers at full gas.
            float canHold = weight * grip;
            sideBend /= 1f + Mathf.Abs(rollSpeed) * time / BrushLength;
            float sideways = Brush(ref sideBend, slideSpeed, canHold, time);
            float left = Mathf.Sqrt(Mathf.Max(0f, canHold * canHold - sideways * sideways));

            float along;
            if (brakes > 0f) along = Brush(ref rollBend, rollSpeed, Mathf.Min(brakes, left), time);
            else
            {
                rollBend = 0f;
                along = Mathf.Clamp(drive, -left, left);
            }

            Slip = canHold > 0f ? Mathf.InverseLerp(0.05f, 0.5f, Mathf.Abs(slideSpeed)) * Mathf.InverseLerp(0.9f, 1f, Mathf.Abs(sideways) / canHold) : 0f;
            body.AddForceAtPosition((GroundUp * weight + side * sideways + ahead * along) * mass, Contact);
        }

        // How hard the brushes push back against a movement, up to what they can hold.
        static float Brush(ref float bend, float speed, float canHold, float time)
        {
            float furthest = canHold / BrushStiffness;
            bend = Mathf.Clamp(bend + speed * time, -furthest, furthest);
            return Mathf.Clamp(-bend * BrushStiffness - speed * BrushDamping, -canHold, canHold);
        }
    }
}
