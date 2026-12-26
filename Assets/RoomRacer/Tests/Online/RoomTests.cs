using System;
using System.Collections.Generic;
using NUnit.Framework;
using RoomRacer.Online;

namespace RoomRacer.Tests
{
    /// <summary>The rules of a room, played through without a network.</summary>
    public sealed class RoomTests
    {
        const double Step = 0.05;

        readonly Random dice = new Random(4);
        Room room;
        double now;

        [SetUp]
        public void SetUp()
        {
            now = 100.0;
            room = new Room(77, 123456, new RoomPlan { metres = 20, hasSparks = true }, CarLimits.Usual, now);
        }

        sealed class Player
        {
            public PlayerKey key = new PlayerKey(PlayerKey.NewSecret());
            public Seat seat;
            public float way = -Room.BehindStart;
        }

        Player Enter(ulong connection = 1)
        {
            var player = new Player();
            Assert.AreEqual(Refusal.None, room.Join(player.key.ProofFor(room.Sheet.id), PlayerName.Random(dice), PadKind.Xbox, connection, now, out player.seat));
            return player;
        }

        void Wait(double seconds)
        {
            for (double end = now + seconds; now < end; now += Step) room.Tick(now);
        }

        void Report(Player player, float way, float speed = 2f, double late = 0.0)
        {
            player.way = way;
            room.Report(player.seat, new PackedCar(new CarReport { time = now - late, way = way, speed = speed, flags = CarFlags.OnGround }), now);
        }

        void ToTheStart(params Player[] players)
        {
            foreach (Player player in players) room.SetReady(player.seat, true);
            Wait(3.2);
            Assert.AreEqual(RoomPhase.ToTheStart, room.Sheet.phase);
            foreach (Player player in players) room.SetOnStart(player.seat, true);
            Wait(0.1);
            Assert.AreEqual(RoomPhase.CountDown, room.Sheet.phase);
        }

        void StartRace(params Player[] players)
        {
            ToTheStart(players);
            Wait(3.7);
            Assert.AreEqual(RoomPhase.Racing, room.Sheet.phase);
        }

        // All drive with their own speed until the race is over.
        void Race(IReadOnlyList<Player> players, IReadOnlyList<float> speeds, double most = 200.0)
        {
            for (double end = now + most; now < end && room.Sheet.phase == RoomPhase.Racing; now += Step)
            {
                for (int i = 0; i < players.Count; i++)
                    if (players[i].seat.sheet.isConnected) Report(players[i], players[i].way + speeds[i] * (float)Step, speeds[i]);
                room.Tick(now);
            }
        }

        [Test]
        public void AFullRaceHasTheFastestCarFirst()
        {
            Player slow = Enter(1), fast = Enter(2);
            StartRace(slow, fast);
            double after = now - room.Sheet.startsAt;
            Race(new[] { slow, fast }, new[] { 1f, 1.8f });
            Assert.AreEqual(RoomPhase.Results, room.Sheet.phase);
            Assert.AreEqual(1, fast.seat.sheet.place);
            Assert.AreEqual(2, slow.seat.sheet.place);
            Assert.AreEqual(after + 20.3f / 1.8f, fast.seat.sheet.finishedAt, 0.06);
            Assert.AreEqual(after + 20.3f, slow.seat.sheet.finishedAt, 0.06);

            // Both want to go again, without going through the lobby.
            room.SetReady(slow.seat, true);
            room.SetReady(fast.seat, true);
            Wait(0.1);
            Assert.AreEqual(RoomPhase.ToTheStart, room.Sheet.phase);
            Assert.AreEqual(0, fast.seat.sheet.place);
        }

        [Test]
        public void TheWinnerStartsBehindTheOthersNextTime()
        {
            Player a = Enter(1), b = Enter(2), c = Enter(3);
            StartRace(a, b, c);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, new[] { a.seat.sheet.grid, b.seat.sheet.grid, c.seat.sheet.grid });
            Race(new[] { a, b, c }, new[] { 1.8f, 1f, 1.4f });
            Player d = Enter(4);
            foreach (Player player in new[] { a, b, c, d }) room.SetReady(player.seat, true);
            Wait(0.1);
            Assert.AreEqual(RoomPhase.ToTheStart, room.Sheet.phase);
            CollectionAssert.AreEqual(new[] { 3, 1, 2, 0 }, new[] { a.seat.sheet.grid, b.seat.sheet.grid, c.seat.sheet.grid, d.seat.sheet.grid });

