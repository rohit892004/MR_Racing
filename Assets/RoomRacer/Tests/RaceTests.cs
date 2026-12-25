using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>The rules of a race, without a scene.</summary>
    public class RaceTests
    {
        TrackSettings settings;
        TrackPath path;
        Course course;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<TrackSettings>();
            path = new TrackPath();
            var points = new List<Vector3>();
            for (int i = 0; i < 10; i++)
            {
                float turn = 2f * Mathf.PI * i / 10f;
                points.Add(new Vector3(Mathf.Sin(turn) * 1.6f, 0f, Mathf.Cos(turn) * 1.6f));
            }
            path.Build(points, true, settings, null);
            course = new Course();
            course.LayOut(path);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        // Moves along the road in small steps, a bit to one side.
        void Drive(Race race, float from, float to, float seconds = 1f, float across = 0.1f)
        {
            const int Steps = 400;
            for (int i = 0; i <= Steps; i++)
            {
                TrackSample road = path.Evaluate(Mathf.Lerp(from, to, (float)i / Steps));
                race.Tick(seconds / Steps, road.position + road.right * across);
            }
        }

        [Test]
        public void GatesAreSpreadOverTheRoad()
        {
            Assert.GreaterOrEqual(course.Gates.Count, 3);
            Assert.AreEqual(0f, course.Gates[0].place);
            float gap = course.Length / course.Gates.Count;
            for (int i = 1; i < course.Gates.Count; i++) Assert.AreEqual(gap, course.Gates[i].place - course.Gates[i - 1].place, 0.06f);
        }

        [Test]
        public void EveryGateInOrderMakesALap()
        {
            var race = new Race(course, Goal.Laps) { Laps = 2 };
            int laps = 0;
            race.LapDone += () => laps++;
            Drive(race, -0.3f, 0.2f);
            Assert.IsTrue(race.HasStarted);
            Assert.AreEqual(0, race.GatesPassed);

            Drive(race, 0.2f, course.Length + 0.2f);
            Assert.AreEqual(1, laps);
            Assert.IsFalse(race.IsOver);

            Drive(race, course.Length + 0.2f, 2f * course.Length + 0.2f);
            Assert.AreEqual(2, laps);
            Assert.IsTrue(race.HasWon);
        }

        [Test]
        public void DrivingBackwardsOrCuttingACornerDoesNotCount()
        {
            var race = new Race(course, Goal.Laps) { Laps = 1 };
            Drive(race, -0.3f, 0.2f);
            Drive(race, 0.2f, -course.Length + 0.2f);
            Assert.AreEqual(0, race.GatesPassed);

            // Straight across the circle to just before the start line, and over it.
            race.Tick(0.1f, path.Evaluate(course.Length * 0.9f).position);
            Drive(race, course.Length * 0.9f, course.Length + 0.2f);
            Assert.AreEqual(0, race.LapsDone);
        }

        [Test]
        public void AJumpAfterPuttingBackDoesNotCount()
        {
            var race = new Race(course, Goal.Laps) { Laps = 1 };
            Drive(race, -0.3f, 0.2f);
            race.ForgetSpot();
            Drive(race, course.Gates[1].place + 0.1f, course.Gates[1].place + 0.3f);
            Assert.AreEqual(0, race.GatesPassed);
        }

        [Test]
        public void DistanceFollowsTheCar()
        {
            var race = new Race(course, Goal.Race) { Laps = 3 };
            Assert.AreEqual(-0.3f, race.DistanceDriven(course.Length - 0.3f), 0.01f);
            Drive(race, -0.3f, 0.2f);
            Assert.AreEqual(0.2f, race.DistanceDriven(0.2f), 0.05f);
            Drive(race, 0.2f, course.Length + 0.4f);
            Assert.AreEqual(course.Length + 0.4f, race.DistanceDriven(0.4f), 0.05f);
        }

        [Test]
        public void SparksAreTheGoalOfASparkRace()
        {
            var race = new Race(course, Goal.Sparks) { SparksToCatch = 2, TimeLeft = 10f };
            race.CatchSpark();
            Assert.AreEqual(0.5f, race.Done);
            race.CatchSpark();
            Assert.IsTrue(race.HasWon);
        }

        [Test]
        public void TheClockRunsOutAndGatesFillIt()
        {
            var race = new Race(course, Goal.Gates) { Laps = 5, TimeLeft = 4f, MostTime = 6f, TimePerGate = 5f };
            Drive(race, -0.3f, 0.2f, 0.5f);
            Drive(race, 0.2f, course.Gates[1].place + 0.1f, 0.5f);
            Assert.AreEqual(6f, race.TimeLeft, 0.2f);

            race.Tick(7f, path.Evaluate(course.Gates[1].place + 0.1f).position);
            Assert.IsTrue(race.IsOver);
            Assert.IsFalse(race.HasWon);
        }

        [Test]
        public void EchoWinsWhenItFinishesFirst()
        {
            var race = new Race(course, Goal.Race) { Laps = 1 };
            race.RivalFinished();
            Assert.IsTrue(race.IsOver);
            Assert.IsFalse(race.HasWon);
        }

        [Test]
        public void StepsRunInsideEachOther()
        {
            var log = new List<string>();
            var steps = new Steps();
            steps.Run(Outer(log));
            steps.Update();
            Assert.AreEqual("a b", string.Join(" ", log));
            steps.Update();
            Assert.AreEqual("a b c d", string.Join(" ", log));
            Assert.IsFalse(steps.IsRunning);
        }

        [Test]
        public void StoppedStepsStayStopped()
        {
            var log = new List<string>();
            var steps = new Steps();
            steps.Run(Outer(log));
            steps.Update();
            steps.Stop();
            steps.Update();
            Assert.AreEqual("a b", string.Join(" ", log));
        }

        static IEnumerator Outer(List<string> log)
        {
            log.Add("a");
            yield return Inner(log);
            log.Add("d");
        }

        static IEnumerator Inner(List<string> log)
        {
            log.Add("b");
            yield return null;
            log.Add("c");
        }

        [Test]
        public void EveryLineInTheStoryExists()
        {
            string[] found = UnityEditor.AssetDatabase.FindAssets("t:Story");
            if (found.Length == 0) Assert.Ignore("There is no story yet. Room Racer > Add The Game makes one.");
            foreach (string id in found)
            {
                var story = UnityEditor.AssetDatabase.LoadAssetAtPath<Story>(UnityEditor.AssetDatabase.GUIDToAssetPath(id));
                Assert.IsNotEmpty(story.chapters);
                foreach (Chapter chapter in story.chapters)
                {
                    foreach (string line in chapter.before) Assert.IsNotNull(story.Find(line), line);
                    foreach (string line in chapter.won) Assert.IsNotNull(story.Find(line), line);
                    foreach (string line in chapter.lost) Assert.IsNotNull(story.Find(line), line);
                }
                foreach (Line line in story.lines) Assert.IsNotNull(line.voice, $"{line.name} has no voice");
            }
        }
    }
}
