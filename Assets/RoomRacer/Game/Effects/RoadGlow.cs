using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The light that the edges of the road throw on the floor next to them, and the wave of light that runs around
    /// the road when it is finished.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("Room Racer/Road Glow")]
    public sealed class RoadGlow : MonoBehaviour
    {
        const float Reach = 0.15f;
        const float BelowRoad = 0.006f;
        const float WaveSpeed = 7f;

        static readonly int Wave = Shader.PropertyToID("_RoomRacerWave");

        // How bright it is at each distance from the edge.
        static readonly (float reach, float bright)[] Rows = { (0f, 1f), (0.25f, 0.42f), (0.6f, 0.1f), (1f, 0f) };

        [SerializeField] GameLook look;
        [Range(0f, 1f)] [SerializeField] float strength = 0.45f;

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        TrackBuilder builder;
        Mesh mesh;
        float wavePlace;
        float waveStrength;

        void Awake()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh = new Mesh { name = "Road Glow" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = GetComponent<MeshRenderer>();
            view.sharedMaterial = look.beam;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.sortingOrder = -10;
            builder = FindAnyObjectByType<TrackBuilder>();
            if (builder != null) builder.TrackChanged += Rebuild;
        }

        void OnDestroy()
        {
            if (builder != null) builder.TrackChanged -= Rebuild;
            Destroy(mesh);
            Shader.SetGlobalVector(Wave, Vector4.zero);
        }

        /// <summary>Sends a wave of light around the road.</summary>
        public void SendWave()
        {
            wavePlace = 0f;
            waveStrength = 1f;
        }

        void Update()
        {
            if (waveStrength <= 0f) return;
            wavePlace += WaveSpeed * Time.deltaTime;
            float end = builder.Path.Length + 1f;
            if (wavePlace > end) waveStrength = 0f;
            Shader.SetGlobalVector(Wave, new Vector4(wavePlace, waveStrength, 0f, 0f));
        }

        void Rebuild()
        {
            vertices.Clear();
            colors.Clear();
            uvs.Clear();
            triangles.Clear();
            TrackPath path = builder.Path;
            if (path.Samples.Count > 1)
            {
                AddSide(path, -1f);
                AddSide(path, 1f);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        void AddSide(TrackPath path, float side)
        {
            int first = vertices.Count;
            int count = path.Samples.Count + (path.IsClosed ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                TrackSample road = path.Samples[i % path.Samples.Count];
                float border = road.half;
                Color color = GameLook.ForMesh(road.issues == TrackIssue.None ? look.warm : look.danger);
                foreach ((float reach, float bright) in Rows)
                {
                    // On the inside of a sharp bend there is less room for it.
                    float room = Mathf.Clamp(1f - side * road.bend * (border + Reach * reach), 0.1f, 1f);
                    vertices.Add(road.position + road.right * (side * (border + Reach * reach * room)) - road.up * BelowRoad);
                    color.a = bright * strength * (1f - road.joint);
                    colors.Add(color);
                    uvs.Add(Vector2.zero);
                }
            }
            for (int i = 0; i < count - 1; i++)
            {
                for (int row = 0; row < Rows.Length - 1; row++)
                {
                    int a = first + i * Rows.Length + row;
                    int b = a + Rows.Length;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            }
        }
    }
}
