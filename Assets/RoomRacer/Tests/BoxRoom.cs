using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>A rectangular room with boxes in it. The floor is at height 0.</summary>
    sealed class BoxRoom : ISurfaceProbe
    {
        public Rect walls = new Rect(-3f, -3f, 6f, 6f);
        public readonly List<(Rect place, float height)> things = new List<(Rect, float)>();

        public bool TryGetHeight(Vector3 spot, float above, float below, out float height)
        {
            height = 0f;
            var from = new Vector2(spot.x, spot.z);
            if (!walls.Contains(from)) return false;
            foreach ((Rect place, float tall) in things)
                if (place.Contains(from) && tall <= spot.y + above) height = Mathf.Max(height, tall);
            return height >= spot.y - below;
        }

        public bool HasCeiling(Vector3 spot, float clearance) => false;

        public bool IsBlocked(Vector3 centre, float radius)
        {
            bool isInside = centre.x > walls.xMin + radius && centre.x < walls.xMax - radius && centre.z > walls.yMin + radius && centre.z < walls.yMax - radius;
            foreach ((Rect place, float tall) in things)
            {
                var near = new Vector3(Mathf.Clamp(centre.x, place.xMin, place.xMax), Mathf.Clamp(centre.y, 0f, tall), Mathf.Clamp(centre.z, place.yMin, place.yMax));
                if (Vector3.Distance(near, centre) < radius) return true;
            }
            return !isInside;
        }
    }
}
