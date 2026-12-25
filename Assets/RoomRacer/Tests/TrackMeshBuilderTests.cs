using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    public class TrackMeshBuilderTests
    {
        const float Width = 0.45f;
        const float EdgeWidth = 0.045f;
        const float ArrowSpacing = 0.55f;

        TrackSettings settings;
        TrackPath path;
        TrackMeshBuilder mesh;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<TrackSettings>();
            path = new TrackPath();
            mesh = new TrackMeshBuilder();

            var triangle = new[] { new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 4f), new Vector3(4f, 0f, 2f) };
            path.Build(triangle, true, settings, null);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void EveryTriangleFacesUp()
        {
            mesh.Fill(path, EdgeWidth, ArrowSpacing, TrackMeshBuilder.NoPreview);

            for (int i = 0; i < mesh.triangles.Count; i += 3)
            {
                Vector3 a = mesh.vertices[mesh.triangles[i]];
                Vector3 b = mesh.vertices[mesh.triangles[i + 1]];
                Vector3 c = mesh.vertices[mesh.triangles[i + 2]];
                Assert.Greater(Vector3.Cross(b - a, c - a).y, 0f, $"Triangle {i / 3}");
            }
        }

        [Test]
        public void LoopHasNoGapAndNoHalfArrow()
        {
            mesh.Fill(path, EdgeWidth, ArrowSpacing, TrackMeshBuilder.NoPreview);

            // The road strip comes first: a row of two vertices for each sample, and the first row once more.
            int last = path.Samples.Count * 2;
            Assert.Less(Vector3.Distance(mesh.vertices[0], mesh.vertices[last]), 0.0011f);
            Assert.Less(Vector3.Distance(mesh.vertices[1], mesh.vertices[last + 1]), 0.0011f);

            float arrows = mesh.road[last].y / mesh.road[last].w / ArrowSpacing;
            Assert.AreEqual(Mathf.Round(arrows), arrows, 0.001f);
        }

        [Test]
        public void OnlyTheNewPartIsPreview()
        {
            mesh.Fill(path, EdgeWidth, ArrowSpacing, 1);

            Assert.AreEqual(0, mesh.states[0].g);
            Assert.AreEqual(255, mesh.states[path.Samples.Count].g);
        }

        [Test]
        public void EdgesLieUnderTheRoad()
        {
            mesh.Fill(path, EdgeWidth, ArrowSpacing, TrackMeshBuilder.NoPreview);

            float lowestRoad = float.MaxValue;
            float highestEdge = float.MinValue;
            for (int i = 0; i < mesh.vertices.Count; i++)
            {
                if (mesh.road[i].z > 0.5f) highestEdge = Mathf.Max(highestEdge, mesh.vertices[i].y);
                else lowestRoad = Mathf.Min(lowestRoad, mesh.vertices[i].y);
            }
            Assert.Less(highestEdge, lowestRoad - 0.001f);
        }

        [Test]
        public void SolidRoadHasNoSteps()
        {
            mesh.Fill(path, 0f, 0f, TrackMeshBuilder.NoPreview);

            Assert.AreEqual((path.Samples.Count + 1) * 2, mesh.vertices.Count);
        }
    }
}