            var bytes = new ByteWriter();
            new SeatSheet { place = 8, grid = 7 }.Write(bytes);
            SeatSheet read = SeatSheet.Read(new ByteReader(bytes.ToArray()));
            Assert.AreEqual(8, read.place);
            Assert.AreEqual(7, read.grid);
        }

        [Test]
        public void WhoCrossedTheLineFirstWinsEvenWithASlowConnection()
        {
            Player near = Enter(1), far = Enter(2);
            StartRace(near, far);
            for (int i = 1; i <= 100; i++, now += 0.1)
            {
                Report(near, i * 0.2f - 0.29f);
                Report(far, i * 0.2f - 0.29f, 2f, 0.2);
                room.Tick(now);
            }
            // Far crosses 0.1 seconds before Near, but the news needs 0.3 seconds.
            double farCrossed = now;
            now = farCrossed + 0.1;
            Report(near, 20.0001f);
            now = farCrossed + 0.3;
            Report(far, 20.0001f, 2f, 0.3);
            Wait(1.0);
            Assert.AreEqual(1, far.seat.sheet.place, $"far {far.seat.sheet.finishedAt}, near {near.seat.sheet.finishedAt}");
            Assert.AreEqual(2, near.seat.sheet.place);
        }

        [Test]
        public void NobodyDrivesFasterThanTheCarCan()
        {
            Player honest = Enter(1), cheat = Enter(2);
            StartRace(honest, cheat);
            int corrected = 0;
            room.CarCorrected += seat => { if (seat == cheat.seat) corrected++; };
            for (int i = 0; i < 40; i++, now += Step)
            {
                Report(honest, honest.way + 2f * (float)Step);
                Report(cheat, cheat.way + 12f * (float)Step);
                room.Tick(now);
            }
            Assert.AreEqual(honest.way, honest.seat.Way, 0.01);
            Assert.Less(cheat.seat.Way, 9f, "2 seconds, and never faster than with a full boost");
            Assert.Greater(corrected, 1);
            Assert.IsFalse(cheat.seat.HasFinished);
        }

        [Test]
        public void AJumpToTheFinishDoesNotCount()
        {
            Player honest = Enter(1), cheat = Enter(2);
            StartRace(honest, cheat);
            Wait(0.5);
            Report(cheat, 20.5f);
            Assert.IsFalse(cheat.seat.HasFinished);
            Assert.AreEqual(-Room.BehindStart, cheat.seat.Way, 0.01);
        }

        [Test]
        public void ABoostIsAllowedAsLongAsTheTankLasts()
        {
            Player player = Enter(1), other = Enter(2);
            StartRace(player, other);
            for (int i = 0; i < 26; i++, now += Step) Report(player, player.way + 3.5f * (float)Step, 3.5f);
            Assert.AreEqual(player.way, player.seat.Way, 0.01, "half a tank of boost at the start");
            float reached = 0f;
            for (int i = 0; i < 80; i++, now += Step)
            {
                Report(player, player.way + 4.2f * (float)Step, 4.2f);
                if (player.seat.Way == player.way) reached = player.way;
                else player.way = player.seat.Way;
            }
            Assert.Less(reached, 26 * Step * 3.5 + 80 * Step * 3.6, "an empty tank doesn't boost");
        }

        [Test]
        public void NoHeadStart()
        {
            Player player = Enter(1), other = Enter(2);
            ToTheStart(player, other);
            Wait(1.0);
            Report(player, 3f);
            Assert.IsTrue(room.CarOf(player.seat, now, out PackedCar car));
            Assert.AreEqual(0f, car.Unpack().way, 0.001);
            Wait(3.0);
            Assert.AreEqual(RoomPhase.Racing, room.Sheet.phase);
            Assert.AreEqual(-Room.BehindStart, player.seat.Way, 0.01);
        }

        [Test]
        public void WhoComesBackHasTheSameSeatAndTheSameMetres()
        {
            Player stays = Enter(1), drops = Enter(2);
            StartRace(stays, drops);
            for (int i = 0; i < 40; i++, now += Step)
            {
                Report(drops, drops.way + 2f * (float)Step);
                Report(stays, stays.way + 1f * (float)Step);
                room.Tick(now);
            }
            float way = drops.seat.Way;
            room.Lose(drops.seat, now);
            Wait(6.0);
            Assert.AreEqual(RoomPhase.Racing, room.Sheet.phase);
            Assert.AreEqual(2, room.Seats.Count);

            Assert.AreEqual(Refusal.None, room.Join(drops.key.ProofFor(room.Sheet.id), drops.seat.sheet.name, PadKind.Xbox, 9, now, out Seat again));
            Assert.AreSame(drops.seat, again);
            Assert.AreEqual(2, room.Seats.Count);
            Assert.AreEqual(9, again.connection);
            Assert.AreEqual(way, again.Way, 0.001);

            // While the connection was away the car drove on. That counts, because it can have come that far.
            Report(drops, way + 11f);
            Assert.AreEqual(way + 11f, again.Way, 0.01);
        }

