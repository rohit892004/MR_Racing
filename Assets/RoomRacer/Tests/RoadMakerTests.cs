using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>The game lays a road by itself. It has to fit into every room, and a car has to get around it.</summary>
    public sealed class RoadMakerTests
    {
        TrackSettings settings;

        [SetUp]
        public void SetUp() => settings = ScriptableObject.CreateInstance<TrackSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        void Check(BoxRoom room, Vector3 eyes, int roads, float width = 0f)
        {
            var maker = new RoadMaker(settings, room);
            for (int number = 1; number <= roads; number++)
            {
                List<Vector3> points = maker.Make(eyes, Vector3.forward, number, width);
                var path = new TrackPath { WantedWidth = width };
                path.Build(points, true, settings, room);
                Assert.IsTrue(path.IsClosed);
                Assert.AreEqual(TrackIssue.None, path.Issues, $"road {number}");
                Assert.Greater(path.Length, 2.7f, $"road {number}");
            }
        }

        [Test]
        public void ItFitsIntoARoomWithFurniture()
        {
            var room = new BoxRoom();
            room.things.Add((new Rect(-3f, 1.5f, 2f, 1.5f), 0.5f));
            room.things.Add((new Rect(1.6f, -1f, 1.4f, 2.5f), 0.75f));
            room.things.Add((new Rect(-1.2f, -3f, 1f, 1f), 0.45f));
            Check(room, new Vector3(0f, 1.6f, -1f), 25);
        }

        [Test]
        public void ItFitsIntoASmallRoom() => Check(new BoxRoom { walls = new Rect(-1.1f, -1.1f, 2.2f, 2.2f) }, new Vector3(0.5f, 1.6f, -0.6f), 15);

        [Test]
        public void ThereIsRoomForSeveralCars() => Check(new BoxRoom { walls = new Rect(-4f, -4f, 8f, 8f) }, new Vector3(0f, 1.6f, -1f), 15, 0.9f);

        [Test]
        public void EveryRoadIsAnotherOne()
        {
            var maker = new RoadMaker(settings, new BoxRoom());
            var eyes = new Vector3(0f, 1.6f, -1f);
            Assert.Greater(Vector3.Distance(maker.Make(eyes, Vector3.forward, 1)[0], maker.Make(eyes, Vector3.forward, 2)[0]), 0.05f);
            CollectionAssert.AreEqual(maker.Make(eyes, Vector3.forward, 7), maker.Make(eyes, Vector3.forward, 7));
        }

        [Test]
        public void TheCarWaitsOnALevelPiece()
        {
            for (int number = 1; number <= 25; number++)
            {
                var path = new TrackPath();
                path.Build(new RoadMaker(settings, new BoxRoom()).Make(new Vector3(0f, 1.6f, -1f), Vector3.forward, number), true, settings, null);
                for (float behind = 0f; behind <= 0.4f; behind += 0.1f)
                    Assert.Less(Vector3.Angle(path.Evaluate(path.Length - behind).up, Vector3.up), 4f, $"road {number}");
            }
        }

        [Test]
        public void ThePlayerDoesNotStandOnIt()
        {
            var eyes = new Vector3(0f, 1.6f, -1f);
            int underFeet = 0;
            for (int number = 1; number <= 20; number++)
            {
                var path = new TrackPath();
                path.Build(new RoadMaker(settings, new BoxRoom()).Make(eyes, Vector3.forward, number), true, settings, null);
                foreach (TrackSample sample in path.Samples)
                    if (Vector2.Distance(new Vector2(sample.position.x, sample.position.z), new Vector2(eyes.x, eyes.z)) < 0.4f)
                    {
                        underFeet++;
                        break;
                    }
            }
            Assert.LessOrEqual(underFeet, 1);
        }
    }
}
