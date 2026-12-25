#if ROOMRACER_MRUK
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Decides what is solid in the room. Quest 3 and 3S scan everything as one mesh, which is best. Older headsets,
    /// and the sample rooms you get in the Editor, only have plain blocks for the furniture that was marked in Space
    /// Setup. A room that was never scanned gets a floor from the depth sensors.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EffectMesh))]

    // Before Meta's kit chooses a room.
    [DefaultExecutionOrder(-1000)]
    [AddComponentMenu("Room Racer/Scanned Room")]
    public sealed class ScannedRoom : MonoBehaviour
    {
        const MRUKAnchor.SceneLabels Blocks =
            MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE |
            MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.COUCH | MRUKAnchor.SceneLabels.BED |
            MRUKAnchor.SceneLabels.STORAGE | MRUKAnchor.SceneLabels.SCREEN | MRUKAnchor.SceneLabels.LAMP |
            MRUKAnchor.SceneLabels.PLANT | MRUKAnchor.SceneLabels.OTHER;

        // How far the scan may be above or below a marked surface (metres). Things lying on a table count too.
        const float Slack = 0.25f;

        // With more between them than this, the scan and the sensors don't mean the same floor (metres).
        const float OtherFloor = 0.12f;
        const float SureAfter = 5f;

        EffectMesh surfaces;
        LiveFloor live;
        MRUKRoom scanned;
        bool usesScan;
        float sureFor;

        void Awake()
        {
            surfaces = GetComponent<EffectMesh>();

            // Where nothing was scanned, Meta's kit brings a made-up room. That is handy in the Editor. On the
            // headset it would hide the road under a floor that isn't there.
            if (Application.isEditor) return;
            var kit = FindAnyObjectByType<MRUK>();
            if (kit != null && kit.SceneSettings.DataSource == MRUK.SceneDataSource.DeviceWithPrefabFallback)
                kit.SceneSettings.DataSource = MRUK.SceneDataSource.Device;
        }

        void Start()
        {
            if (!Application.isEditor)
            {
                live = gameObject.AddComponent<LiveFloor>();
                live.Material = surfaces.MeshMaterial;
            }
            if (MRUK.Instance != null) MRUK.Instance.RegisterSceneLoadedCallback(CheckRooms);
        }

        // The sensors look at the room as it is now. When they keep seeing the floor at another height than the scan,
        // the scan is out of place, and it would hide the road. It comes back as soon as it fits again.
        void Update()
        {
            if (live == null || scanned == null || scanned.FloorAnchors.Count == 0) return;
            bool fits = usesScan;
            if (live.TryMeasure(out float height)) fits = Mathf.Abs(scanned.FloorAnchors[0].transform.position.y - height) < OtherFloor;
            sureFor = fits != usesScan ? sureFor + Time.deltaTime : 0f;
            if (sureFor < SureAfter) return;

            sureFor = 0f;
            usesScan = fits;
            surfaces.ToggleEffectMeshVisibility(fits);
            surfaces.ToggleEffectMeshColliders(fits);
            live.IsNeeded = !fits;
            if (!fits) Debug.LogWarning("The scan of this room has its floor at the wrong height, so it is not used for now. If this stays, run Space Setup on the headset again.");
        }

        void OnDestroy()
        {
            if (MRUK.Instance != null) MRUK.Instance.SceneLoadedEvent.RemoveListener(CheckRooms);
        }

        void CheckRooms()
        {
            Physics.SyncTransforms();
            foreach (MRUKRoom room in MRUK.Instance.Rooms)
            {
                if (!room.IsLocal && !Application.isEditor)
                {
                    surfaces.DestroyMesh(room);
                    continue;
                }

                MRUKAnchor scan = room.GlobalMeshAnchor;
                if (scan != null)
                {
                    if (IsInPlace(scan, room)) continue;
                    Debug.LogWarning("The scan mesh of this room is out of place, so marked furniture is used instead. Run Space Setup on the headset again to repair it.");
                    surfaces.DestroyMesh(scan);
                }
                AddBlocks(room);
            }

            // Finding the scan can move the whole world a little.
            if (live == null) return;
            MRUKRoom here = MRUK.Instance.GetCurrentRoom();
            scanned = here != null && here.IsLocal && here.FloorAnchors.Count > 0 ? here : null;
            usesScan = scanned != null;
            sureFor = 0f;
            live.Forget();
            live.IsNeeded = !usesScan;
        }

        // The headset stores the mesh apart from the marked floor and tables, and the two can drift away from each
        // other. The mesh is in place when most marked surfaces are in it too.
        static bool IsInPlace(MRUKAnchor scan, MRUKRoom room)
        {
            var mesh = scan.GetComponentInChildren<MeshCollider>();
            if (mesh == null) return false;

            int marked = 0, found = 0;
            foreach (MRUKAnchor part in room.Anchors)
            {
                if (!part.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.TABLE)) continue;
                if (!part.PlaneRect.HasValue) continue;
                marked++;
                if (IsInMesh(part, mesh)) found++;
            }
            return found * 2 >= marked;
        }

        // Looks straight down at the middle of the surface and halfway to each corner. Two of the five are enough,
        // because something can stand on the others.
        static bool IsInMesh(MRUKAnchor part, MeshCollider mesh)
        {
            Rect area = part.PlaneRect.Value;
            int hits = 0;
            for (int i = 0; i < 5; i++)
            {
                Vector2 spot = area.center;
                if (i > 0) spot += new Vector2(i < 3 ? area.width : -area.width, i % 2 == 0 ? area.height : -area.height) * 0.25f;
                var down = new Ray(part.transform.TransformPoint(spot) + Vector3.up * Slack, Vector3.down);
                if (mesh.Raycast(down, out _, 2f * Slack)) hits++;
            }
            return hits >= 2;
        }

        void AddBlocks(MRUKRoom room)
        {
            MRUKAnchor.SceneLabels scan = surfaces.Labels;
            surfaces.Labels = Blocks;
            surfaces.CreateMesh(room);
            surfaces.Labels = scan;
        }
    }
}
#endif
