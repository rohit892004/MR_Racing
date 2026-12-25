using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>The balls that mark the placed points.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Point Markers")]
    public sealed class PointMarkers : MonoBehaviour
    {
        const float HighlightScale = 1.5f;

        [SerializeField] GameObject ballPrefab;

        readonly List<Transform> balls = new List<Transform>();

        /// <summary>Puts a ball at each position. The highlighted one is drawn bigger; pass -1 for none.</summary>
        public void Show(IReadOnlyList<Vector3> positions, int highlighted)
        {
            while (balls.Count < positions.Count) balls.Add(Instantiate(ballPrefab, transform).transform);

            for (int i = 0; i < balls.Count; i++)
            {
                bool used = i < positions.Count;
                if (balls[i].gameObject.activeSelf != used) balls[i].gameObject.SetActive(used);
                if (!used) continue;
                balls[i].position = positions[i];
                balls[i].localScale = ballPrefab.transform.localScale * (i == highlighted ? HighlightScale : 1f);
            }
        }
    }
}
