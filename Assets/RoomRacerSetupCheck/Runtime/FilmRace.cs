// Temporary. Written by Claude to film the game for the trailer. Goes away with the Setup Check folder.
#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using RoomRacer.Online;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Writes down a real race over the internet, as this player sees it: where the cars of the others are in every frame. The film
    /// can then show the same race from other sides and at its own speed.
    /// </summary>
    public sealed class FilmRace : MonoBehaviour
    {
        Func<RoomClient> client;
        Func<RoadRun> run;
        StreamWriter notes;
        bool hasNames;

        public void Begin(Func<RoomClient> client, Func<RoadRun> run)
        {
            this.client = client;
            this.run = run;
            Directory.CreateDirectory("Logs/RoomRacer/film");
            notes = new StreamWriter("Logs/RoomRacer/film/race.txt", false);
        }

        void LateUpdate()
        {
            RoomClient link = client();
            if (notes == null || link == null || link.Sheet == null) return;
            RoomPhase phase = link.Sheet.phase;
            if (phase != RoomPhase.CountDown && phase != RoomPhase.Racing) return;
            float since = (float)(link.RoomTime - link.Sheet.startsAt);
            if (!hasNames)
            {
                hasNames = true;
                notes.WriteLine($"plan {link.Sheet.plan.metres} m, server {link.ServerKind} {link.ServerName}, me {link.MySeat}, ping {link.Ping * 1000.0:0} ms");
                foreach (SeatSheet player in link.Sheet.seats)
                    if (player.number != link.MySeat && player.races) notes.WriteLine($"name {player.number} {player.Label}");
            }
            for (int seat = 0; seat < Room.MostPlayers; seat++)
            {
                if (seat == link.MySeat || !link.Sheet.Find(seat, out SeatSheet player) || !player.races || !link.ShowCar(seat, out CarReport car)) continue;
                notes.WriteLine(string.Format(CultureInfo.InvariantCulture, "car {0} {1:0.0000} {2:0.0000} {3:0.0000} {4:0.0000} {5:0.00} {6:0.00} {7:0.00} {8:0.000} {9:0.000} {10}",
                    seat, since, car.way, car.side, car.height, car.turn, car.nose, car.lean, car.speed, car.steer, (int)car.flags));
            }
            RoadRun own = run();
            if (own != null) notes.WriteLine(string.Format(CultureInfo.InvariantCulture, "own {0:0.0000} {1:0.0000}", since, own.Way));
        }

        void OnDestroy() => notes?.Dispose();
    }
}
#endif
