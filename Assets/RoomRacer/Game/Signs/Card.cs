using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>One line in a table on the card, like a player in the lobby.</summary>
    public struct CardRow
    {
        public string left;
        public string right;

        /// <summary>A helmet in this colour stands in front. See-through means no helmet.</summary>
        public Color mark;

        /// <summary>The player's own line.</summary>
        public bool isMine;

        /// <summary>Not really here, for example because the connection broke.</summary>
        public bool isFaint;

        /// <summary>Shows a bar on the right: 0 is empty and 1 is full. Below zero it goes to the left. Null for no bar.</summary>
        public float? level;
        public bool goesBothWays;
    }

    /// <summary>What the big card shows. Leave out what you don't need.</summary>
    public sealed class CardPage
    {
        /// <summary>Somebody talks. The rest of the page is not used then.</summary>
        public Line line;

        public string small;
        public string title;
        public bool isLogo;
        public int stars = -1;
        public string text;
        public CardRow[] rows = new CardRow[0];
        public string[] items = new string[0];

        /// <summary>Stands at the right end of each item, like a value that can be changed. Null for none.</summary>
        public string[] details;

        /// <summary>With more than one, the items are small keys beside each other.</summary>
        public int columns = 1;
        public int selected;
        public string footer;

        /// <summary>Whoever steps on the gas doesn't want to read any more. That chooses the first item.</summary>
        public bool goesWithGas;
    }

    /// <summary>
    /// The card in front of the player: the story, the menus and the results. It stays where it is while the player
    /// looks around a little, and comes along when they turn away.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Sign))]
    [DefaultExecutionOrder(100)]
    [AddComponentMenu("Room Racer/Card")]
    public sealed class Card : MonoBehaviour
    {
        // Sizes are in metres, for a card at this distance.
        const float Distance = 1.3f;
        const float Nearest = 0.55f;
        const float Width = 0.7f;
        const float Edge = 0.03f;
        const float Radius = 0.022f;
        const float RowHeight = 0.052f;
        const float TableRowHeight = 0.04f;
        const float KeyHeight = 0.062f;

        // A bit lower than straight ahead, so it doesn't hang in front of the room (degrees).
        const float LookDown = 17f;

        // Turning farther than this makes the card come along (degrees).
        const float StaysWithin = 27f;

        // While the player draws, the card is out of the way on the left (degrees), and smaller.
        const float Aside = 27f;
        const float AsideSize = 0.85f;
        const float AboveCard = 0.02f;

        [SerializeField] GameLook look;

        Sign sign;
        Radio radio;
        Transform eyes;
        TrackBuilder builder;
        CardPage page;
        float shown;
        float turn;
        float turnSpeed;
        bool isComing;
        float height;
        float distance = Distance;
        Vector3 speed;
        bool isPlaced;
        readonly List<Rect> itemAreas = new List<Rect>();
        Vector2 pointer;
        int pointedInFrame = -10;

        void Awake()
        {
            sign = GetComponent<Sign>();
            sign.SetUp(look);
            sign.Fade(0f);
            radio = FindAnyObjectByType<Radio>();
            builder = FindAnyObjectByType<TrackBuilder>();
        }

        /// <summary>Out of the way, for when the player needs to see the floor.</summary>
        public bool IsAside { get; set; }

        public CardPage Page => page;

        /// <summary>Somebody points at the card in this frame, at this place in the room.</summary>
        public bool IsPointedAt => Time.frameCount - pointedInFrame < 2;
        public Vector3 Pointer => transform.TransformPoint(pointer);

        public void Show(CardPage newPage) => page = newPage;
        public void Hide() => page = null;

        /// <summary>The middle of a sign that is this tall and stands right above the card, or null while there is no card.</summary>
        public Vector3? PlaceAbove(float tall) => page == null || !isPlaced ? (Vector3?)null : transform.TransformPoint(new Vector3(0f, (height + tall) * 0.5f + AboveCard, 0f));

        /// <summary>The item that this ray points at, or -1.</summary>
        public int ItemAt(Ray ray)
        {
            if (page == null || !isPlaced || shown < 0.5f) return -1;
            Vector3 from = transform.InverseTransformPoint(ray.origin);
            Vector3 way = transform.InverseTransformDirection(ray.direction);
            if (from.z >= 0f || way.z < 0.05f) return -1;
            Vector3 spot = from - way * (from.z / way.z);
            if (Mathf.Abs(spot.x) > Width * 0.5f || Mathf.Abs(spot.y) > height * 0.5f) return -1;
            pointer = spot;
            pointedInFrame = Time.frameCount;
            for (int i = 0; i < itemAreas.Count && i < page.items.Length; i++)
                if (itemAreas[i].Contains(spot)) return i;
            return -1;
        }

        void LateUpdate()
        {
            if (eyes == null)
            {
                Camera camera = Camera.main;
                if (camera == null) return;
                eyes = camera.transform;
            }

            CardPage now = page;
            shown = Mathf.MoveTowards(shown, now != null ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            sign.Fade(shown);
            if (now != null)
            {
                sign.Clear();
                if (now.line != null) DrawLine(now.line);
                else DrawPage(now);
                sign.Apply();
            }
            if (shown > 0f) Follow();
            else isPlaced = false;
        }

        void DrawLine(Line line)
        {
            const float Height = 0.235f;
            const float Picture = 0.15f;
            Color color = line.speaker == Speaker.Mira ? look.good : look.rival;
            sign.Panel(new Rect(-Width * 0.5f, -Height * 0.5f, Width, Height), Radius, look.panel, color * 0.75f, 0.0022f);

            // The driver's helmet, and bars that move with the voice.
            float left = -Width * 0.5f + Edge;
            float top = Height * 0.5f - Edge;
            sign.Panel(new Rect(left, top - Picture, Picture, Picture), Radius * 0.7f, look.panelLight);
            float shake = line.speaker == Speaker.Echo ? 0.006f * Mathf.Sin(Time.unscaledTime * 47f) : 0f;
            if (line.speaker == Speaker.Echo) DrawIcon("[driver]", new Vector2(left + Picture * 0.5f - shake * 2f, top - Picture * 0.5f), 0.14f, new Color(look.danger.r, look.danger.g, look.danger.b, 0.5f));
            DrawIcon("[driver]", new Vector2(left + Picture * 0.5f + shake, top - Picture * 0.5f), 0.14f, color);
            float loud = radio != null ? radio.Loudness : 0f;
            for (int i = 0; i < 9; i++)
            {
                float wave = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(i * 1.7f + Time.unscaledTime * 11f));
                float tall = 0.004f + 0.022f * loud * wave;
                sign.Panel(new Rect(left + 0.006f + i * 0.0158f, top - Picture - 0.013f - tall * 0.5f, 0.009f, tall), 0.002f, color);
            }

            float x = left + Picture + Edge;
            float width = Width * 0.5f - Edge - x;
            float y = sign.Text(line.speaker == Speaker.Mira ? "MIRA" : "ECHO", new Vector2(x, top), 0.026f, color);

            // The letters come a little faster than the voice, so they are easy to read along with.
            float progress = radio != null && radio.Current == line ? radio.Progress * 1.35f + 0.03f : 1f;
            int letters = Mathf.CeilToInt(line.text.Length * progress);
            sign.Text(line.text, new Vector2(x, y - 0.006f), 0.0335f, look.light, SignAlign.Left, width, letters);
            sign.Text("[B] Skip", new Vector2(Width * 0.5f - Edge, -Height * 0.5f + 0.027f), 0.02f, new Color(look.light.r, look.light.g, look.light.b, 0.5f), SignAlign.Right);
        }

        void DrawIcon(string icon, Vector2 middle, float size, Color color) =>
            sign.Text(icon, middle + new Vector2(0f, size * 0.33f), size, color, SignAlign.Middle);

        void DrawPage(CardPage now)
        {
            // The first time only to see how high it gets.
            height = Flow(now, 0f) + Edge;
            sign.Clear();
            sign.Panel(new Rect(-Width * 0.5f, -height * 0.5f, Width, height), Radius, look.panel, look.warm * 0.85f, 0.0022f);
            Flow(now, height * 0.5f);
            if (IsPointedAt) sign.Panel(new Rect(pointer.x - 0.006f, pointer.y - 0.006f, 0.012f, 0.012f), 0.006f, look.light);
        }

        // Writes everything from the top down. Returns how much height that took.
        float Flow(CardPage now, float top)
        {
            float y = top - Edge;
            if (!string.IsNullOrEmpty(now.small)) y = sign.Text(now.small, new Vector2(0f, y), 0.025f, look.good, SignAlign.Middle) - 0.004f;
            if (!string.IsNullOrEmpty(now.title)) y = sign.Text(now.title, new Vector2(0f, y), now.isLogo ? 0.105f : 0.06f, look.warm, SignAlign.Middle) - (now.isLogo ? -0.012f : 0.004f);
            if (now.stars >= 0)
            {
                string stars = "";
                for (int i = 0; i < 3; i++) stars += i < now.stars ? "<warm>[star]<> " : "[no star] ";
                y = sign.Text(stars.TrimEnd(), new Vector2(0f, y), 0.055f, new Color(look.light.r, look.light.g, look.light.b, 0.35f), SignAlign.Middle) - 0.004f;
            }
            if (!string.IsNullOrEmpty(now.text)) y = sign.Text(now.text, new Vector2(0f, y), 0.031f, look.light, SignAlign.Middle, Width - Edge * 2f) - 0.006f;

            foreach (CardRow row in now.rows) y = DrawRow(row, y);
            if (now.rows.Length > 0) y -= 0.008f;
            itemAreas.Clear();
            y = now.columns > 1 ? DrawKeys(now, y) : DrawItems(now, y);
            if (now.items.Length > 0) y -= 0.004f;
            if (!string.IsNullOrEmpty(now.footer)) y = sign.Text(now.footer, new Vector2(0f, y - 0.002f), 0.0235f, new Color(look.light.r, look.light.g, look.light.b, 0.65f), SignAlign.Middle, Width - Edge * 2f);
            return top - y;
        }

        float DrawRow(CardRow row, float y)
        {
            var area = new Rect(-Width * 0.5f + Edge, y - TableRowHeight + 0.004f, Width - Edge * 2f, TableRowHeight - 0.004f);
            sign.Panel(area, 0.009f, Faded(look.panelLight, row.isMine ? 1f : 0.45f));
            float strength = row.isFaint ? 0.4f : 1f;
            float x = area.x + 0.012f;
            if (row.mark.a > 0f)
            {
                DrawIcon("[driver]", new Vector2(x + 0.013f, area.center.y), 0.036f, Faded(row.mark, strength));
                x += 0.036f;
            }
            if (row.left != null) sign.Text(row.left, new Vector2(x, area.center.y + 0.0088f), 0.0275f, Faded(look.light, strength));
            float right = area.xMax - 0.012f;
            if (row.level.HasValue)
            {
                DrawLevel(new Rect(right - 0.2f, area.center.y - 0.006f, 0.2f, 0.012f), row.level.Value, row.goesBothWays);
                right -= 0.215f;
            }
            if (row.right != null) sign.Text(row.right, new Vector2(right, area.center.y + 0.0083f), 0.026f, Faded(look.light, strength), SignAlign.Right);
            return y - TableRowHeight;
        }

        void DrawLevel(Rect bar, float level, bool goesBothWays)
        {
            sign.Panel(bar, 0.006f, Faded(look.panel, 0.9f));
            level = Mathf.Clamp(level, goesBothWays ? -1f : 0f, 1f);
            float from = goesBothWays ? bar.center.x : bar.x;
            float wide = level * bar.width * (goesBothWays ? 0.5f : 1f);
            if (Mathf.Abs(wide) > 0.002f) sign.Panel(new Rect(Mathf.Min(from, from + wide), bar.y, Mathf.Abs(wide), bar.height), 0.006f, look.warm);
            if (goesBothWays) sign.Panel(new Rect(from - 0.0015f, bar.y - 0.003f, 0.003f, bar.height + 0.006f), 0.001f, look.light);
        }

        float DrawItems(CardPage now, float y)
        {
            for (int i = 0; i < now.items.Length; i++)
            {
                bool chosen = i == now.selected;
                var row = new Rect(-Width * 0.5f + Edge, y - RowHeight + 0.006f, Width - Edge * 2f, RowHeight - 0.006f);
                itemAreas.Add(new Rect(row.x, row.y - 0.003f, row.width, RowHeight));
                if (chosen) sign.Panel(row, 0.012f, look.warm);
                Color ink = chosen ? new Color(look.panel.r, look.panel.g, look.panel.b, 1f) : look.light;
                sign.Text(now.items[i], new Vector2(row.x + 0.018f, row.center.y + 0.0105f), 0.0325f, ink);
                if (chosen) sign.Text("[A]", new Vector2(row.xMax - 0.014f, row.center.y + 0.0115f), 0.034f, ink, SignAlign.Right);
                if (now.details != null && i < now.details.Length && now.details[i] != null)
                    sign.Text(now.details[i], new Vector2(row.xMax - 0.056f, row.center.y + 0.009f), 0.028f, chosen ? ink : Faded(ink, 0.75f), SignAlign.Right);
                y -= RowHeight;
            }
            return y;
        }

        float DrawKeys(CardPage now, float y)
        {
            float wide = (Width - Edge * 2f) / now.columns;
            for (int i = 0; i < now.items.Length; i++)
            {
                bool chosen = i == now.selected;
                var key = new Rect(-Width * 0.5f + Edge + wide * (i % now.columns), y - KeyHeight * (i / now.columns + 1), wide, KeyHeight);
                itemAreas.Add(key);
                var face = new Rect(key.x + 0.004f, key.y + 0.004f, key.width - 0.008f, key.height - 0.008f);
                sign.Panel(face, 0.012f, chosen ? look.warm : Faded(look.panelLight, 0.7f));
                Color ink = chosen ? new Color(look.panel.r, look.panel.g, look.panel.b, 1f) : look.light;
                sign.Text(now.items[i], new Vector2(face.center.x, face.center.y + 0.0115f), 0.036f, ink, SignAlign.Middle);
            }
            return y - KeyHeight * ((now.items.Length + now.columns - 1) / now.columns);
        }

        static Color Faded(Color color, float strength)
        {
            color.a *= strength;
            return color;
        }

        void Follow()
        {
            float time = Time.unscaledDeltaTime;
            float head = Quaternion.LookRotation(Vector3.ProjectOnPlane(eyes.forward + eyes.up * 0.001f, Vector3.up)).eulerAngles.y - (IsAside ? Aside : 0f);
            float apart = Mathf.Abs(Mathf.DeltaAngle(turn, head));
            if (!isPlaced) turn = head;
            if (apart > StaysWithin) isComing = true;
            if (apart < 3f) isComing = false;
            if (isComing) turn = Mathf.SmoothDampAngle(turn, head, ref turnSpeed, 0.3f, float.PositiveInfinity, time);

            // Closer when a wall or a cupboard is in the way.
            Vector3 aim = Quaternion.Euler(LookDown, turn, 0f) * Vector3.forward;
            float free = builder != null ? builder.SeeAlong(new Ray(eyes.position, aim), Distance) : Distance;
            if (free < Distance) free = Mathf.Max(Nearest, free - 0.05f);
            distance = isPlaced ? Mathf.Lerp(distance, free, 1f - Mathf.Exp(-5f * time)) : free;

            Vector3 spot = eyes.position + aim * distance;
            transform.position = isPlaced ? Vector3.SmoothDamp(transform.position, spot, ref speed, 0.16f, float.PositiveInfinity, time) : spot;
            transform.rotation = Quaternion.LookRotation(transform.position - eyes.position);
            float grow = 1f - (1f - shown) * (1f - shown);
            transform.localScale = Vector3.one * (distance / Distance * Mathf.Lerp(0.85f, 1f, grow) * (IsAside ? AsideSize : 1f));
            isPlaced = true;
        }
    }
}
