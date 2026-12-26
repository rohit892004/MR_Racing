using Unity.Netcode;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>What headsets and servers both need for playing together. Nothing in here is secret.</summary>
    public sealed class OnlineSettings : ScriptableObject
    {
        public NetworkObject desk;
        public NetworkObject room;
        [Tooltip("How fast the cars may be. The server uses the same numbers.")]
        public CarSettings car;

        [Tooltip("Your servers on the internet, one in a line: digit | city | address | port | secure\nThe digit is 1 to 8 and different for every server. The codes of its rooms start with it.")]
        [TextArea(4, 12)] public string servers = "";
        [Tooltip("The address of a text file with a newer list, like https://example.com/servers.txt. With that, a new city needs no new version of the game. Leave it empty to use only the list above.")]
        public string newerServers = "";

        public CarLimits Limits
        {
            get
            {
                CarLimits limits = CarLimits.Usual;
                if (car == null) return limits;
                limits.topSpeed = car.topSpeed;
                limits.boostSpeed = car.boostSpeed;
                return limits;
            }
        }
    }
}
