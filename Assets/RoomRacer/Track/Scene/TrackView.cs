using UnityEngine;

namespace RoomRacer
{
    /// <summary>Shows the road and keeps a solid copy of it for the car to drive on.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("Room Racer/Track View")]
    public sealed class TrackView : MonoBehaviour
    {
        public const string LayerName = "Track";

        // Used if the project has no Track layer yet, so the pointer never hits the track itself.
        const int IgnoreRaycastLayer = 2;

        static readonly int ArrowSpacing = Shader.PropertyToID("_ArrowSpacing");
        static readonly int EdgeWidth = Shader.PropertyToID("_EdgeWidth");
        static readonly int Start = Shader.PropertyToID("_RoomRacerStart");

        readonly TrackMeshBuilder builder = new TrackMeshBuilder();
        Mesh visible;
        Mesh solid;
        MeshCollider solidCollider;
        Material material;

        /// <summary>The road the wheels touch.</summary>
        public Collider Solid => solidCollider;

        void Awake()
        {
            // The path is in world space, so this object has to stay at the origin.
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            visible = new Mesh { name = "Track" };
            visible.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = visible;
            material = GetComponent<MeshRenderer>().sharedMaterial;

            solid = new Mesh { name = "Track Solid" };
            int layer = LayerMask.NameToLayer(LayerName);
            var holder = new GameObject("Track Solid") { layer = layer >= 0 ? layer : IgnoreRaycastLayer };
            holder.transform.SetParent(transform, false);
            solidCollider = holder.AddComponent<MeshCollider>();
        }

        void OnDestroy()
        {
            Destroy(visible);
            Destroy(solid);
            Shader.SetGlobalFloat(Start, 0f);
        }

        /// <summary>Puts the chequered line this many metres from the beginning of the road.</summary>
        public void MarkStart(TrackPath path, float metres) =>
            Shader.SetGlobalFloat(Start, metres * TrackMeshBuilder.Stretch(path, FromMaterial(ArrowSpacing)));

        /// <summary>Draws the path. Segments from <paramref name="previewFromSegment"/> on are shown faintly.</summary>
        public void Show(TrackPath path, int previewFromSegment = TrackMeshBuilder.NoPreview)
        {
            builder.Fill(path, FromMaterial(EdgeWidth), FromMaterial(ArrowSpacing), previewFromSegment);
            builder.CopyTo(visible);
        }

        /// <summary>Updates the solid copy. Slower than Show, so call it when a change is finished.</summary>
        public void MakeSolid(TrackPath path)
        {
            builder.Fill(path, 0f, 0f, TrackMeshBuilder.NoPreview);
            builder.CopyTo(solid);
            solidCollider.sharedMesh = null;
            if (builder.triangles.Count > 0) solidCollider.sharedMesh = solid;
        }

        float FromMaterial(int property) =>
            material != null && material.HasProperty(property) ? material.GetFloat(property) : 0f;
    }
}
