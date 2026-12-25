#if ROOMRACER_MRUK
using System.Collections;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Tells the Road Keeper which room this is, so it can bring back the road that was drawn here before.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RoadKeeper))]
    [AddComponentMenu("Room Racer/Quest Room Name")]
    public sealed class QuestRoomName : MonoBehaviour
    {
        // The room becomes solid a moment after it is loaded. The road needs that to follow the floor (seconds).
        const float WaitForRoom = 0.5f;

        IEnumerator Start()
        {
            while (MRUK.Instance == null || !MRUK.Instance.IsInitialized || MRUK.Instance.GetCurrentRoom() == null) yield return null;
            yield return new WaitForSeconds(WaitForRoom);

            MRUKRoom room = MRUK.Instance.GetCurrentRoom();
            if (room == null || room.FloorAnchors.Count == 0) yield break;
            Physics.SyncTransforms();
            GetComponent<RoadKeeper>().EnterRoom(room.name, room.FloorAnchors[0].transform);
        }
    }
}
#endif
