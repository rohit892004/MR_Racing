using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>A small sign over another player's car, with the name in the colour of the car.</summary>
    sealed class NameTag
    {
        const float Size = 0.03f;
        const float Height = 0.043f;

        // The sizes are right at this distance. Farther away the sign gets bigger, so it stays readable (metres).
        const float ReadingDistance = 1.3f;

        readonly Sign sign;
        readonly GameLook look;
        readonly Color color;
        string shown;

        public NameTag(Transform parent, GameLook look, Color color)
        {
            this.look = look;
            this.color = color;
            var thing = new GameObject("Name", typeof(MeshFilter), typeof(MeshRenderer), typeof(Sign));
            thing.transform.SetParent(parent, false);
            sign = thing.GetComponent<Sign>();
            sign.SetUp(look);
            sign.Fade(0f);
        }

        public void Write(string text)
        {
            if (shown == text) return;
            shown = text;
            float wide = sign.WidthOf(text, Size) + 0.026f;
            sign.Clear();
            sign.Panel(new Rect(-wide * 0.5f, 0f, wide, Height), 0.011f, look.panel, color, 0.0018f);
            sign.Text(text, new Vector2(0f, Height * 0.5f + Size * 0.32f), Size, color, SignAlign.Middle);
            sign.Apply();
        }

        /// <summary>Puts it over a car, facing the player.</summary>
        public void Place(Vector3 over, Vector3 eyes, float visible)
        {
            Vector3 away = over - eyes;
            if (away.sqrMagnitude < 0.0001f) return;
            sign.transform.SetPositionAndRotation(over, Quaternion.LookRotation(away));
            sign.transform.localScale = Vector3.one * Mathf.Clamp(away.magnitude / ReadingDistance, 0.5f, 3f);
            sign.Fade(visible);
        }

        public void Remove() => Object.Destroy(sign.gameObject);
    }
}
