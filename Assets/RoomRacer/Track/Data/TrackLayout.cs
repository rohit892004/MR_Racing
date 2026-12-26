using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The points the player placed, and whether the loop is closed. This is all you need to save a track.
    /// </summary>
    public sealed class TrackLayout
    {
        const int PointsNeededToClose = 3;

        readonly List<Vector3> points = new List<Vector3>();

        public IReadOnlyList<Vector3> Points => points;
        public bool IsClosed { get; private set; }
        public bool CanClose => !IsClosed && points.Count >= PointsNeededToClose;

        public event Action Changed;

        public bool Add(Vector3 point)
        {
            if (IsClosed) return false;
            points.Add(point);
            Changed?.Invoke();
            return true;
        }

        public void Move(int index, Vector3 point)
        {
            if (points[index] == point) return;
            points[index] = point;
            Changed?.Invoke();
        }

        public bool Close()
        {
            if (!CanClose) return false;
            IsClosed = true;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Closes the loop without this ball, because it lies on another one. False when too few would be left.</summary>
        public bool CloseWithout(int index)
        {
            if (IsClosed || points.Count <= PointsNeededToClose) return false;
            points.RemoveAt(index);
            IsClosed = true;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Opens a closed loop first; after that, removes the last point.</summary>
        public bool Undo()
        {
            if (IsClosed) IsClosed = false;
            else if (points.Count > 0) points.RemoveAt(points.Count - 1);
            else return false;
            Changed?.Invoke();
            return true;
        }

        public void Clear() => Set(Array.Empty<Vector3>(), false);

        /// <summary>Replaces the whole track, for example with a saved one.</summary>
        public void Set(IEnumerable<Vector3> newPoints, bool closed)
        {
            points.Clear();
            points.AddRange(newPoints);
            IsClosed = closed && points.Count >= PointsNeededToClose;
            Changed?.Invoke();
        }
    }
}
