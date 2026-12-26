using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;
using RoomRacer.Online;

namespace RoomRacer.Tests
{
    /// <summary>Finding games, with real messages from one port of this computer to another.</summary>
    public sealed class FinderTests
    {
        readonly List<IDisposable> open = new List<IDisposable>();

        [TearDown]
        public void TearDown()
        {
            foreach (IDisposable one in open) one.Dispose();
            open.Clear();
        }

        static int FreePort()
        {
            using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            {
                probe.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                return ((IPEndPoint)probe.LocalEndPoint).Port;
            }
        }

        static ServerCard Card(string name, params Room[] rooms)
        {
            var card = new ServerCard { id = PlayerKey.NewId(), kind = ServerKind.Internet, gamePort = 7777, name = name };
            foreach (Room room in rooms) card.rooms.Add(new RoomCard(room));
            return card;
        }

        ServerEntry Serve(int digit, ServerCard card, double sleepsAfter = 60.0)
        {
            int port = FreePort();
            var server = new FinderServer(port) { SleepsAfter = sleepsAfter };
            open.Add(server);
            server.Say(card);
            return new ServerEntry { digit = digit, name = card.name, host = "127.0.0.1", port = port + 1 };
        }

        static bool WaitFor(Func<bool> what, double seconds = 5.0)
        {
            for (DateTime end = DateTime.UtcNow.AddSeconds(seconds); DateTime.UtcNow < end; Thread.Sleep(20))
                if (what()) return true;
            return what();
        }

        static Room NewRoom(int code, bool isPrivate = false, int epoch = 0)
        {
            var room = new Room((ulong)code * 7919, code, new RoomPlan { metres = 40, isPrivate = isPrivate }, CarLimits.Usual, 0.0);
            room.Sheet.epoch = (ushort)epoch;
            return room;
        }

        [Test]
        public void FindsRoomsOnServersInDifferentPlaces()
        {
            ServerEntry mumbai = Serve(1, Card("Mumbai", NewRoom(112233)));
            ServerEntry frankfurt = Serve(2, Card("Frankfurt", NewRoom(245678), NewRoom(299999, true)));
            var nowhere = new ServerEntry { digit = 3, name = "Gone", host = "127.0.0.1", port = FreePort() };
            var finder = new Finder(new[] { mumbai, frankfurt, nowhere }, false);
            open.Add(finder);
            Assert.IsTrue(WaitFor(() => finder.Found().Count == 2));
            Assert.IsNotNull(finder.FindRoom(112233, 0, out RoomCard room));
            Assert.AreEqual(112233, room.code);
            Assert.AreEqual("Mumbai", finder.FindRoom(112233, 0, out _).card.name);

            // The list says where the players go in. The server itself may know another port.
            Assert.AreEqual(mumbai.port, finder.FindRoom(112233, 0, out _).GamePort);

            // A private room only shows itself to somebody who knows its code.
            Assert.IsNull(finder.FindRoom(299999, 0, out _));
            finder.LookFor(299999);
            Assert.IsTrue(WaitFor(() => finder.FindRoom(299999, 0, out _) != null));
            Assert.AreEqual("Frankfurt", finder.FindRoom(299999, 0, out room).card.name);
            Assert.IsNotNull(finder.FindRoom(245678, 0, out _), "the open rooms are still there");
        }

        [Test]
        public void TheServerThatTookARoomOverIsTheRightOne()
        {
            ServerEntry old = Serve(1, Card("Old", NewRoom(112233)));
            ServerEntry now = Serve(2, Card("New", NewRoom(112233, false, 1)));
            var finder = new Finder(new[] { old, now }, false);
            open.Add(finder);
            Assert.IsTrue(WaitFor(() => finder.Found().Count == 2));
            Assert.AreEqual("New", finder.FindRoom(112233, 0, out _).card.name);
        }

        [Test]
        public void AHeadsetThatSleepsIsNotThere()
        {
            // Its game said something once, and then nothing any more, although the thread that answers still runs.
            ServerEntry sleeps = Serve(1, Card("Sleeps", NewRoom(112233)), 0.0);
            ServerEntry plays = Serve(2, Card("Plays", NewRoom(245678)));
            var finder = new Finder(new[] { sleeps, plays }, false);
            open.Add(finder);
            Assert.IsTrue(WaitFor(() => finder.FindRoom(245678, 0, out _) != null));
            Thread.Sleep(300);
            Assert.IsNull(finder.FindRoom(112233, 0, out _));
        }

