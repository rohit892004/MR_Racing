using System;
using NUnit.Framework;
using RoomRacer.Online;

namespace RoomRacer.Tests
{
    /// <summary>What goes over the network about a car, and what the others see of it.</summary>
    public sealed class CarReportTests
    {
        readonly Random dice = new Random(9);

        float Dice(float most) => (float)(dice.NextDouble() * 2.0 - 1.0) * most;

        [Test]
        public void PackingLosesNearlyNothing()
        {
            for (int i = 0; i < 20000; i++)
            {
                var car = new CarReport
                {
                    time = dice.NextDouble() * 90000.0, way = (float)dice.NextDouble() * 160f - 5f, side = Dice(1f), height = Dice(1.5f),
                    turn = Dice(180f), nose = Dice(89f), lean = Dice(180f), speed = Dice(6f), steer = Dice(1f), flags = (CarFlags)dice.Next(32),
                };
                CarReport back = new PackedCar(car).Unpack();
                Assert.AreEqual(car.time, back.time, 0.0006);
                Assert.AreEqual(car.way, back.way, 0.0006);
                Assert.AreEqual(car.side, back.side, 0.0001);
                Assert.AreEqual(car.height, back.height, 0.0001);
                Assert.AreEqual(0f, CarReport.Wrap(car.turn - back.turn), 0.1);
                Assert.AreEqual(car.nose, back.nose, 0.1);
                Assert.AreEqual(0f, CarReport.Wrap(car.lean - back.lean), 0.1);
                Assert.AreEqual(car.speed, back.speed, 0.026);
                Assert.AreEqual(car.steer, back.steer, 0.005);
                Assert.AreEqual(car.flags, back.flags);
            }
        }

        [Test]
        public void ImpossibleNumbersBecomePossibleOnes()
        {
            var car = new CarReport { time = double.NaN, way = float.PositiveInfinity, side = float.NaN, height = -99f, turn = float.NaN, nose = 500f, lean = float.NegativeInfinity, speed = 1e30f, steer = float.NaN };
            CarReport back = new PackedCar(car).Unpack();
            Assert.AreEqual(-3.2f, back.height, 0.001);
            Assert.AreEqual(6.35f, back.speed, 0.001);
            Assert.IsFalse(float.IsNaN(back.side + back.turn + back.nose + back.lean + back.steer));
        }

        [Test]
        public void ItIsEighteenBytes()
        {
            var writer = new ByteWriter();
            var car = new PackedCar(new CarReport { time = 5.0, way = 7f, speed = -1f, steer = -0.5f });
            car.Write(writer);
            Assert.AreEqual(18, writer.Length);
            Assert.AreEqual(car, PackedCar.Read(new ByteReader(writer.ToArray())));
        }

        // A car on a winding way with changing speed.
        static CarReport True(double time)
        {
            double speed = 1.6 + 0.5 * Math.Sin(time * 1.3);
            double way = 1.6 * time - 0.5 / 1.3 * (Math.Cos(time * 1.3) - 1.0);
            return new CarReport { time = time, way = (float)way, speed = (float)speed, side = 0.1f * (float)Math.Sin(time * 2.0), turn = 20f * (float)Math.Sin(time * 2.0) };
        }

        [TestCase(0.02, 0.0, 0.0)]
        [TestCase(0.05, 0.02, 0.02)]
        [TestCase(0.12, 0.08, 0.05)]
        [TestCase(0.2, 0.15, 0.15)]
        public void OtherCarsDriveSmoothlyOnABadNetwork(double latency, double jitter, double lost)
        {
            var trail = new CarTrail();
            var onTheWay = new System.Collections.Generic.List<(double arrives, CarReport car)>();
            double nextSend = 0.0;
            const double Frame = 1.0 / 72.0;
            float before = 0f;
            double worstStep = 0.0, worstError = 0.0, longestDelay = 0.0;
            int frames = 0;
            for (double now = 0.0; now < 60.0; now += Frame)
            {
                while (nextSend <= now)
                {
                    if (dice.NextDouble() >= lost) onTheWay.Add((nextSend + latency + dice.NextDouble() * jitter, new PackedCar(True(nextSend)).Unpack()));
                    nextSend += 0.05;
                }
                onTheWay.Sort((a, b) => a.arrives.CompareTo(b.arrives));
                while (onTheWay.Count > 0 && onTheWay[0].arrives <= now)
                {
                    trail.Add(onTheWay[0].car, now);
                    onTheWay.RemoveAt(0);
                }
                if (!trail.Show(now, out CarReport car)) continue;
                if (++frames > 200)
                {
                    double step = car.way - before;
                    worstStep = Math.Max(worstStep, Math.Abs(step / Frame - car.speed));
                    worstError = Math.Max(worstError, Math.Abs(True(car.time).way - car.way));
                    longestDelay = Math.Max(longestDelay, trail.Delay);
                }
                before = car.way;
            }
            Assert.Less(worstError, 0.03 + lost * 1.2, "metres beside the true place at the moment that is shown");
            Assert.Less(worstStep, 0.35 + lost * 9.0, "no jumps between two frames (metres per second)");
            Assert.Less(longestDelay, latency + jitter + 0.13, "not later than it has to be");
        }

        [Test]
        public void WithoutNewsACarRollsOutAndStops()
        {
            var trail = new CarTrail();
            double now = 0.0;
            for (; now < 2.0; now += 0.05) trail.Add(True(now), now + 0.03);
            CarReport car = default;
            float last = 0f;
            for (int i = 0; i < 300; i++, now += 1.0 / 72.0)
            {
                last = car.way;
                Assert.IsTrue(trail.Show(now, out car));
            }
            Assert.AreEqual(last, car.way, 0.0001);
            Assert.AreEqual(0f, car.speed, 0.001);
            Assert.Less(car.way - True(2.0).way, 0.5f);
            Assert.Greater(trail.Silence(now), 3.5);
        }

        [Test]
        public void AllClocksShowTheSameTime()
        {
            foreach (double lag in new[] { 0.01, 0.06, 0.2 })
            {
                var clock = new RoomClock();
                const double Truth = 512.25;
                double local = 3.0;
                double worst = 0.0;
                for (int i = 0; i < 3000; i++, local += 1.0 / 72.0)
                {
                    if (i % 36 == 0)
                    {
                        double there = lag * (0.5 + dice.NextDouble());
                        double back = lag * (0.5 + dice.NextDouble());
                        clock.OnAnswer(local - there - back, local - back + Truth, local);
                    }
                    clock.Tick(1.0 / 72.0);
                    if (i > 1000) worst = Math.Max(worst, Math.Abs(clock.Now(local) - (local + Truth)));
                }
                Assert.Less(worst, 0.004 + lag * 0.35);
            }
        }
    }
}
