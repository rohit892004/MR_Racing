using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>With several players the road gets wider, wherever there is room for it.</summary>
    public class WideRoadTests
    {
        const float Wide = 0.8f;

        TrackSettings settings;
        TrackPath path;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<TrackSettings>();
            path = new TrackPath { WantedWidth = Wide };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        // An empty floor, or one with a sofa along one side of the road.
        sealed class Floor : ISurfaceProbe
        {
            public float sofaFromX = float.PositiveInfinity;
            public float tableEndsAtX = float.PositiveInfinity;

            public bool TryGetHeight(Vector3 spot, float above, float below, out float height)
            {
                height = 0f;
                return spot.x < tableEndsAtX && spot.y + above >= 0f && spot.y - below <= 0f;
            }

            public bool HasCeiling(Vector3 spot, float clearance) => false;
            public bool IsBlocked(Vector3 centre, float radius) => centre.x + radius > sofaFromX && centre.y < 0.6f;
        }

        static Vector3[] Oval(float length, float width) => new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, length), new Vector3(width * 0.5f, 0f, length + width * 0.4f), new Vector3(width, 0f, length),
            new Vector3(width, 0f, 0f), new Vector3(width * 0.5f, 0f, -width * 0.4f),
        };

        float HalfAt(float x, float z) => path.Evaluate(path.Nearest(new Vector3(x, 0f, z))).half;

        [Test]
        public void WithoutAWishItIsAsWideAsInTheSettings()
        {
            path.WantedWidth = 0f;
            path.Build(Oval(3f, 2.5f), true, settings, new Floor());
            foreach (TrackSample sample in path.Samples) Assert.AreEqual(settings.width * 0.5f, sample.half, 0.0001f);
        }

        [Test]
        public void OnAnEmptyFloorItIsAsWideAsWanted()
        {
            path.Build(Oval(3f, 2.5f), true, settings, new Floor());
            Assert.AreEqual(Wide * 0.5f, HalfAt(0f, 1.5f), 0.001f);
            Assert.AreEqual(Wide * 0.5f, HalfAt(2.5f, 1.5f), 0.001f);
        }

        [Test]
        public void ItStaysOffTheSofaAndOnTheTable()
        {
            path.Build(Oval(3f, 2.5f), true, settings, new Floor { sofaFromX = 2.5f + 0.31f });
            Assert.LessOrEqual(HalfAt(2.5f, 1.5f), 0.31f);
            Assert.GreaterOrEqual(HalfAt(2.5f, 1.5f), settings.width * 0.5f);
            Assert.AreEqual(Wide * 0.5f, HalfAt(0f, 1.5f), 0.001f, "the other side has room");

            path.ForgetRoom();
            path.Build(Oval(3f, 2.5f), true, settings, new Floor { tableEndsAtX = 2.5f + 0.31f });
            Assert.LessOrEqual(HalfAt(2.5f, 1.5f), 0.31f);
        }

        [Test]
        public void TwoPartsBesideEachOtherDoNotOverlap()
        {
            // More points along the long sides, so they stay straight and close to each other.
            path.Build(new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0.7f), new Vector3(0f, 0f, 1.4f), new Vector3(0f, 0f, 2.1f), new Vector3(0.35f, 0f, 2.5f),
                new Vector3(0.7f, 0f, 2.1f), new Vector3(0.7f, 0f, 1.4f), new Vector3(0.7f, 0f, 0.7f), new Vector3(0.7f, 0f, 0f), new Vector3(0.35f, 0f, -0.4f),
            }, true, settings, new Floor());
            int narrowed = 0;
            for (float z = 0.6f; z < 1.5f; z += 0.1f)
            {
                TrackSample left = path.Evaluate(path.Nearest(new Vector3(0f, 0f, z))), right = path.Evaluate(path.Nearest(new Vector3(0.7f, 0f, z)));
                float gap = right.position.x - left.position.x;
                Assert.Greater(gap, 0.6f, "these are the two sides");
                Assert.LessOrEqual(left.half + right.half, Mathf.Max(gap, settings.width) + 0.001f, $"at {z:0.0} m");
                if (left.half < Wide * 0.5f - 0.001f) narrowed++;
            }
            Assert.Greater(narrowed, 0, "they are close enough to need it");
        }

        [Test]
        public void TheInsideOfABendNeverTurnsAround()
        {
            path.Build(Oval(2f, 1.1f), true, settings, new Floor());
            for (int i = 0; i < path.Samples.Count; i++)
            {
                TrackSample sample = path.Samples[i];
                if (sample.half <= settings.width * 0.5f + 0.001f) continue;
                Assert.Less(Mathf.Abs(sample.bend) * sample.half, 1f, $"Sample {i}");
            }
        }

        [Test]
        public void ItsWidthChangesSlowly()
        {
            path.Build(Oval(3f, 1.2f), true, settings, new Floor { sofaFromX = 1.55f });
            for (int i = 0; i < path.Samples.Count; i++)
            {
                TrackSample next = path.Samples[(i + 1) % path.Samples.Count];
                Assert.LessOrEqual(Mathf.Abs(next.half - path.Samples[i].half), settings.sampleStep * 0.35f, $"Sample {i}");
            }
        }

        [Test]
        public void TheMeshIsAsWideAsTheRoad()
        {
            path.Build(Oval(3f, 2.5f), true, settings, new Floor());
            var mesh = new TrackMeshBuilder();
            mesh.Fill(path, 0.045f, 0.55f, TrackMeshBuilder.NoPreview);
            float left = 0f, right = 0f;
            foreach (Vector4 spot in mesh.road)
            {
                left = Mathf.Min(left, spot.x);
                right = Mathf.Max(right, spot.x);
            }
            Assert.AreEqual(-Wide * 0.5f, left, 0.001f);
            Assert.AreEqual(Wide * 0.5f, right, 0.001f);
            for (int i = 0; i < mesh.triangles.Count; i += 3)
            {
                Vector3 a = mesh.vertices[mesh.triangles[i]], b = mesh.vertices[mesh.triangles[i + 1]], c = mesh.vertices[mesh.triangles[i + 2]];
                Assert.Greater(Vector3.Cross(b - a, c - a).y, 0f, $"Triangle {i / 3}");
            }
        }
    }
}