        [Test]
        public void ARoomFromTheCloudIsFoundToo()
        {
            var finder = new Finder(null, false);
            open.Add(finder);
            finder.LookFor(912345, 77);
            Assert.AreEqual((912345, 77UL), finder.Wanted);
            ServerCard card = Card("Sneaky Pickle", NewRoom(912345));
            card.kind = ServerKind.Relay;
            finder.Hear(card, "ABCDEF", 0.05);
            FoundServer found = finder.FindRoom(912345, 0, out RoomCard room, true);
            Assert.AreEqual("ABCDEF", found.relay);
            Assert.AreEqual(912345, room.code);
            Assert.IsFalse(found.IsOnWifi);

            // Its player closed it, so nobody goes there any more.
            finder.Forget(card.id);
            Assert.AreEqual(0, finder.Found().Count);
        }

        [Test]
        public void AHeadsetThatIsGoneButStillInTheListIsNotTheRightOne()
        {
            var finder = new Finder(null, false);
            open.Add(finder);

            // The old one had more players, but it said nothing any more for a while.
            ServerCard old = Card("Gone", NewRoom(912345));
            RoomCard full = old.rooms[0];
            full.players = 3;
            old.rooms[0] = full;
            finder.Hear(old, "OLD", 0.05, Finder.FreshInCloud + 1.0);
            finder.Hear(Card("There", NewRoom(912345, false, 1)), "NEW", 0.05, 1.0);
            Assert.AreEqual("NEW", finder.FindRoom(912345, 0, out _, true).relay);

            // Somebody who couldn't get to the new one either looks for a third.
            ulong tried = finder.FindRoom(912345, 0, out _, true).card.id;
            Assert.IsNull(finder.FindRoom(912345, 0, out _, true, one => one.card.id != tried));

            // On the first look at a list nobody knows how old it is, so that proves nothing yet.
            finder.Hear(old, "OLD", 0.05, 0.0, double.PositiveInfinity);
            FoundServer seen = finder.Found().Find(one => one.relay == "OLD");
            Assert.IsTrue(seen.IsFresh);
            Assert.Greater(seen.AgeOfProof, 1000.0);
            finder.Hear(old, "OLD", 0.05, 0.0, 2.0);
            Assert.Less(finder.Found().Find(one => one.relay == "OLD").AgeOfProof, 3.0);

            // After some more time nobody sees it at all.
            finder.Hear(old, "OLD", 0.05, 60.0);
            Assert.IsFalse(finder.Found().Exists(one => one.relay == "OLD"));
        }

        [Test]
        public void ANetworkKnowsItsFirstAndLastNumber()
        {
            // 10.9.6.255 looks like a call to everybody, but in a network of this size it is an ordinary device.
            var office = new HomeNet { own = 10u << 24 | 9u << 16 | 6u << 8 | 255u, prefix = 21 };
            Assert.AreEqual("10.9.0.0", HomeNet.Address(office.First).ToString());
            Assert.AreEqual("10.9.7.255", HomeNet.Address(office.Last).ToString());
            var home = new HomeNet { own = 192u << 24 | 168u << 16 | 1u << 8 | 20u, prefix = 24 };
            Assert.AreEqual("192.168.1.0", HomeNet.Address(home.First).ToString());
            Assert.AreEqual("192.168.1.255", HomeNet.Address(home.Last).ToString());
        }

        [Test]
        public void AServerThatStopsDisappears()
        {
            ServerEntry entry = Serve(1, Card("Mumbai"));
            var finder = new Finder(new[] { entry }, false);
            open.Add(finder);
            Assert.IsTrue(WaitFor(() => finder.Found().Count == 1));
            open[0].Dispose();
            Assert.IsTrue(WaitFor(() => finder.Found().Count == 0, 8.0));
        }

        [Test]
        public void AnAnswerIsNeverLongerThanItsQuestion()
        {
            ServerCard card = Card("Full");
            for (int i = 0; i < 60; i++) card.rooms.Add(new RoomCard(NewRoom(100001 + i)));
            foreach (int most in new[] { 60, 120, 500, FinderPackets.AskLength })
            {
                byte[] answer = FinderPackets.Answer(card, 5, 0, 0, most);
                Assert.LessOrEqual(answer.Length, most);
                Assert.IsTrue(FinderPackets.ReadAnswer(answer, answer.Length, out ulong question, out ServerCard back));
                Assert.AreEqual(5, question);
                Assert.AreEqual("Full", back.name);
                if (most >= 500) Assert.Greater(back.rooms.Count, 10);
            }
        }

