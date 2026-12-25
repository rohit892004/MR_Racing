using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    public class TrackPathTests
    {
        static readonly Vector3[] Square =
        {
            new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 2f), new Vector3(2f, 0f, 2f), new Vector3(2f, 0f, 0f),
        };

        TrackSettings settings;
        TrackPath path;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<TrackSettings>();
            path = new TrackPath();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void OnePointMakesNoRoad()
        {
            path.Build(new[] { Vector3.zero }, false, settings, null);

            Assert.AreEqual(0, path.Samples.Count);
            Assert.AreEqual(0f, path.Length);
        }

        [Test]
        public void SamplesAreEvenlySpaced()
        {
            path.Build(Square, true, settings, null);

            for (int i = 1; i < path.Samples.Count; i++)
            {
                float gap = path.Samples[i].distance - path.Samples[i - 1].distance;
                Assert.AreEqual(settings.sampleStep, gap, settings.sampleStep * 0.1f, $"Sample {i}");
            }
        }

        [Test]
        public void RoadPassesThroughEveryPoint()
        {
            path.Build(Square, true, settings, null);

            foreach (Vector3 point in Square)
            {
                float nearest = float.MaxValue;
                foreach (TrackSample sample in path.Samples)
                    nearest = Mathf.Min(nearest, Vector3.Distance(point, sample.position));
                Assert.Less(nearest, 0.001f);
            }
        }

        [Test]
        public void RoadNeverSinksIntoTheRamp()
        {
            var room = new MadeUpRoom();
            // Only the ends are placed, so the road has to find the ramp by itself.
            path.Build(new[] { Vector3.zero, new Vector3(0f, room.boxHeight, 3f) }, false, settings, room);

            foreach (TrackSample sample in path.Samples)
                Assert.GreaterOrEqual(sample.position.y, room.HeightAt(sample.position.z) - 0.001f);
        }

        [Test]
        public void RoadDoesNotDipBeforeARampOrBulgeAfterIt()
        {
            var points = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 1f), new Vector3(0f, 0.5f, 2f), new Vector3(0f, 0.5f, 3f),
            };
            path.Build(points, false, settings, null);

            foreach (TrackSample sample in path.Samples)
            {
                Assert.GreaterOrEqual(sample.position.y, -0.001f);
                Assert.LessOrEqual(sample.position.y, 0.53f);
            }
        }

        [Test]
        public void LoopWrapsAround()
        {
            path.Build(Square, true, settings, null);

            Vector3 start = path.Evaluate(0f).position;
            Assert.Less(Vector3.Distance(start, path.Evaluate(path.Length).position), 0.001f);
            Assert.Less(Vector3.Distance(path.Evaluate(0.5f).position, path.Evaluate(path.Length + 0.5f).position), 0.001f);
        }

        [Test]
        public void GentleTrackHasNoIssues()
        {
            path.Build(Square, true, settings, null);

            Assert.AreEqual(TrackIssue.None, path.Issues);
        }

        [Test]
        public void SteepRampIsFlagged()
        {
            path.Build(new[] { Vector3.zero, new Vector3(0f, 1f, 0.5f) }, false, settings, null);

            Assert.AreEqual(TrackIssue.TooSteep, path.Issues & TrackIssue.TooSteep);
        }

        [Test]
        public void ARampToATableStartsEarlyEnough()
        {
            // From the last ball on the floor to the first one on the table it is only half a metre, for a climb of 80 cm.
            var points = new[]
            {
                new Vector3(-1.6f, 0f, -0.6f), new Vector3(-1.6f, 0f, 0.8f), new Vector3(-0.2f, 0f, 1.2f), new Vector3(0.3f, 0.8f, 1f),
                new Vector3(0.8f, 0.8f, 0.4f), new Vector3(0.4f, 0f, -0.8f), new Vector3(-0.6f, 0f, -1.2f),
            };
            path.Build(points, true, settings, null);

            Assert.AreEqual(TrackIssue.None, path.Issues);
            Assert.AreEqual(0.8f, path.AtPoint(3).y, 0.05f, "it does get up there");
            Assert.Less(path.AtPoint(1).y, 0.1f, "and it doesn't leave the floor everywhere");
        }

        [Test]
        public void SharpCornersAreRoundedOff()
        {
            var corners = new[]
            {
                new Vector3(-1.2f, 0f, -1f), new Vector3(1.2f, 0f, -1f), new Vector3(1.25f, 0f, -0.8f), new Vector3(1.2f, 0f, 0.4f), new Vector3(0.3f, 0f, 0.5f),
                new Vector3(0.2f, 0f, 1.2f), new Vector3(-1.2f, 0f, 1.2f), new Vector3(-1.3f, 0f, 1f),
            };
            path.Build(corners, true, settings, null);

            Assert.AreEqual(TrackIssue.None, path.Issues);
        }

        [Test]
        public void TightBendIsFlagged()
        {
            var hairpin = new[] { Vector3.zero, new Vector3(0f, 0f, 1f), new Vector3(0.25f, 0f, 1f), new Vector3(0.25f, 0f, 0f) };
            path.Build(hairpin, false, settings, null);

            Assert.AreEqual(TrackIssue.TurnTooTight, path.Issues & TrackIssue.TurnTooTight);
        }

        [Test]
        public void LowBridgeOverTheTrackIsFlagged()
        {
            // The last stretch crosses over the first one with only 15 cm between them.
            var points = new[]
            {
                new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, 1f), new Vector3(1.5f, 0f, 2f),
                new Vector3(2f, 0.15f, 0f), new Vector3(-1f, 0.15f, 0f),
            };
            path.Build(points, false, settings, null);

            Assert.AreEqual(TrackIssue.NotEnoughHeadroom, path.Issues & TrackIssue.NotEnoughHeadroom);
        }

        [Test]
        public void RoadThroughAWallIsFlaggedOnlyAtTheWall()
        {
            var room = new MadeUpRoom { boxHeight = 0f, wallAtZ = 1f };
            path.Build(new[] { Vector3.zero, new Vector3(0f, 0f, 2f) }, false, settings, room);

            Assert.AreEqual(TrackIssue.SomethingInTheWay, path.Evaluate(1f).issues);
            Assert.AreEqual(TrackIssue.None, path.Evaluate(0.5f).issues);
        }

        [Test]
        public void ExampleTrackIsDrivable()
        {
            path.Build(TestRoomPlan.ExampleTrack(settings.lift), true, settings, null);

            Assert.AreEqual(TrackIssue.None, path.Issues);
        }

        // One road goes straight through the middle, comes round and crosses itself there at a given height.
        void BuildCrossing(float height)
        {
            path.Build(new[]
            {
                new Vector3(-2f, 0f, 0f), new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(3f, height, 1.5f),
                new Vector3(0f, height, 2f), new Vector3(0f, height, 0f), new Vector3(0f, height, -2f),
            }, false, settings, null);
        }

        [Test]
        public void CrossingOnOneLevelBecomesOneJoint()
        {
            BuildCrossing(0.05f);

            TrackSample first = path.Evaluate(2f);
            TrackSample second = path.Evaluate(path.Length - 2f);
            Assert.AreEqual(second.position.y, first.position.y, 0.0001f);
            Assert.AreEqual(1f, first.joint, 0.01f);
            Assert.AreEqual(1f, second.joint, 0.01f);
            Assert.AreEqual(0f, path.Samples[0].joint, 0.01f);
            Assert.AreEqual(TrackIssue.None, path.Evaluate(2f).issues);
        }

        [Test]
        public void BridgeIsNotAJoint()
        {
            BuildCrossing(0.5f);

            Assert.AreEqual(0f, path.Evaluate(2f).position.y, 0.001f);
            Assert.AreEqual(0.5f, path.Evaluate(path.Length - 2f).position.y, 0.001f);
            Assert.AreEqual(0f, path.Evaluate(2f).joint, 0.01f);
        }
    }
}
