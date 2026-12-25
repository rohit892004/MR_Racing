#if ROOMRACER_MRUK
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The floor of a room that was never scanned. The depth sensors measure how high it is. The headset has an idea
    /// of that too, but it can be wrong by the height of a chair, and then the road would be under the floor.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Live Floor")]
    public sealed class LiveFloor : MonoBehaviour
    {
        const float Size = 30f;
        const float Range = 3.5f;
        const int LooksPerFrame = 2;

        // Anything higher over the headset's own floor is a table or a bed (metres).
        const float Highest = 0.35f;
        const float LeastUnderEyes = 0.45f;
        const float Flat = 0.97f;

        // Without sensors, the headset's own floor has to do (seconds).
        const float GiveUpAfter = 9f;

        // After a longer break the old looks don't count any more: the headset may have lost its place since (seconds).
        const float LongestBreak = 3f;

        // Smaller corrections are not worth it (metres).
        const float Step = 0.015f;

        readonly FloorFinder finder = new FloorFinder();
        LiveRoom live;
        TrackBuilder builder;
        Transform eyes;
        Transform floor;
        float startedAt;
        float lastLook;
        float nextThought;
        bool isNeeded = true;

        /// <summary>What the floor is made of: the invisible stuff that also makes the room dark.</summary>
        public Material Material { get; set; }

        /// <summary>True when the player is looking at the floor and the sensors have seen enough of it (metres).</summary>
        public bool TryMeasure(out float height)
        {
            height = 0f;
            return Time.time - lastLook < 0.5f && finder.TryGetHeight(out height);
        }

        /// <summary>Switch this off when the scan has a floor. The measuring goes on.</summary>
        public bool IsNeeded
        {
            get => isNeeded;
            set
            {
                if (isNeeded == value) return;
                isNeeded = value;
                if (floor != null) floor.gameObject.SetActive(value);
            }
        }

        /// <summary>Starts measuring again, for when the world has moved.</summary>
        public void Forget() => finder.Forget();

        void Start()
        {
            startedAt = Time.time;
            builder = FindAnyObjectByType<TrackBuilder>();
        }

        void OnApplicationPause(bool paused) => Forget();

        void Update()
        {
            if (eyes == null)
            {
                if (Camera.main == null) return;
                eyes = Camera.main.transform;
            }
            if (live == null) live = FindAnyObjectByType<LiveRoom>();
            if (live != null)
                for (int i = 0; i < LooksPerFrame; i++) Look();

            if (!isNeeded || Time.time < nextThought) return;
            nextThought = Time.time + 0.25f;
            if (finder.TryGetHeight(out float height)) Lay(height);
            else if (floor == null && Time.time - startedAt > GiveUpAfter) Lay(0f);
        }

        // Somewhere in the lower half of what the player sees.
        void Look()
        {
            Vector3 aim = eyes.rotation * Quaternion.Euler(Random.Range(-8f, 38f), Random.Range(-30f, 30f), 0f) * Vector3.forward;
            if (aim.y > -0.15f || !live.TrySee(new Ray(eyes.position, aim), Range, out Vector3 spot, out Vector3 up)) return;
            if (up.y < Flat || spot.y > Highest || eyes.position.y - spot.y < LeastUnderEyes) return;
            if (Time.time - lastLook > LongestBreak) Forget();
            lastLook = Time.time;
            finder.Add(spot.y);
        }

        void Lay(float height)
        {
            if (builder != null && builder.Layout.Points.Count > 0)
            {
                // A road stays where it is, so the floor only moves when it would hide the road.
                float lowest = float.PositiveInfinity;
                foreach (Vector3 point in builder.Layout.Points) lowest = Mathf.Min(lowest, point.y);
                if (floor != null && floor.position.y < lowest + Step) return;
                height = Mathf.Min(height, lowest - Step);
            }
            if (floor == null) floor = NewFloor();
            else if (Mathf.Abs(floor.position.y - height) < Step) return;
            floor.position = new Vector3(eyes.position.x, height, eyes.position.z);
            Physics.SyncTransforms();
        }

        Transform NewFloor()
        {
            var thing = new GameObject("Live Floor", typeof(BoxCollider), typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(transform, false);
            var solid = thing.GetComponent<BoxCollider>();
            solid.size = new Vector3(Size, 0.1f, Size);
            solid.center = new Vector3(0f, -0.05f, 0f);

            var mesh = new Mesh { name = "Floor" };
            const float Half = Size * 0.5f;
            mesh.vertices = new[] { new Vector3(-Half, 0f, -Half), new Vector3(-Half, 0f, Half), new Vector3(Half, 0f, Half), new Vector3(Half, 0f, -Half) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = thing.GetComponent<MeshRenderer>();
            view.sharedMaterial = Material;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return thing.transform;
        }
    }
}
#endif