        [Test]
        public void TheSamePlayerIsNeverThereTwice()
        {
            Player player = Enter(1);
            Assert.AreEqual(Refusal.None, room.Join(player.key.ProofFor(room.Sheet.id), player.seat.sheet.name, PadKind.PlayStation, 5, now, out Seat again));
            Assert.AreSame(player.seat, again);
            Assert.AreEqual(1, room.Seats.Count);
            Assert.AreEqual(5, again.connection, "the new connection takes over from the old one");
        }

        [Test]
        public void OnlyTheRightProofOpensASeat()
        {
            Player player = Enter(1);
            Assert.AreEqual(Refusal.NotAllowed, room.Join(null, default, PadKind.Xbox, 5, now, out _));
            Assert.AreEqual(Refusal.NotAllowed, room.Join(new byte[3], default, PadKind.Xbox, 5, now, out _));
            Assert.AreEqual(Refusal.None, room.Join(player.key.ProofFor(999), default, PadKind.Xbox, 5, now, out Seat other));
            Assert.AreNotEqual(player.seat.Number, other.Number, "the proof for another room is somebody else here");
        }

        [Test]
        public void ARoomHasEightSeats()
        {
            var players = new List<Player>();
            for (int i = 0; i < Room.MostPlayers; i++) players.Add(Enter((ulong)i));
            for (int i = 0; i < players.Count; i++) Assert.AreEqual(i, players[i].seat.Number);
            Assert.AreEqual(Refusal.RoomIsFull, room.Join(new PlayerKey(PlayerKey.NewSecret()).ProofFor(77), default, PadKind.Xbox, 20, now, out _));

            // Somebody who has been away for a while makes room.
            room.Lose(players[3].seat, now);
            Wait(11.0);
            Assert.AreEqual(Refusal.None, room.Join(new PlayerKey(PlayerKey.NewSecret()).ProofFor(77), default, PadKind.Xbox, 20, now, out Seat late));
            Assert.AreEqual(3, late.Number);
        }

        [Test]
        public void ARaceGoesOnWhenSomebodyLeaves()
        {
            Player stays = Enter(1), leaves = Enter(2), drops = Enter(3);
            StartRace(stays, leaves, drops);
            Race(new[] { stays, leaves, drops }, new[] { 1.5f, 1.5f, 1.5f }, 3.0);
            room.Leave(leaves.seat, now);
            room.Lose(drops.seat, now);
            Race(new[] { stays }, new[] { 1.8f });
            Assert.AreEqual(RoomPhase.Results, room.Sheet.phase);
            Assert.AreEqual(1, stays.seat.sheet.place);
            Assert.AreEqual(2, room.Seats.Count, "the one who left is gone, the one who dropped can come back");
        }

        [Test]
        public void ARaceDoesNotWaitForeverForTheLastCar()
        {
            Player winner = Enter(1), sleeper = Enter(2);
            StartRace(winner, sleeper);
            double start = now;
            Race(new[] { winner, sleeper }, new[] { 1.9f, 0f });
            Assert.AreEqual(RoomPhase.Results, room.Sheet.phase);
            Assert.Less(now - start, 45.0);
            Assert.AreEqual(0, sleeper.seat.sheet.place);
        }

        [Test]
        public void WhoComesLateWatchesFirst()
        {
            Player a = Enter(1), b = Enter(2);
            StartRace(a, b);
            Player late = Enter(3);
            Assert.IsFalse(late.seat.sheet.races);
            Race(new[] { a, b }, new[] { 1.9f, 1.8f });
            Assert.AreEqual(RoomPhase.Results, room.Sheet.phase);
            foreach (Player player in new[] { a, b, late }) room.SetReady(player.seat, true);
            Wait(0.1);
            Assert.IsTrue(late.seat.sheet.races);
        }

