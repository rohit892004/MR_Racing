using System;

namespace RoomRacer.Online
{
    /// <summary>
    /// Turns the reports about another player's car into smooth driving. It shows the car a moment late, so there is nearly
    /// always a next report to drive to. How late depends on the network: a good one gets a tenth of a second, a bad one more.
    /// </summary>
    public sealed class CarTrail
    {
        const int Most = 40;
        const double ShortestDelay = 0.05;
        const double LongestDelay = 0.7;

        // Without news the car rolls on for this long and comes to a stop (seconds).
        const double RollsOn = 0.35;

        // The delay gets shorter again this slowly (seconds per second).
        const double Relax = 0.03;

        // The car was shown a bit beside the truth when news came late. It slides over in about this time (seconds).
        const float SlideTime = 0.12f;

        readonly CarReport[] reports = new CarReport[Most];
        int count;
        double askedAt;
        double shownAt;
        double lateness;
        double gap = 0.05;
        double heardAt;
        float beside;
        float besideWay;

        public bool IsEmpty => count == 0;

        public CarReport Last => count > 0 ? reports[count - 1] : default;

        /// <summary>How late the car is shown now (seconds).</summary>
        public double Delay { get; private set; }

        /// <summary>Seconds since the last news.</summary>
        public double Silence(double now) => count == 0 ? double.PositiveInfinity : now - heardAt;

        public void Clear()
        {
            count = 0;
            beside = besideWay = 0f;
        }

        public void Add(in CarReport report, double now)
        {
            if (count > 0)
            {
                CarReport last = reports[count - 1];
                if (report.time <= last.time) return;

                // Driving for fun is counted in laps and a race in metres. There is no way from one to the other.
                if (report.Has(CarFlags.IsFree) != last.Has(CarFlags.IsFree) || report.time - last.time > 5.0) Clear();
                else gap += (Math.Min(report.time - last.time, 0.3) - gap) * 0.1;
            }
            double late = now - report.time;
            lateness = count == 0 ? late + 0.03 : Math.Max(late, lateness - Relax * Math.Max(now - heardAt, 0.0));
            heardAt = now;
            if (count == Most)
            {
                Array.Copy(reports, 1, reports, 0, Most - 1);
                count--;
            }
            if (count == 0 || shownAt <= reports[count - 1].time)
            {
                reports[count++] = report;
                return;
            }

            // The car was already past the last news and rolled on by guess. Now the truth is known, and it slides there.
            CarReport guess = At(shownAt);
            reports[count++] = report;
            CarReport truth = At(shownAt);
            float off = guess.way - truth.way;
            if (report.Has(CarFlags.IsFree) || Math.Abs(off) > 1.5f) return;
            besideWay += off;
            beside += guess.side - truth.side;
        }

        /// <summary>Where to show the car now. False as long as nothing is known about it.</summary>
        public bool Show(double now, out CarReport car)
        {
            car = default;
            double frame = Math.Max(now - askedAt, 0.0);
            askedAt = now;
            if (count == 0) return false;
            Delay = Math.Max(ShortestDelay, Math.Min(LongestDelay, lateness + gap * 0.6));
            double wanted = now - Delay;
            double off = wanted - (shownAt + frame);
            if (Math.Abs(off) > 0.6) shownAt = wanted;
            else shownAt += frame * Math.Max(0.88, Math.Min(1.12, 1.0 + off * 2.0));
            float slide = (float)Math.Exp(-frame / SlideTime);
            besideWay *= slide;
            beside *= slide;
            car = At(shownAt);
            car.way += besideWay;
            car.side += beside;
            return true;
        }

        CarReport At(double time)
        {
            int after = 0;
            while (after < count && reports[after].time <= time) after++;
            if (after == 0) return reports[0];
            if (after < count) return Between(reports[after - 1], reports[after], time);

            CarReport car = reports[count - 1];
            double rolled = Math.Min(time - car.time, RollsOn);
            float slower = (float)(rolled - rolled * rolled / (2.0 * RollsOn));
            if (!car.Has(CarFlags.IsFree)) car.way += car.speed * slower;
            car.speed *= (float)(1.0 - rolled / RollsOn);
            car.time = time;
            return car;
        }

        static CarReport Between(in CarReport a, in CarReport b, double time)
        {
            double length = b.time - a.time;
            float t = (float)((time - a.time) / length);
            CarReport car = t < 0.5f ? a : b;
            car.time = time;
            car.way = a.Has(CarFlags.IsFree) ? Mix(a.way, b.way, t) : Curve(a.way, a.speed * (float)length, b.way, b.speed * (float)length, t);
            car.side = Mix(a.side, b.side, t);
            car.height = Mix(a.height, b.height, t);
            car.turn = MixAngle(a.turn, b.turn, t);
            car.nose = MixAngle(a.nose, b.nose, t);
            car.lean = MixAngle(a.lean, b.lean, t);
            car.speed = Mix(a.speed, b.speed, t);
            car.steer = Mix(a.steer, b.steer, t);
            return car;
        }

        static float Mix(float a, float b, float t) => a + (b - a) * t;

        static float MixAngle(float a, float b, float t) => CarReport.Wrap(a + CarReport.Wrap(b - a) * t);

        // Goes through both places with the speed the car had there. After a jump that would swing too far, so there it is a line.
        static float Curve(float a, float speedA, float b, float speedB, float t)
        {
            float way = b - a;
            if (Math.Abs(way) > 3f * Math.Max(Math.Abs(speedA), Math.Abs(speedB)) + 0.05f) return Mix(a, b, t);
            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * speedA + (3f * t2 - 2f * t3) * b + (t3 - t2) * speedB;
        }
    }
}
