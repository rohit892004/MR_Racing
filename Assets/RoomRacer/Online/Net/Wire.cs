using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// The connection itself. It starts and stops Unity's Netcode, as a server, as a player or as both, and turns away
    /// everybody who doesn't fit. What the messages mean is not its business.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class Wire : MonoBehaviour
    {
        const uint HelloSign = 0x31485252;

        /// <summary>A connection without any news for this long is broken (milliseconds).</summary>
        public const int BrokenAfter = 4000;

        NetworkManager manager;
        UnityTransport transport;
        bool isServer;

        /// <summary>On the server: a device is connected, or is gone.</summary>
        public event Action<ulong> CameIn;
        public event Action<ulong> WentAway;

        /// <summary>On a player's device: the connection ended or never came about. None if nobody said why.</summary>
        public event Action<Refusal> Broke;

        /// <summary>More devices than this are turned away.</summary>
        public int MostDevices { get; set; } = 32;

        public bool IsServer => isServer && manager.IsListening;
        public bool IsConnected => manager != null && manager.IsConnectedClient;

        /// <summary>Messages can go out right now.</summary>
        public bool IsUp => manager != null && manager.IsListening && !manager.ShutdownInProgress;

        /// <summary>Everything from before is over, so something new can start.</summary>
        public bool IsFree => !manager.IsListening && !manager.ShutdownInProgress;

        public NetworkManager Manager => manager;

        public static Wire Make(OnlineSettings settings)
        {
            // Switched off, Netcode doesn't look at its settings before they are there.
            var home = new GameObject("Online Connection");
            home.SetActive(false);
            var wire = home.AddComponent<Wire>();
            wire.transport = home.AddComponent<UnityTransport>();
            wire.manager = home.AddComponent<NetworkManager>();
            wire.SetUp(settings);
            home.SetActive(true);
            return wire;
        }

        void SetUp(OnlineSettings settings)
        {
            transport.ConnectTimeoutMS = 700;
            transport.MaxConnectAttempts = 8;
            transport.HeartbeatTimeoutMS = 400;
            transport.DisconnectTimeoutMS = BrokenAfter;
            manager.LogLevel = LogLevel.Error;
            manager.RunInBackground = true;
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ProtocolVersion = ServerCard.Version,
                ConnectionApproval = true,
                ClientConnectionBufferTimeout = 8,

                // Every player has another room and the server has none, so Netcode doesn't touch the scenes.
                EnableSceneManagement = false,
                ForceSamePrefabs = false,
                EnableNetworkLogs = false,
                TickRate = 30,
            };
            manager.AddNetworkPrefab(settings.desk.gameObject);
            manager.AddNetworkPrefab(settings.room.gameObject);
            manager.ConnectionApprovalCallback = Approve;
            manager.OnConnectionEvent += OnConnectionEvent;
            manager.OnTransportFailure += OnTransportFailure;
        }

        void OnDestroy()
        {
            if (manager == null) return;
            manager.OnConnectionEvent -= OnConnectionEvent;
            manager.OnTransportFailure -= OnTransportFailure;
            manager.ConnectionApprovalCallback = null;
        }

        // ---- starting and stopping

        /// <summary>Waits for players on this port. False if the port is taken.</summary>
        public bool StartServer(string listensOn, int port, bool plays, string certificate = null, string key = null)
        {
            transport.UseEncryption = !string.IsNullOrEmpty(certificate);
            if (transport.UseEncryption) transport.SetServerSecrets(certificate, key);
            transport.UseWebSockets = false;
            transport.SetConnectionData(true, "127.0.0.1", (ushort)port, listensOn);
            return StartServer(plays);
        }

        /// <summary>Waits for players at a relay.</summary>
        public bool StartServer(RelayServerData way, bool plays)
        {
            SetWay(way);
            return StartServer(plays);
        }

        bool StartServer(bool plays)
        {
            manager.NetworkConfig.ConnectionData = Hello();

            // The first news comes while it is still starting.
            isServer = true;
            if (plays ? manager.StartHost() : manager.StartServer()) return true;
            isServer = false;
            manager.Shutdown();
            return false;
        }

        /// <summary>Goes to a server. A secure one has to prove that it is the right host.</summary>
        public bool StartPlayer(string address, int port, string secureHost = null)
        {
            isServer = false;
            transport.UseEncryption = !string.IsNullOrEmpty(secureHost);
            if (transport.UseEncryption) transport.SetClientSecrets(secureHost);
            transport.UseWebSockets = false;
            transport.SetConnectionData(true, address, (ushort)port);
            manager.NetworkConfig.ConnectionData = Hello();
            return manager.StartClient();
        }

        /// <summary>Goes to a server through a relay.</summary>
        public bool StartPlayer(RelayServerData way)
        {
            isServer = false;
            SetWay(way);
            manager.NetworkConfig.ConnectionData = Hello();
            return manager.StartClient();
        }

        // The relay brings its own keys, so the messages are encrypted without a certificate.
        void SetWay(RelayServerData way)
        {
            transport.UseEncryption = false;
            transport.UseWebSockets = way.IsWebSocket != 0;
            transport.SetRelayServerData(way);
        }

        public void Stop()
        {
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        // ---- who may come in

        static byte[] Hello()
        {
            var to = new ByteWriter();
            to.UInt(HelloSign);
            to.UShort(ServerCard.Version);
            return to.ToArray();
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var from = new ByteReader(request.Payload);
            Refusal refusal = Refusal.None;
            if (from.UInt() != HelloSign) refusal = Refusal.NotAllowed;
            else if (from.UShort() != ServerCard.Version) refusal = Refusal.OtherVersion;
            else if (manager.ConnectedClientsIds.Count >= MostDevices) refusal = Refusal.ServerIsFull;
            response.Approved = refusal == Refusal.None;
            response.CreatePlayerObject = false;
            if (refusal != Refusal.None) response.Reason = ((int)refusal).ToString();
        }

        /// <summary>On the server: a device's address on the Wi-Fi, or an empty text.</summary>
        public string AddressOf(ulong device)
        {
            string all = transport.GetEndpoint(device).Address ?? "";
            int port = all.IndexOf(':');
            return port > 0 ? all.Substring(0, port) : all;
        }

        /// <summary>Tells a device why, and ends its connection.</summary>
        public void TurnAway(ulong device, Refusal why) => manager.DisconnectClient(device, ((int)why).ToString());

        void OnConnectionEvent(NetworkManager from, ConnectionEventData news)
        {
            if (isServer)
            {
                if (news.EventType == ConnectionEvent.ClientConnected) CameIn?.Invoke(news.ClientId);
                if (news.EventType == ConnectionEvent.ClientDisconnected && manager.IsListening) WentAway?.Invoke(news.ClientId);
            }
            else if (news.EventType == ConnectionEvent.ClientDisconnected) Broke?.Invoke(ReadReason());
        }

        void OnTransportFailure() => Broke?.Invoke(Refusal.None);

        Refusal ReadReason() => int.TryParse(manager.DisconnectReason, out int number) && Enum.IsDefined(typeof(Refusal), (byte)number) ? (Refusal)number : Refusal.None;
    }
}
