using System;

namespace RoomRacer.Online
{
    /// <summary>
    /// The server's eye on one car. Every headset drives its own car, so steering feels direct on any connection. How far
    /// the car has really come is decided here: nobody gets ahead faster than the car can drive.
    /// </summary>
    public sealed class Referee
    {
        // Reports come in early and late, and a car that was put back moves a little (metres).
        const float Slack = 0.7f;

        // Downhill a car is faster than its motor.
        const float Downhill = 1.25f;

        // The tank in the headset and this one are never exactly the same (seconds of boost).
        const float FuelSlack = 0.5f;

        readonly CarLimits limits;
        double lastAt;
        float spare;
        float fuel;

        public Referee(CarLimits limits) => this.limits = limits;

        /// <summary>The metres that count.</summary>
        public float Way { get; private set; }

        /// <summary>Reports in a row that can't be true.</summary>
        public int Doubts { get; private set; }

        float Speed => limits.topSpeed * Downhill;

        float FullTank => limits.boostLasts + FuelSlack;

        public void Begin(float way, double now, float tank = 0.5f)
        {
            Way = way;
            lastAt = now;
            spare = Slack;
            fuel = Math.Min(tank * limits.boostLasts + FuelSlack, FullTank);
            Doubts = 0;
        }

        public void AddSpark() => fuel = Math.Min(fuel + limits.sparkFills * limits.boostLasts, FullTank);

        /// <summary>Takes over the new place if the car can have come that far since the last report.</summary>
        public bool Accept(float way, double now)
        {
            float time = (float)Math.Max(now - lastAt, 0.0);
            float tank = Math.Min(fuel + time * limits.boostLasts / Math.Max(limits.boostFillsIn, 0.1f), FullTank);
            float allowed = spare + Speed * time;
            float driven = way - Way;
            float missing = driven - allowed;
            if (missing > 0f)
            {
                // Faster than the motor alone: that needs boost, and only as long as the tank lasts.
                float seconds = missing / Math.Max(limits.boostSpeed * Downhill - Speed, 0.01f);
                if (seconds > Math.Min(tank, time + Slack / limits.boostSpeed))
                {
                    Doubts++;
                    return false;
                }
                tank -= seconds;
            }
            fuel = tank;
            spare = Math.Min(Slack, Math.Max(allowed - Math.Max(driven, 0f), 0f));
            lastAt = now;
            Way = way;
            Doubts = 0;
            return true;
        }

        public void Save(ByteWriter to)
        {
            to.Float(Way);
            to.Float(fuel);
        }

        public void Load(ByteReader from, double now)
        {
            Begin(from.Float(), now);
            fuel = Math.Max(0f, Math.Min(from.Float(), FullTank));
        }
    }
}
