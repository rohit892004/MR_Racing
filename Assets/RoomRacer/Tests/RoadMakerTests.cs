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

        /// <summary>A rectangular room with boxes in it. The floor is at height 0.</summary>
        sealed class Boxes : ISurfaceProbe
        {
            public Rect walls = new Rect(-3f, -3f, 6f, 6f);
            public readonly List<(Rect place, float height)> things = new List<(Rect, float)>();

            public bool TryGetHeight(Vector3 spot, float above, float below, out float height)
            {
                height = 0f;
                var from = new Vector2(spot.x, spot.z);
                if (!walls.Contains(from)) return false;
                foreach ((Rect place, float tall) in things)
                    if (place.Contains(from) && tall <= spot.y + above) height = Mathf.Max(height, tall);
                return height >= spot.y - below;
            }

            public bool HasCeiling(Vector3 spot, float clearance) => false;

            public bool IsBlocked(Vector3 centre, float radius)
            {
                bool isInside = centre.x > walls.xMin + radius && centre.x < walls.xMax - radius && centre.z > walls.yMin + radius && centre.z < walls.yMax - radius;
                foreach ((Rect place, float tall) in things)
                {
                    var near = new Vector3(Mathf.Clamp(centre.x, place.xMin, place.xMax), Mathf.Clamp(centre.y, 0f, tall), Mathf.Clamp(centre.z, place.yMin, place.yMax));
                    if (Vector3.Distance(near, centre) < radius) return true;
                }
                return !isInside;
            }
        }

        void Check(Boxes room, Vector3 eyes, int roads, float width = 0f)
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
            var room = new Boxes();
            room.things.Add((new Rect(-3f, 1.5f, 2f, 1.5f), 0.5f));
            room.things.Add((new Rect(1.6f, -1f, 1.4f, 2.5f), 0.75f));
            room.things.Add((new Rect(-1.2f, -3f, 1f, 1f), 0.45f));
            Check(room, new Vector3(0f, 1.6f, -1f), 25);
        }

        [Test]
        public void ItFitsIntoASmallRoom() => Check(new Boxes { walls = new Rect(-1.1f, -1.1f, 2.2f, 2.2f) }, new Vector3(0.5f, 1.6f, -0.6f), 15);

        [Test]
        public void ThereIsRoomForSeveralCars() => Check(new Boxes { walls = new Rect(-4f, -4f, 8f, 8f) }, new Vector3(0f, 1.6f, -1f), 15, 0.9f);

        [Test]
        public void EveryRoadIsAnotherOne()
        {
            var maker = new RoadMaker(settings, new Boxes());
            var eyes = new Vector3(0f, 1.6f, -1f);
            Assert.Greater(Vector3.Distance(maker.Make(eyes, Vector3.forward, 1)[0], maker.Make(eyes, Vector3.forward, 2)[0]), 0.05f);
            CollectionAssert.AreEqual(maker.Make(eyes, Vector3.forward, 7), maker.Make(eyes, Vector3.forward, 7));
        }

        [Test]
        public void ThePlayerDoesNotStandOnIt()
        {
            var eyes = new Vector3(0f, 1.6f, -1f);
            int underFeet = 0;
            for (int number = 1; number <= 20; number++)
            {
                var path = new TrackPath();
                path.Build(new RoadMaker(settings, new Boxes()).Make(eyes, Vector3.forward, number), true, settings, null);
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
