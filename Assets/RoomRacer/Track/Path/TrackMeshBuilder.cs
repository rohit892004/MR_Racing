using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Makes one flat mesh from a path: a strip for the road and a thin strip for each edge. The shader draws the
    /// arrows on it, so a whole track is a single mesh with a single material.
    /// </summary>
    /// <remarks>
    /// Where the track meets another part of itself, both should look like one road. Three things do that:
    /// the edges lie a hair lower than the road, so any road covers the edges of the other part;
    /// the road rises a hair from start to end, so one of two roads is always on top;
    /// and the highest strips are drawn first, so nothing is drawn twice over the same spot.
    /// </remarks>
    public sealed class TrackMeshBuilder
    {
        /// <summary>Pass this to Fill when no part of the track is a preview.</summary>
        public const int NoPreview = int.MaxValue;

        // Heights nobody can see (metres). A preview goes below a finished road and its edges.
        const float RiseInTotal = 0.001f;
        const float EdgeDrop = 0.003f;
        const float PreviewDrop = 0.005f;

        // How far an edge reaches under the road, so no gap shows between them (metres).
        const float Tuck = 0.01f;

        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();

        /// <summary>
        /// For the shader: metres across the track, metres along it (times w), 1 on an edge or 0 on the road, and w.
        /// In a bend the inside edge is shorter than the outside one. w is that difference; without it, arrows get
        /// ragged there.
        /// </summary>
        public readonly List<Vector4> road = new List<Vector4>();

        /// <summary>For the shader: red = not drivable, green = preview, blue = joint, without arrows.</summary>
        public readonly List<Color32> states = new List<Color32>();

        public readonly List<int> triangles = new List<int>();

        /// <summary>On a loop the pattern is stretched a touch, so a whole number of arrows fits and the start line has no jump.</summary>
        public static float Stretch(TrackPath path, float arrowSpacing) => path.IsClosed && arrowSpacing > 0f && path.Length > 0f
            ? Mathf.Max(1f, Mathf.Round(path.Length / arrowSpacing)) * arrowSpacing / path.Length : 1f;

        /// <summary>Pass 0 as the edge width for a road without edges.</summary>
        public void Fill(TrackPath path, float edgeWidth, float arrowSpacing, int previewFromSegment)
        {
            vertices.Clear();
            normals.Clear();
            road.Clear();
            states.Clear();
            triangles.Clear();
            if (path.Samples.Count < 2) return;

            float stretch = Stretch(path, arrowSpacing);
            AddStrip(path, Side.Left(edgeWidth), Side.Right(edgeWidth), false, stretch, previewFromSegment);
            if (edgeWidth > 0f)
            {
                AddStrip(path, Side.Left(0f), Side.Left(edgeWidth + Tuck), true, stretch, previewFromSegment);
                AddStrip(path, Side.Right(edgeWidth + Tuck), Side.Right(0f), true, stretch, previewFromSegment);
            }

            AddTriangles(path, false, previewFromSegment);
            if (previewFromSegment != NoPreview) AddTriangles(path, true, previewFromSegment);
        }

        public void CopyTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, road);
            mesh.SetColors(states);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        // A closed track gets its first row once more at the end.
        static int RowCount(TrackPath path) => path.Samples.Count + (path.IsClosed ? 1 : 0);

        // A line along the road that stays this far inside one of its borders. The road isn't equally wide everywhere.
        readonly struct Side
        {
            readonly float sign;
            readonly float inside;

            Side(float sign, float inside)
            {
                this.sign = sign;
                this.inside = inside;
            }

            public static Side Left(float inside) => new Side(-1f, inside);
            public static Side Right(float inside) => new Side(1f, inside);

            public float Across(in TrackSample sample) => sign * Mathf.Max(sample.half - inside, 0f);
        }

        void AddStrip(TrackPath path, Side left, Side right, bool isEdge, float stretch, int previewFromSegment)
        {
            IReadOnlyList<TrackSample> samples = path.Samples;
            for (int row = 0; row < RowCount(path); row++)
            {
                bool isEnd = row == samples.Count;
                TrackSample sample = samples[isEnd ? 0 : row];
                bool isPreview = samples[isEnd ? row - 1 : row].segment >= previewFromSegment;
                float distance = isEnd ? path.Length : sample.distance;

                float raise = RiseInTotal * distance / path.Length;
                if (isEdge) raise -= EdgeDrop;
                if (isPreview) raise -= PreviewDrop;

                var state = new Color32(0, 0, 0, 255);
                if (sample.issues != TrackIssue.None) state.r = 255;
                if (isPreview) state.g = 255;
                state.b = (byte)Mathf.RoundToInt(255f * sample.joint);

                AddVertex(sample, left.Across(sample), distance * stretch, raise, isEdge, state);
                AddVertex(sample, right.Across(sample), distance * stretch, raise, isEdge, state);
            }
        }

        void AddVertex(TrackSample sample, float across, float along, float raise, bool isEdge, Color32 state)
        {
            float edgeLength = Mathf.Max(0.1f, 1f - sample.bend * across);
            vertices.Add(sample.position + sample.right * across + Vector3.up * raise);
            normals.Add(sample.up);
            road.Add(new Vector4(across, along * edgeLength, isEdge ? 1f : 0f, edgeLength));
            states.Add(state);
        }

        // Highest first: the road before the edges, and in each strip the end before the start.
        void AddTriangles(TrackPath path, bool preview, int previewFromSegment)
        {
            int rows = RowCount(path);
            for (int strip = 0; strip < vertices.Count; strip += rows * 2)
            {
                for (int row = rows - 2; row >= 0; row--)
                {
                    if (path.Samples[row].segment >= previewFromSegment != preview) continue;
                    int left = strip + row * 2;
                    int right = left + 1;
                    int nextLeft = left + 2;
                    int nextRight = left + 3;
                    triangles.Add(left);
                    triangles.Add(nextLeft);
                    triangles.Add(right);
                    triangles.Add(right);
                    triangles.Add(nextLeft);
                    triangles.Add(nextRight);
                }
            }
        }
    }
}
