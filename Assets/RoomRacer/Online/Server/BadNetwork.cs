using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace RoomRacer.Online
{
    /// <summary>
    /// A bad Wi-Fi to try the game with. It stands between players and a server and passes their messages on, but late, in the
    /// wrong order, and not all of them. Nothing in the game knows that it is there.
    /// </summary>
    public sealed class BadNetwork : IDisposable
    {
        sealed class Way
        {
            public Socket toServer;
            public EndPoint player;
        }

        struct Letter
        {
            public byte[] bytes;
            public Socket from;
            public EndPoint to;
        }

        readonly Socket door;
        readonly IPEndPoint server;
        readonly Dictionary<string, Way> ways = new Dictionary<string, Way>();
        readonly SortedList<long, Letter> onTheWay = new SortedList<long, Letter>();
        readonly Random dice = new Random(5);
        readonly float delay, jitter, loss;
        volatile bool isOver;
        long count;

        /// <summary>Everything is lost while this is on.</summary>
        public volatile bool isDown;

        /// <summary>Delay and jitter in seconds for each direction, loss from 0 to 1.</summary>
        public BadNetwork(int port, string serverAddress, int serverPort, float delay, float jitter, float loss)
        {
            this.delay = delay;
            this.jitter = jitter;
            this.loss = loss;
            server = new IPEndPoint(IPAddress.Parse(serverAddress), serverPort);
            door = Open(port);
            Run(FromPlayers);
            Run(Deliver);
        }

        public long Passed { get; private set; }
        public long Lost { get; private set; }

        static Socket Open(int port)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500, ReceiveBufferSize = 1 << 20 };
            SocketTools.IgnoreClosedPorts(socket);
            socket.Bind(new IPEndPoint(IPAddress.Any, port));
            return socket;
        }

        static void Run(ThreadStart work) => new Thread(work) { IsBackground = true, Name = "Bad Network" }.Start();

        void FromPlayers()
        {
            var bytes = new byte[4096];
            while (!isOver)
            {
                EndPoint player = new IPEndPoint(IPAddress.Any, 0);
                if (!Receive(door, bytes, ref player, out int length)) continue;
                string name = player.ToString();
                if (!ways.TryGetValue(name, out Way way))
                {
                    way = new Way { toServer = Open(0), player = player };
                    ways.Add(name, way);
                    Run(() => FromServer(way));
                }
                Send(bytes, length, way.toServer, server);
            }
        }

        void FromServer(Way way)
        {
            var bytes = new byte[4096];
            while (!isOver)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                if (Receive(way.toServer, bytes, ref from, out int length)) Send(bytes, length, door, way.player);
            }
        }

        bool Receive(Socket socket, byte[] bytes, ref EndPoint from, out int length)
        {
            length = 0;
            try
            {
                length = socket.ReceiveFrom(bytes, ref from);
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
            catch (ObjectDisposedException)
            {
                isOver = true;
                return false;
            }
        }

        void Send(byte[] bytes, int length, Socket from, EndPoint to)
        {
            lock (onTheWay)
            {
                if (isDown || dice.NextDouble() < loss)
                {
                    Lost++;
                    return;
                }
                var copy = new byte[length];
                Array.Copy(bytes, copy, length);

                // Now and then one takes much longer, like on a real Wi-Fi.
                double late = delay + jitter * dice.NextDouble() + (dice.Next(200) == 0 ? jitter * 3.0 : 0.0);
                long arrives = (DateTime.UtcNow.Ticks + (long)(late * TimeSpan.TicksPerSecond)) / 1000 * 1000 + count++ % 1000;
                while (onTheWay.ContainsKey(arrives)) arrives++;
                onTheWay.Add(arrives, new Letter { bytes = copy, from = from, to = to });
            }
        }

        void Deliver()
        {
            while (!isOver)
            {
                Letter next = default;
                lock (onTheWay)
                {
                    if (onTheWay.Count > 0 && onTheWay.Keys[0] <= DateTime.UtcNow.Ticks)
                    {
                        next = onTheWay.Values[0];
                        onTheWay.RemoveAt(0);
                    }
                }
                if (next.bytes == null)
                {
                    Thread.Sleep(1);
                    continue;
                }
                try
                {
                    next.from.SendTo(next.bytes, next.to);
                    Passed++;
                }
                catch (Exception)
                {
                    // That player is gone.
                }
            }
        }

        public void Dispose()
        {
            isOver = true;
            door.Close();
            foreach (Way way in ways.Values) way.toServer.Close();
        }
    }
}
