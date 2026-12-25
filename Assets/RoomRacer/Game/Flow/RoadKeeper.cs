using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Remembers the last closed road of a room, so it is there again tomorrow. The points are kept as seen from one
    /// fixed thing in the room, because the headset can start counting from another spot each time.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Road Keeper")]
    public sealed class RoadKeeper : MonoBehaviour
    {
        [Serializable]
        sealed class Road
        {
            public List<Vector3> points = new List<Vector3>();
        }

        TrackBuilder builder;
        string room;
        Transform fixedThing;
        string saved = "";

        /// <summary>A short name for the road that is there now. Another road has another name.</summary>
        public string RoadName { get; private set; } = "none";

        void Awake()
        {
            builder = FindAnyObjectByType<TrackBuilder>();
            if (builder != null) builder.TrackChanged += OnTrackChanged;
        }

        void OnDestroy()
        {
            if (builder != null) builder.TrackChanged -= OnTrackChanged;
        }

        /// <summary>Call this once it is clear which room this is. Brings back its road, unless there already is one.</summary>
        public void EnterRoom(string name, Transform thing)
        {
            room = name;
            fixedThing = thing;
            if (builder == null || builder.Layout.Points.Count > 0) return;

            saved = Progress.Road(room);
            if (saved.Length == 0) return;
            Road road = JsonUtility.FromJson<Road>(saved);
            if (road == null || road.points.Count < 3) return;
            for (int i = 0; i < road.points.Count; i++) road.points[i] = ToRoom(road.points[i]);
            builder.Layout.Set(road.points, true);
        }

        void OnTrackChanged()
        {
            RoadName = NameOf(builder.Path);
            if (room == null || !builder.Layout.IsClosed || builder.IsDragging) return;

            var road = new Road();
            foreach (Vector3 point in builder.Layout.Points) road.points.Add(FromRoom(point));
            string text = JsonUtility.ToJson(road);
            if (text == saved) return;
            saved = text;
            Progress.SetRoad(room, text);
        }

        // Without a fixed thing, for example in the test room, the points stay as they are.
        Vector3 ToRoom(Vector3 point) => fixedThing != null ? fixedThing.TransformPoint(point) : point;
        Vector3 FromRoom(Vector3 point) => fixedThing != null ? fixedThing.InverseTransformPoint(point) : point;

        // The length and the number of points, in whole centimetres: small differences between days don't matter.
        static string NameOf(TrackPath path) =>
            path.IsClosed ? $"{path.Samples[path.Samples.Count - 1].segment + 1}-{Mathf.RoundToInt(path.Length * 10f)}" : "none";
    }
}
