using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace RoomRacer.Online
{
    /// <summary>
    /// Answers everybody who asks for games: on the Wi-Fi, where headsets call out to all devices at once, and on the
    /// internet, where they ask the servers they know. It works on a thread of its own, and never waits for the game.
    /// </summary>
    public sealed class FinderServer : IDisposable
    {
        public const int Port = 7776;

        // Nobody needs to ask more often than this many times in ten seconds.
        const int MostAsks = 60;

        readonly Socket socket;
        readonly Thread thread;
        readonly Dictionary<IPAddress, int> asks = new Dictionary<IPAddress, int>();
        DateTime countedSince = DateTime.UtcNow;
        volatile ServerCard card;
        long saidAt;
        volatile bool isOver;

        /// <summary>
        /// When the game says nothing new for so long, the headset was taken off, and nobody can play with it. This thread still
        /// runs then, but it doesn't answer (seconds).
        /// </summary>
        public double SleepsAfter { get; set; } = 2.5;

        /// <summary>Throws a Socket Exception when another program uses the port.</summary>
        public FinderServer(int port = Port, string listensOn = "0.0.0.0")
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500 };
            SocketTools.IgnoreClosedPorts(socket);
            socket.Bind(new IPEndPoint(IPAddress.Parse(listensOn), port));
            thread = new Thread(Listen) { IsBackground = true, Name = "Room Racer Finder" };
            thread.Start();
        }

        /// <summary>
        /// From now on it answers this. Make a new card each time, because the thread reads it at any moment. And say it again
        /// about twice a second, also when nothing is new.
        /// </summary>
        public void Say(ServerCard newCard)
        {
            Interlocked.Exchange(ref saidAt, DateTime.UtcNow.Ticks);
            card = newCard;
        }

        bool IsAsleep => DateTime.UtcNow.Ticks - Interlocked.Read(ref saidAt) > SleepsAfter * TimeSpan.TicksPerSecond;

        void Listen()
        {
            var bytes = new byte[2048];
            while (!isOver)
            {
                EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    int length = socket.ReceiveFrom(bytes, ref sender);
                    ServerCard now = card;
                    if (now == null || IsAsleep || !IsPolite(((IPEndPoint)sender).Address)) continue;
                    if (!FinderPackets.ReadAsk(bytes, length, out ulong question, out int code, out ulong room)) continue;
                    socket.SendTo(FinderPackets.Answer(now, question, code, room, length), sender);
                }
                catch (SocketException error)
                {
                    // Nobody asked for a while, or the one who asked is gone.
                    if (error.SocketErrorCode != SocketError.TimedOut) Thread.Sleep(20);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }

        bool IsPolite(IPAddress address)
        {
            if ((DateTime.UtcNow - countedSince).TotalSeconds > 10.0 || asks.Count > 20000)
            {
                asks.Clear();
                countedSince = DateTime.UtcNow;
            }
            asks.TryGetValue(address, out int count);
            asks[address] = count + 1;
            return count < MostAsks;
        }

        public void Dispose()
        {
            isOver = true;
            socket.Close();
        }
    }
}
