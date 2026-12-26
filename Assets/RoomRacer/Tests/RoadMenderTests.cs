using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>A road that somebody drew through a table or with two balls on the same spot. The mender has to get it right.</summary>
    public sealed class RoadMenderTests
    {
        TrackSettings settings;

        [SetUp]
        public void SetUp() => settings = ScriptableObject.CreateInstance<TrackSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        static Vector3 Ball(float x, float z) => new Vector3(x, 0.015f, z);

        TrackPath Road(BoxRoom room, IReadOnlyList<Vector3> points)
        {
            var path = new TrackPath();
            path.Build(points, true, settings, room);
            return path;
        }

        List<Vector3> Mend(BoxRoom room, List<Vector3> points, out RoadMender mender)
        {
            mender = new RoadMender(settings, room);
            mender.Begin(points);
            while (mender.Step())
            {
            }
            return mender.Points.ToList();
        }

        // The user's road of 26 December: three balls, and the last one was dragged onto the first.
        [Test]
        public void ItGoesAroundATable()
        {
            var room = new BoxRoom { walls = new Rect(-4.5f, -2.1f, 7.9f, 5.4f) };
            room.things.Add((new Rect(1.27f, 0.11f, 1.21f, 1.15f), 0.77f));
            room.things.Add((new Rect(-1.93f, -1.69f, 1.15f, 0.96f), 0.78f));
            room.things.Add((new Rect(-0.28f, 1.38f, 0.35f, 0.35f), 0.3f));
            var drawn = new List<Vector3> { Ball(1.59f, 2.22f), Ball(0.66f, -0.97f), Ball(-1.64f, 0.73f), Ball(1.57f, 2.17f) };
            Assert.AreNotEqual(TrackIssue.None, Road(room, drawn).Issues);

            List<Vector3> mended = Mend(room, drawn, out RoadMender mender);
            Assert.IsTrue(mender.HasChanged);
            Assert.AreEqual(TrackIssue.None, Road(room, mended).Issues);
            Assert.AreEqual(drawn[0], mended[0], "the start stays where the player put it");
        }

        // The user's second road of 26 December: the pointer brushed the foot of an office chair, and a ball landed on it. There the seat
        // is in the way, and the only way around is down on the floor.
        [Test]
        public void ABallOnTheFootOfAChairComesDownAgain()
        {
            var room = new BoxRoom { walls = new Rect(-6.36f, -3.12f, 7.92f, 5.41f) };
            room.things.Add((new Rect(-4.95f, -1.93f, 0.79f, 1.39f), 0.73f));
            room.things.Add((new Rect(-3.92f, -0.63f, 0.7f, 0.7f), 0.145f));
            room.things.Add((new Rect(-3.75f, -0.46f, 0.36f, 0.36f), 0.9f));
            var drawn = new List<Vector3>
            {
                Ball(-0.29f, -1.19f), Ball(-0.81f, -1.38f), Ball(-1.32f, -1.6f), Ball(-1.86f, -1.71f), Ball(-2.28f, -1.34f), Ball(-2.7f, -0.94f), Ball(-3.25f, -1.13f), Ball(-3.73f, -0.83f),
                new Vector3(-3.27f, 0.16f, -0.28f), Ball(-2.76f, -0.04f), Ball(-2.2f, -0.12f), Ball(-1.68f, -0.32f), Ball(-1.21f, -0.6f), Ball(-0.67f, -0.71f), Ball(-0.13f, -0.54f),
            };
            Assert.AreNotEqual(TrackIssue.None, Road(room, drawn).Issues);

            List<Vector3> mended = Mend(room, drawn, out _);
            Assert.AreEqual(TrackIssue.None, Road(room, mended).Issues);
            Assert.Less(mended.Max(ball => ball.y), 0.1f);
        }

        [Test]
        public void TwoBallsOnTheSameSpotAreOne()
        {
            var room = new BoxRoom();
            var drawn = new List<Vector3> { Ball(1.5f, 1.5f), Ball(1.5f, -1.5f), Ball(-1.5f, -1.5f), Ball(-1.5f, 1.5f), Ball(1.45f, 1.5f) };
            List<Vector3> mended = Mend(room, drawn, out _);
            Assert.AreEqual(4, mended.Count);
            Assert.AreEqual(TrackIssue.None, Road(room, mended).Issues);
        }

        [Test]
        public void AGoodRoadStaysAsItIs()
        {
            var room = new BoxRoom();
            var drawn = new List<Vector3> { Ball(1.5f, 1.5f), Ball(1.5f, -1.5f), Ball(-1.5f, -1.5f), Ball(-1.5f, 1.5f) };
            List<Vector3> mended = Mend(room, drawn, out RoadMender mender);
            Assert.IsFalse(mender.HasChanged);
            CollectionAssert.AreEqual(drawn, mended);
            Assert.LessOrEqual(mender.Tries, 1);
        }

        // Where there is no way around, it gives up after a while and doesn't make it worse.
        [Test]
        public void ItGivesUpBehindAWall()
        {
            var room = new BoxRoom { walls = new Rect(-2f, -2f, 4f, 4f) };
            room.things.Add((new Rect(-0.1f, -2f, 0.2f, 4f), 1.5f));
            var drawn = new List<Vector3> { Ball(1.3f, 1.3f), Ball(1.3f, -1.3f), Ball(-1.3f, -1.3f), Ball(-1.3f, 1.3f) };
            float Red(TrackPath path) => path.Samples.Count(one => one.issues != TrackIssue.None) * path.Length / path.Samples.Count;
            float before = Red(Road(room, drawn));
            List<Vector3> mended = Mend(room, drawn, out RoadMender mender);
            Assert.LessOrEqual(Red(Road(room, mended)), before + 0.01f);
            Assert.Less(mender.Tries, 1000);
        }
    }
}
