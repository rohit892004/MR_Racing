using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// Shows everybody else in the room on this player's own road: at the same metres of the race, and while they drive around
    /// for fun at the same part of the lap.
    /// </summary>
    sealed class OtherCars
    {
        // Without news for this long a car rolls out, and then it goes away until there is some again (seconds).
        const double SilentAfter = 1.2;
        const double GoneAfter = 2.6;

        readonly Stage stage;
        readonly RoomClient client;
        readonly OtherCar[] cars = new OtherCar[Room.MostPlayers];
        readonly CarCopy model;

        /// <summary>Make this while the player's own car stands still, and still has its own colour.</summary>
        public OtherCars(Stage stage, RoomClient client)
        {
            this.stage = stage;
            this.client = client;
            model = new CarCopy(stage.Racer.Car, null);
            model.Transform.name = "Model For Other Cars";
            model.Show(false);
        }

        /// <summary>How far a car has come as it is shown now, or null when it isn't there.</summary>
        public float?[] Ways { get; } = new float?[Room.MostPlayers];

        /// <summary>One frame. Without a run, nobody races and only cars that drive for fun are shown.</summary>
        public void Update(RoadRun run, int mySeat)
        {
            TrackPath path = stage.Builder.Path;
            Transform eyes = Camera.main.transform;
            Vector3 own = stage.Racer.Car.gameObject.activeInHierarchy ? stage.Racer.Car.transform.position : Vector3.positiveInfinity;
            float time = Time.deltaTime;
            for (int seat = 0; seat < cars.Length; seat++)
            {
                Ways[seat] = null;
                SeatSheet player = default;
                bool isHere = seat != mySeat && client.Sheet != null && client.Sheet.Find(seat, out player) && path.IsClosed && path.Length > 1f;
                if (!isHere || !client.ShowCar(seat, out CarReport car) || client.SilenceOf(seat) > GoneAfter || car.Has(CarFlags.IsAway) || !car.Has(CarFlags.IsFree) && run == null)
                {
                    cars[seat]?.Hide(time);
                    if (cars[seat] != null && !isHere && !cars[seat].IsShown)
                    {
                        cars[seat].Remove();
                        cars[seat] = null;
                    }
                    continue;
                }
                if (cars[seat] == null) cars[seat] = new OtherCar(model, stage.Look, seat);
                bool isFree = car.Has(CarFlags.IsFree);
                if (!isFree) Ways[seat] = car.way;
                float place = isFree ? Mathf.Repeat(car.way, 1f) * path.Length : run.PlaceOf(car.way);
                bool isLost = !player.isConnected || client.SilenceOf(seat) > SilentAfter;
                string name = isLost ? $"[bars0] {player.Label}" : player.Label;
                cars[seat].Show(car, OnRoad.PoseOf(car, path.Evaluate(place)), name, own, eyes.position, time);
            }
        }

        public void Close()
        {
            for (int seat = 0; seat < cars.Length; seat++)
            {
                cars[seat]?.Remove();
                cars[seat] = null;
                Ways[seat] = null;
            }

            // When the whole game closes, it can already be gone.
            if (model.Transform != null) Object.Destroy(model.Transform.gameObject);
        }
    }
}