        [Test]
        public void NonsenseIsNotAnAnswer()
        {
            var dice = new Random(3);
            byte[] good = FinderPackets.Answer(Card("Mumbai", NewRoom(112233)), 5, 0, 0, 1000);
            for (int i = 0; i < 20000; i++)
            {
                var bytes = (byte[])good.Clone();
                Array.Resize(ref bytes, dice.Next(bytes.Length + 1));
                for (int j = 0; j < 3 && bytes.Length > 0; j++) bytes[dice.Next(bytes.Length)] = (byte)dice.Next(256);
                Assert.DoesNotThrow(() => FinderPackets.ReadAnswer(bytes, bytes.Length, out _, out _));
                Assert.DoesNotThrow(() => FinderPackets.ReadAsk(bytes, bytes.Length, out _, out _, out _));
            }
        }

        [Test]
        public void TheListOfServersIsPlainText()
        {
            ServerEntry[] list = ServerList.Parse("# my servers\n1 | Mumbai | in.example.com | 7777 | secure\n\n2|Frankfurt|10.0.0.5\r\n2|Again|10.0.0.6\n0|Home|10.0.0.7\nnonsense\n11|Too many|a.b\n3|<b>Paris</b>|fr.example.com|99999\n");
            Assert.AreEqual(3, list.Length);
            Assert.AreEqual("in.example.com", list[0].host);
            Assert.IsTrue(list[0].isSecure);
            Assert.AreEqual("10.0.0.5", list[1].host);
            Assert.AreEqual(7777, list[1].port);
            Assert.IsFalse(list[1].isSecure);
            Assert.AreEqual("bParisb", list[2].name);
            Assert.AreEqual(7777, list[2].port);
        }

        [Test]
        public void EveryRoomOfAServerHasACodeOfItsOwn()
        {
            var house = new RoomHouse(3, 500, CarLimits.Usual);
            var codes = new HashSet<int>();
            for (ulong id = 1; id <= 500; id++)
            {
                Assert.AreEqual(Refusal.None, house.Open(id, RoomPlan.Usual, 0.0, out Room room));
                Assert.IsTrue(codes.Add(room.Sheet.code));
                Assert.AreEqual(3, RoomHouse.DigitOf(room.Sheet.code));
            }
            Assert.AreEqual(Refusal.ServerIsFull, house.Open(501, RoomPlan.Usual, 0.0, out _));
            Assert.AreEqual(Refusal.None, house.Open(7, RoomPlan.Usual, 0.0, out Room again), "asking twice gives the same room");
            Assert.AreSame(house.Find(7), again);

            // Nobody came in, so all of them close.
            int closed = 0;
            house.Closed += room => closed++;
            house.Tick(100.0);
            Assert.AreEqual(500, closed);
            Assert.AreEqual(0, house.Rooms.Count);
        }

        [Test]
        public void ARoomMovesToAnotherServerOnlyOnce()
        {
            var first = new RoomHouse(1, 5, CarLimits.Usual);
            var second = new RoomHouse(2, 5, CarLimits.Usual);
            first.Open(9, RoomPlan.Usual, 1000.0, out Room room);
            byte[] saved = room.Save(RoomHouse.TimeIn(room, 1040.0));

            Room moved = Room.Restore(saved, 3.0, out double now);
            Assert.AreEqual(43.0, now, 0.001);
            Assert.IsTrue(second.Adopt(moved, now, 20.0));
            Assert.AreEqual(43.0, RoomHouse.TimeIn(moved, 20.0), 0.001);
            Assert.AreEqual(room.Sheet.code, second.Find(9).Sheet.code, "friends still use the same code");

            Room late = Room.Restore(saved, 4.0, out now);
            Assert.IsFalse(second.Adopt(late, now, 21.0), "the second one to try it finds the room there already");
            Assert.AreSame(moved, second.Find(9));
        }

        [Test]
        public void APlayerWhoComesBackDoesNotReplaceTheRoom()
        {
            // One player loses the way to a server that is fine for the others, and brings along a copy of the room.
            var house = new RoomHouse(1, 5, CarLimits.Usual);
            int closed = 0;
            house.Closed += _ => closed++;
            house.Open(9, RoomPlan.Usual, 1000.0, out Room room);
            byte[] saved = room.Save(RoomHouse.TimeIn(room, 1040.0));
            Room copy = Room.Restore(saved, 12.0, out double now);
            Assert.IsFalse(house.Adopt(copy, now, 1052.0));
            Assert.AreSame(room, house.Find(9), "the others are still in this one");
            Assert.AreEqual(0, closed);

            // But when the room went on somewhere else in the meantime, the old one here is over.
            byte[] later = copy.Save(now + 5.0);
            Room newer = Room.Restore(later, 1.0, out now);
            Assert.IsTrue(house.Adopt(newer, now, 1060.0));
            Assert.AreSame(newer, house.Find(9));
            Assert.AreEqual(1, closed);
        }
    }
}