        [Test]
        public void OneSparkForTheFirstCar()
        {
            Player first = Enter(1), second = Enter(2);
            StartRace(first, second);
            Assert.AreEqual(7, room.SparkCount);
            Race(new[] { first, second }, new[] { 2f, 1.9f }, 1.3);
            int caught = 0;
            room.SparkCaught += (spark, seat) => caught++;
            Assert.IsTrue(room.CatchSpark(first.seat, 0, now));
            Assert.IsFalse(room.CatchSpark(second.seat, 0, now + 0.1), "somebody else has it");
            Assert.IsFalse(room.CatchSpark(second.seat, 6, now), "too far away");
            Assert.IsFalse(room.CatchSpark(second.seat, 99, now));
            Assert.IsFalse(room.CatchSpark(second.seat, -1, now));
            Assert.IsTrue(room.CatchSpark(second.seat, 0, now + 1.5), "it comes back for those behind");
            Assert.AreEqual(2, caught);
        }

        [Test]
        public void OnlyTheLeaderChooses()
        {
            Player leader = Enter(1), other = Enter(2);
            var plan = new RoomPlan { metres = 97, isNight = true };
            Assert.AreEqual(Refusal.NotAllowed, room.SetPlan(other.seat, plan));
            room.SetReady(other.seat, true);
            Assert.AreEqual(Refusal.None, room.SetPlan(leader.seat, plan));
            Assert.AreEqual(100, room.Sheet.plan.metres, "the nearest distance there is");
            Assert.IsFalse(other.seat.sheet.isReady, "with a new plan everybody says ready again");

            room.Leave(leader.seat, now);
            Assert.AreEqual(other.seat.Number, room.Sheet.leader);
            Assert.AreEqual(Refusal.None, room.SetPlan(other.seat, RoomPlan.Usual));
        }

        [Test]
        public void NotReadyStopsTheStart()
        {
            Player a = Enter(1), b = Enter(2);
            room.SetReady(a.seat, true);
            room.SetReady(b.seat, true);
            Wait(1.0);
            Assert.Greater(room.Sheet.phaseEndsAt, now);
            room.SetReady(b.seat, false);
            Wait(5.0);
            Assert.AreEqual(RoomPhase.Lobby, room.Sheet.phase);
            Assert.AreEqual(0.0, room.Sheet.phaseEndsAt, 0.0);
        }

        [Test]
        public void AnEmptyRoomCloses()
        {
            Player player = Enter(1);
            Wait(200.0);
            Assert.IsFalse(room.IsOver);
            room.Lose(player.seat, now);
            Wait(30.0);
            Assert.IsFalse(room.IsOver);
            Wait(40.0);
            Assert.IsTrue(room.IsOver);
        }

        [Test]
        public void AnotherServerGoesOnWithTheRace()
        {
            Player a = Enter(1), b = Enter(2);
            StartRace(a, b);
            Race(new[] { a, b }, new[] { 1.8f, 1.5f }, 4.0);
            byte[] saved = room.Save(now);
            Assert.Less(saved.Length, 200);

            // The first server is gone. Two seconds later another one has the room, and the room's clock went on.
            double left = now - room.Sheet.startsAt;
            double before = now;
            room = Room.Restore(saved, 2.0, out now);
            Assert.IsNotNull(room);
            Assert.AreEqual(before + 2.0, now, 0.001);
            Assert.AreEqual(1, room.Sheet.epoch);
            Assert.AreEqual(RoomPhase.Racing, room.Sheet.phase);
            Assert.AreEqual(left + 2.0, now - room.Sheet.startsAt, 0.001);

            float wayA = a.seat.Way;
            int seatA = a.seat.Number;
            Assert.AreEqual(Refusal.None, room.Join(a.key.ProofFor(77), a.seat.sheet.name, PadKind.Xbox, 11, now, out a.seat));
            Assert.AreEqual(seatA, a.seat.Number);
            Assert.AreEqual(wayA, a.seat.Way, 0.001);
            Assert.AreEqual(Refusal.None, room.Join(b.key.ProofFor(77), b.seat.sheet.name, PadKind.Xbox, 12, now, out b.seat));
            Race(new[] { a, b }, new[] { 1.8f, 1.5f });
            Assert.AreEqual(RoomPhase.Results, room.Sheet.phase);
            Assert.AreEqual(1, a.seat.sheet.place);
            Assert.AreEqual(2, b.seat.sheet.place);
        }

