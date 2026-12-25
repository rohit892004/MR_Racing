using UnityEngine;

namespace RoomRacer
{
    /// <summary>The thin line from the controller and the dot where it lands.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Track Pointer")]
    public sealed class TrackPointer : MonoBehaviour
    {
        // High enough that the road doesn't cover the dot.
        const float DotHeight = 0.02f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] LineRenderer line;
        [SerializeField] Renderer dot;
        [SerializeField] Color canPlace = Color.white;
        [SerializeField] Color cannotPlace = new Color(1f, 0.25f, 0.2f);

        MaterialPropertyBlock tint;

        public void Show(Vector3 from, Vector3 to, Vector3 surfaceUp, bool allowed, bool drawLine)
        {
            if (tint == null) tint = new MaterialPropertyBlock();
            tint.SetColor(BaseColor, allowed ? canPlace : cannotPlace);

            dot.enabled = true;
            dot.SetPropertyBlock(tint);
            dot.transform.SetPositionAndRotation(to + surfaceUp * DotHeight, Quaternion.FromToRotation(Vector3.up, surfaceUp));

            line.enabled = drawLine;
            if (!drawLine) return;
            line.SetPropertyBlock(tint);
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        public void Hide()
        {
            dot.enabled = false;
            line.enabled = false;
        }
    }
}
