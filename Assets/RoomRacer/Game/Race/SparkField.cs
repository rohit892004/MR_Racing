using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>The sparks that float over the road, for the car to catch.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Spark Field")]
    public sealed class SparkField : MonoBehaviour
    {
        const float Size = 0.03f;
        const float HaloSize = 0.17f;
        const float AboveRoad = 0.065f;
        const float Reach = 0.15f;

        // They wave from side to side, so the player has to steer (metres).
        const float SideToSide = 0.1f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] GameLook look;

        readonly List<Spark> sparks = new List<Spark>();
        Material paint;
        Mesh crystal;
        Mesh square;
        Transform eyes;

        sealed class Spark
        {
            public Transform transform;
            public Transform halo;
            public Vector3 spot;
            public bool isThere;
            public float comesBackAt;
        }

        /// <summary>How many are still on the road.</summary>
        public int Left { get; private set; }

        /// <summary>Raised with the place where one was caught.</summary>
        public event Action<Vector3> Caught;

        void Awake()
        {
            crystal = Shapes.Crystal(Size);
            square = Shapes.Square(HaloSize, GameLook.ForMesh(look.good) * 0.45f);
            paint = new Material(look.neon);
            paint.SetColor(BaseColor, look.good);
        }

        void OnDestroy() => Destroy(paint);

        /// <summary>Spreads sparks evenly over the road.</summary>
        public void Spread(TrackPath path, int count)
        {
            while (sparks.Count < count) sparks.Add(NewSpark());
            for (int i = 0; i < sparks.Count; i++)
            {
                Spark spark = sparks[i];
                spark.isThere = i < count;
                spark.comesBackAt = float.PositiveInfinity;
                spark.transform.gameObject.SetActive(spark.isThere);
                if (!spark.isThere) continue;
                TrackSample road = path.Evaluate(path.Length * (i + 0.5f) / count);
                spark.spot = SpotOver(road, Mathf.Sin(i * 1.9f) * SideToSide);
            }
            Left = count;
        }

        /// <summary>
        /// For a race that decides by itself which sparks there are: shows one at each of these spots, and none where it is null.
        /// Call it as often as they change.
        /// </summary>
        public void Show(IReadOnlyList<Vector3?> spots)
        {
            while (sparks.Count < spots.Count) sparks.Add(NewSpark());
            Left = 0;
            for (int i = 0; i < sparks.Count; i++)
            {
                Spark spark = sparks[i];
                spark.isThere = i < spots.Count && spots[i].HasValue;
                spark.comesBackAt = float.PositiveInfinity;
                if (spark.transform.gameObject.activeSelf != spark.isThere) spark.transform.gameObject.SetActive(spark.isThere);
                if (!spark.isThere) continue;
                spark.spot = spots[i].Value;
                Left++;
            }
        }

        /// <summary>Close enough to catch.</summary>
        public static bool Reaches(Vector3 car, Vector3 spark) => (spark - car).sqrMagnitude < Reach * Reach;

        /// <summary>Where a spark floats over the road. It is this far to the right of the middle (metres).</summary>
        public static Vector3 SpotOver(TrackSample road, float across) => road.position + road.up * AboveRoad + road.right * across;

        public void Clear()
        {
            foreach (Spark spark in sparks)
            {
                spark.isThere = false;
                spark.comesBackAt = float.PositiveInfinity;
                spark.transform.gameObject.SetActive(false);
            }
            Left = 0;
        }

        /// <summary>Catches the sparks near the car. With a number of seconds, a caught one comes back later.</summary>
        public void Catch(Vector3 car, float comesBackAfter = float.PositiveInfinity)
        {
            foreach (Spark spark in sparks)
            {
                if (!spark.isThere)
                {
                    if (Time.time < spark.comesBackAt) continue;
                    spark.isThere = true;
                    spark.comesBackAt = float.PositiveInfinity;
                    spark.transform.gameObject.SetActive(true);
                    Left++;
                }
                if (!Reaches(car, spark.spot)) continue;
                spark.isThere = false;
                spark.comesBackAt = Time.time + comesBackAfter;
                spark.transform.gameObject.SetActive(false);
                Left--;
                Caught?.Invoke(spark.spot);
            }
        }

        void LateUpdate()
        {
            if (eyes == null && Camera.main != null) eyes = Camera.main.transform;
            for (int i = 0; i < sparks.Count; i++)
            {
                Spark spark = sparks[i];
                if (!spark.isThere) continue;
                float time = Time.time * 2.4f + i * 0.7f;
                spark.transform.SetPositionAndRotation(spark.spot + Vector3.up * (Mathf.Sin(time) * 0.009f), Quaternion.Euler(0f, time * 60f, 0f));

                // The halo always faces the player.
                if (eyes != null) spark.halo.rotation = Quaternion.LookRotation(spark.halo.position - eyes.position);
                spark.halo.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(time * 2f));
            }
        }

        Spark NewSpark()
        {
            Renderer body = NewView("Spark", crystal, paint, transform);
            return new Spark { transform = body.transform, halo = NewView("Halo", square, look.glow, body.transform).transform };
        }

        static Renderer NewView(string name, Mesh mesh, Material material, Transform parent)
        {
            var thing = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(parent, false);
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = thing.GetComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return view;
        }
    }
}
