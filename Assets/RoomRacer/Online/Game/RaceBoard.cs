using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// The board over the finish: who is where in the race, with the colour and the gap of every car. It stands in the room,
    /// so the player can look at it, or not.
    /// </summary>
    sealed class RaceBoard
    {
        public struct Row
        {
            public int seat;
            public string name;
            public string right;
            public bool isMine;
            public bool isLost;
        }

        const float Width = 0.4f;
        const float RowHeight = 0.032f;
        const float Size = 0.0225f;
        const float AboveArch = 0.4f;
        const float RedrawEvery = 0.12f;

        // The sizes are right at this distance (metres).
        const float ReadingDistance = 1.7f;

        readonly Sign sign;
        readonly GameLook look;
        float shown;
        float drawnAt = -1f;

        public RaceBoard(GameLook look)
        {
            this.look = look;
            var thing = new GameObject("Race Board", typeof(MeshFilter), typeof(MeshRenderer), typeof(Sign));
            sign = thing.GetComponent<Sign>();
            sign.SetUp(look);
            sign.Fade(0f);
        }

        public void Hide()
        {
            shown = 0f;
            sign.Fade(0f);
        }

        /// <summary>One frame. The rows come in the order of the race.</summary>
        public void Show(IReadOnlyList<Row> rows, Gate finish)
        {
            shown = Mathf.MoveTowards(shown, rows.Count > 1 ? 1f : 0f, Time.deltaTime * 3f);
            sign.Fade(shown);
            if (shown <= 0f) return;
            Transform eyes = Camera.main.transform;
            Vector3 spot = finish.position + finish.up * AboveArch;
            Vector3 away = spot - eyes.position;
            sign.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(away));
            sign.transform.localScale = Vector3.one * Mathf.Clamp(away.magnitude / ReadingDistance, 0.6f, 2f);
            if (Time.time < drawnAt + RedrawEvery) return;
            drawnAt = Time.time;
            Draw(rows);
        }

        void Draw(IReadOnlyList<Row> rows)
        {
            sign.Clear();
            float high = rows.Count * RowHeight + 0.016f;
            sign.Panel(new Rect(-Width * 0.5f, 0f, Width, high), 0.014f, look.panel, look.warm * 0.7f, 0.0018f);
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                float middle = high - 0.008f - RowHeight * (i + 0.5f);
                if (row.isMine) sign.Panel(new Rect(-Width * 0.5f + 0.006f, middle - RowHeight * 0.45f, Width - 0.012f, RowHeight * 0.9f), 0.008f, look.panelLight);
                Color ink = row.isLost ? new Color(look.light.r, look.light.g, look.light.b, 0.4f) : look.light;
                float y = middle + Size * 0.32f;
                sign.Text((i + 1).ToString(), new Vector2(-Width * 0.5f + 0.022f, y), Size, ink, SignAlign.Middle);
                sign.Text("[driver]", new Vector2(-Width * 0.5f + 0.052f, y + 0.0015f), Size * 1.15f, CarColors.Of(row.seat), SignAlign.Middle);
                sign.Text(row.name, new Vector2(-Width * 0.5f + 0.072f, y), Size, ink);
                sign.Text(row.right, new Vector2(Width * 0.5f - 0.016f, y), Size, ink, SignAlign.Right);
            }
            sign.Apply();
        }

        public void Remove()
        {
            if (sign != null) Object.Destroy(sign.gameObject);
        }
    }
}
