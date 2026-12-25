using UnityEngine;

namespace RoomRacer
{
    /// <summary>What Mira says while somebody holds her car. She notices heights, somersaults and shaking.</summary>
    public sealed class HeldRemarks
    {
        const float UpsideDownFor = 0.7f;
        const float NearFace = 0.3f;
        const float NearFaceFor = 0.8f;

        // Shaking is speed that keeps changing. This much of it in a short time is too much (metres per second).
        const float TooMuchShaking = 7f;
        const float ShakingFades = 1.6f;

        // The flight into the hand is not shaking (seconds).
        const float SettleTime = 0.45f;

        // She doesn't say the same thing again within this time (seconds).
        const float SayAgainAfter = 14f;

        readonly Radio radio;
        readonly float[] sayAfter = new float[3];
        Vector3 spotBefore;
        Vector3 speedBefore;
        float upsideDown;
        float nearFace;
        float shaking;
        float settling;
        bool saidHello;

        public HeldRemarks(Radio radio) => this.radio = radio;

        /// <summary>Somebody took the car.</summary>
        public void Begin(Transform car)
        {
            spotBefore = car.position;
            upsideDown = nearFace = shaking = 0f;
            settling = SettleTime;
            if (saidHello) return;
            saidHello = true;
            Say("hold2");
        }

        /// <summary>Call this every frame while the car is in the hand.</summary>
        public void Watch(Transform car, Vector3 eyes, float time)
        {
            if (time <= 0f) return;
            Vector3 speed = (car.position - spotBefore) / time;
            shaking = Mathf.MoveTowards(shaking, 0f, TooMuchShaking * ShakingFades * time) + (speed - speedBefore).magnitude;
            spotBefore = car.position;
            speedBefore = speed;
            settling -= time;
            if (settling > 0f)
            {
                shaking = 0f;
                return;
            }
            upsideDown = car.up.y < -0.45f ? upsideDown + time : 0f;
            nearFace = Vector3.Distance(car.position, eyes) < NearFace ? nearFace + time : 0f;

            if (shaking > TooMuchShaking) Remark(0, "hold4");
            else if (upsideDown > UpsideDownFor) Remark(1, "hold3");
            else if (nearFace > NearFaceFor) Remark(2, "hold5");
        }

        void Remark(int which, string line)
        {
            if (Time.time < sayAfter[which] || radio.Current != null) return;
            sayAfter[which] = Time.time + SayAgainAfter;
            shaking = 0f;
            Say(line);
        }

        void Say(string line)
        {
            if (radio.Current == null) radio.Remark(line, true);
        }
    }
}