        [Test]
        public void NobodyWaitsForAPlayerWhoSaidGoodbye()
        {
            // The race was on the headset of the first player, who leaves. The second one's headset goes on with it.
            Player a = Enter(1), b = Enter(2);
            StartRace(a, b);
            Race(new[] { a, b }, new[] { 1.8f, 1.5f }, 4.0);
            room = Room.Restore(room.Save(now), 1.0, out now);
            Assert.AreEqual(Refusal.None, room.Join(b.key.ProofFor(77), b.seat.sheet.name, PadKind.Xbox, 12, now, out b.seat));
            Assert.AreEqual(2, room.Sheet.seats.Count);

            // Somebody who is here keeps the seat.
            room.Free(b.seat.Number, now);
            Assert.AreEqual(2, room.Sheet.seats.Count);
            room.Free(a.seat.Number, now);
            Assert.AreEqual(1, room.Sheet.seats.Count);
            Assert.AreEqual(b.seat.Number, room.Sheet.leader);
            Race(new[] { b }, new[] { 1.5f });
            Assert.AreEqual(1, b.seat.sheet.place);
            Assert.AreEqual(RoomPhase.Results, room.Sheet.phase);
        }

        [Test]
        public void NonsenseIsNotARoom()
        {
            Assert.IsNull(Room.Restore(null, 0.0, out _));
            Assert.IsNull(Room.Restore(new byte[] { 1, 2, 3 }, 0.0, out _));
            Enter(1);
            byte[] saved = room.Save(now);
            for (int i = 0; i < 3000; i++)
            {
                var broken = (byte[])saved.Clone();
                Array.Resize(ref broken, dice.Next(broken.Length));
                if (broken.Length > 0) broken[dice.Next(broken.Length)] = (byte)dice.Next(256);
                Assert.DoesNotThrow(() => Room.Restore(broken, 1.0, out _));
            }
        }

        [Test]
        public void RandomPlayersNeverBreakTheRoom()
        {
            var players = new List<Player>();
            for (int step = 0; step < 60000; step++, now += Step)
            {
                room.Tick(now);
                Assert.IsFalse(room.IsOver && room.Seats.Count > 0 && players.Exists(player => player.seat.sheet.isConnected));
                if (room.IsOver)
                {
                    room = new Room(77, 1, RoomPlan.Usual, CarLimits.Usual, now);
                    players.Clear();
                }
                Assert.LessOrEqual(room.Seats.Count, Room.MostPlayers);
                Player one = players.Count > 0 ? players[dice.Next(players.Count)] : null;
                if (one != null && !((List<Seat>)room.Seats).Contains(one.seat))
                {
                    players.Remove(one);
                    one = null;
                }
                switch (dice.Next(one == null ? 1 : 400))
                {
                    case 0:
                        var player = new Player();
                        if (room.Join(player.key.ProofFor(77), PlayerName.Random(dice), PadKind.Other, 1, now, out player.seat) == Refusal.None) players.Add(player);
                        break;
                    case 1: room.Leave(one.seat, now); break;
                    case 2: room.Lose(one.seat, now); break;
                    case 3: case 4: case 5: Assert.AreEqual(Refusal.None, room.Join(one.key.ProofFor(77), one.seat.sheet.name, PadKind.Other, 2, now, out _)); break;
                    case 6: room.SetPlan(one.seat, new RoomPlan { metres = (ushort)dice.Next(400), hasSparks = dice.Next(2) == 0 }); break;
                    case 7: room.StartNow(one.seat, now); break;
                    case 8: case 9: case 10: room.CatchSpark(one.seat, dice.Next(-3, 70), now); break;
                    case 11: if (room.Save(now) is byte[] saved) Assert.IsNotNull(Room.Restore(saved, 0.0, out _)); break;
                    default:
                        foreach (Player each in players)
                        {
                            if (!each.seat.sheet.isConnected) continue;
                            if (dice.Next(40) == 0) room.SetReady(each.seat, dice.Next(8) != 0);
                            if (dice.Next(20) == 0) room.SetOnStart(each.seat, true);
                            if (room.Sheet.phase != RoomPhase.Racing) each.way = -0.3f;
                            Report(each, each.way + (float)dice.NextDouble() * 0.12f, 2f, dice.NextDouble() * 0.2);
                        }
                        break;
                }
                int places = 0;
                foreach (Seat seat in room.Seats)
                {
                    if (!seat.HasFinished) continue;
                    Assert.AreEqual(0, places & 1 << seat.sheet.place, "nobody shares a place");
                    places |= 1 << seat.sheet.place;
                }
            }
        }
    }
}
