using System.Collections.Generic;
using NUnit.Framework;
using RoomRacer.Online;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>The same race on roads of different lengths, and cars that look the same on all of them.</summary>
    public class RoadRunTests
    {
        TrackSettings settings;
        TrackPath path;
        Course course;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<TrackSettings>();
            path = new TrackPath();
            course = new Course();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        sealed class Floor : ISurfaceProbe
        {
            public bool TryGetHeight(Vector3 spot, float above, float below, out float height)
            {
                height = 0f;
                return true;
            }

            public bool HasCeiling(Vector3 spot, float clearance) => false;
            public bool IsBlocked(Vector3 centre, float radius) => false;
        }

        void MakeRoad(float radius)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < 10; i++)
            {
                float turn = i * 0.1f * 2f * Mathf.PI;
                points.Add(new Vector3(Mathf.Sin(turn) * radius, 0f, Mathf.Cos(turn) * radius));
            }
            path.Build(points, true, settings, new Floor());
            course.LayOut(path);
        }

        // Drives in small steps, a little beside the middle of the road.
        static void Drive(RoadRun run, TrackPath path, float from, float to, float side = 0.1f)
        {
            float step = to > from ? 0.03f : -0.03f;
            for (float way = from; step > 0f ? way < to : way > to; way += step)
            {
                TrackSample road = path.Evaluate(run.PlaceOf(way));
                run.Tick(road.distance, road.position + road.right * side);
            }
        }

        [Test]
        public void EverybodyFinishesAtTheBigArchAfterTheSameMetres()
        {
            foreach (float radius in new[] { 0.7f, 1.1f, 1.77f, 2.6f })
                foreach (float metres in new[] { 20f, 40f, 60f })
                {
                    MakeRoad(radius);
                    var run = new RoadRun(course, metres);
                    Drive(run, path, -0.3f, metres - 0.1f);
                    Assert.IsFalse(run.HasFinished, $"{metres} m on a road of {path.Length} m");
                    Assert.AreEqual(metres - 0.1f, run.Way, 0.05f);
                    Drive(run, path, metres - 0.1f, metres + 0.1f);
                    Assert.IsTrue(run.HasFinished, $"{metres} m on a road of {path.Length} m");
                    Assert.GreaterOrEqual(run.Way, metres);
                    Assert.AreEqual(0f, Mathf.DeltaAngle(0f, run.PlaceOf(metres) / path.Length * 360f), 0.2f, "at the start of the road");
                }
        }

        [Test]
        public void TheCarsWaitWhereTheRoadIsLevelAndStraight()
        {
            // Two straights. In the middle of the first one there is a hill.
            var points = new List<Vector3>();
            void Add(float x, float y, float z) => points.Add(new Vector3(x, y, z));
            Add(-1.4f, 0f, 1f); Add(-0.5f, 0f, 1f); Add(0f, 0.3f, 1f); Add(0.5f, 0f, 1f); Add(1.4f, 0f, 1f); Add(2.1f, 0f, 0f);
            Add(1.4f, 0f, -1f); Add(0.5f, 0f, -1f); Add(-0.5f, 0f, -1f); Add(-1.4f, 0f, -1f); Add(-2.1f, 0f, 0f);
            path.Build(points, true, settings, new Floor());
            foreach (float metres in new[] { 20f, 40f, 60f })
                foreach (int cars in new[] { 1, 3, 8 })
                {
                    float start = path.BestStart(StartGrid.Behind(cars - 1) + 0.15f);
                    course.LayOut(path, start + metres);
                    var run = new RoadRun(course, metres);
                    Assert.AreEqual(0f, Mathf.DeltaAngle(start / path.Length * 360f, run.Start / path.Length * 360f), 0.2f);
                    for (int i = 0; i < cars; i++)
                    {
                        TrackSample road = path.Evaluate(run.PlaceOf(-StartGrid.Behind(i)));
                        Assert.Less(Vector3.Angle(road.up, Vector3.up), 3f, $"{metres} m, car {i + 1} of {cars} at {road.position}");
                        Assert.Less(Mathf.Abs(road.bend), 0.6f, $"{metres} m, car {i + 1} of {cars} at {road.position}");
                    }

                    // The arches move with it, and the finish is still at the big one.
                    Drive(run, path, -0.3f, metres - 0.1f);
                    Assert.IsFalse(run.HasFinished);
                    Drive(run, path, metres - 0.1f, metres + 0.1f);
                    Assert.IsTrue(run.HasFinished);
                }
        }

        [Test]
        public void InFrontOfTheStartLineTheWayIsBelowZero()
        {
            MakeRoad(1.3f);
            var run = new RoadRun(course, 40f);
            Drive(run, path, -0.8f, -0.28f);
            Assert.AreEqual(-0.3f, run.Way, 0.05f);
        }

        [Test]
        public void AShortCutDoesNotCount()
        {
            MakeRoad(1.5f);
            var run = new RoadRun(course, 40f);
            Drive(run, path, -0.3f, 1f);
            float before = run.Way;

            // Right across to the other side of the road.
            float half = path.Length * 0.5f;
            Drive(run, path, half, half + 1.2f);
            Assert.Less(run.Way, before + path.Length / course.Gates.Count + 0.31f);
            Assert.IsFalse(run.HasFinished);
        }

        [Test]
        public void DrivingBackDoesNotWinAnything()
        {
            MakeRoad(1.5f);
            var run = new RoadRun(course, 40f);
            Drive(run, path, -0.3f, 6f);
            Drive(run, path, 6f, 1f);
            Assert.LessOrEqual(run.Way, 6.05f);
            Drive(run, path, 1f, 9f);
            Assert.AreEqual(9f, run.Way, 0.1f);
        }

        [Test]
        public void TheServerCanPutTheCarBack()
        {
            MakeRoad(1.2f);
            var run = new RoadRun(course, 40f);
            Drive(run, path, -0.3f, 14f);
            run.SetWay(11.5f);
            Assert.AreEqual(11.5f, run.Way, 0.001f);
            Drive(run, path, 11.5f, 40.2f);
            Assert.IsTrue(run.HasFinished);
        }

        [Test]
        public void ACarLooksTheSameAfterTheTripOverTheNetwork()
        {
            MakeRoad(1.5f);
            for (float place = 0f; place < path.Length; place += 0.37f)
            {
                TrackSample road = path.Evaluate(place);
                Quaternion rotation = Quaternion.LookRotation(road.forward, road.up) * Quaternion.Euler(12f, -35f, 6f);
                Vector3 position = road.position + road.right * 0.13f + road.up * 0.05f;
                CarReport car = new PackedCar(OnRoad.Describe(position, rotation, road)).Unpack();
                Pose shown = OnRoad.PoseOf(car, road);
                Assert.Less(Vector3.Distance(position, shown.position), 0.001f);
                Assert.Less(Quaternion.Angle(rotation, shown.rotation), 0.5f);
            }
        }

        [Test]
        public void TheCarsStandSideBySideOnTheRoad()
        {
            for (int cars = 1; cars <= Room.MostPlayers; cars++)
            {
                float half = Mathf.Max(StartGrid.WidthFor(cars), 0.45f) * 0.5f;
                var places = new List<Vector2>();
                for (int i = 0; i < cars; i++)
                {
                    var place = new Vector2(StartGrid.Behind(i), StartGrid.Aside(i, cars, half));
                    Assert.LessOrEqual(Mathf.Abs(place.y), half - 0.11f, "on the road, and not on its edge");
                    foreach (Vector2 other in places) Assert.IsTrue(Mathf.Abs(place.y - other.y) > 0.17f || Mathf.Abs(place.x - other.x) > 0.44f, $"{cars} cars, {place} and {other}");
                    places.Add(place);
                }
            }
        }
    }
}
