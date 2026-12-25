using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// From this room to any road, and back. The network only knows where a car is on its road, because every player has
    /// another room and another road.
    /// </summary>
    public static class OnRoad
    {
        static Quaternion Along(TrackSample road) => Quaternion.LookRotation(road.forward, road.up);

        /// <summary>Where a car is, as seen from this spot of the road. How far it has come is not known here.</summary>
        public static CarReport Describe(Vector3 position, Quaternion rotation, TrackSample road)
        {
            Vector3 offset = position - road.position;
            Vector3 turned = (Quaternion.Inverse(Along(road)) * rotation).eulerAngles;
            return new CarReport
            {
                side = Vector3.Dot(offset, road.right) / Mathf.Max(road.half, 0.05f),
                height = Vector3.Dot(offset, road.up),
                turn = CarReport.Wrap(turned.y),
                nose = CarReport.Wrap(turned.x),
                lean = CarReport.Wrap(turned.z),
            };
        }

        /// <summary>Where to show a car at this spot of this road.</summary>
        public static Pose PoseOf(in CarReport car, TrackSample road) => new Pose(
            road.position + road.right * (car.side * road.half) + road.up * car.height,
            Along(road) * Quaternion.Euler(car.nose, car.turn, car.lean));
    }
}
