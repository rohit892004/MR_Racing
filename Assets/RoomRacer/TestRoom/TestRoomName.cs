using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Tells the Road Keeper that this is the test room, so your last road is there again the next time you press Play.
    /// </summary>
    [RequireComponent(typeof(RoadKeeper))]
    [AddComponentMenu("Room Racer/Test Room Name")]
    public sealed class TestRoomName : MonoBehaviour
    {
        void Start() => GetComponent<RoadKeeper>().EnterRoom("test", null);
    }
}
