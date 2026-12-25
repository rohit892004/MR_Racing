using UnityEngine;

namespace RoomRacer
{
    /// <summary>What the small sign over the car shows during a race.</summary>
    public struct CarSignPage
    {
        public string left;
        public string right;

        /// <summary>The right side blinks red.</summary>
        public bool isUrgent;

        /// <summary>0 to 1.</summary>
        public float boost;
    }

    /// <summary>
    /// Floats over the car, because that is where the player looks. It shows the score and the boost, what Mira says,
    /// and big words like GO.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Sign))]
    [DefaultExecutionOrder(100)]
    [AddComponentMenu("Room Racer/Car Sign")]
    public sealed class CarSign : MonoBehaviour
    {
        const float AboveCar = 0.27f;
        const float Width = 0.27f;
        const float Height = 0.052f;

        // The sizes are right at this distance. Farther away the sign gets bigger, so it stays readable (metres).
        const float ReadingDistance = 1.25f;

        [SerializeField] GameLook look;

        Sign sign;
        Radio radio;
        CarOnTrack racer;
        Transform eyes;
        CarSignPage page;
        bool isWanted;
        float shown;
        float wordsShown;
        Vector3 speed;
        string word;
        Color wordColor;
        float wordStart;
        float wordLasts;
        float wordSize;

        void Awake()
        {
            sign = GetComponent<Sign>();
            sign.SetUp(look);
            sign.Fade(0f);
            radio = FindAnyObjectByType<Radio>();
            racer = FindAnyObjectByType<CarOnTrack>();
        }

        public void Show(CarSignPage newPage)
        {
            page = newPage;
            isWanted = true;
        }

        public void Hide() => isWanted = false;

        /// <summary>Shows what Mira says over the car, also when there is no score.</summary>
        public bool ShowsWords { get; set; }

        /// <summary>A big word over the car, for a moment.</summary>
        public void Shout(string text, Color color, float seconds = 0.9f, float size = 0.09f)
        {
            word = text;
            wordColor = color;
            wordStart = Time.time;
            wordLasts = seconds;
            wordSize = size;
        }

        void LateUpdate()
        {
            if (eyes == null && Camera.main != null) eyes = Camera.main.transform;
            if (racer == null || eyes == null) return;

            bool there = racer.Car.isActiveAndEnabled;
            shown = Mathf.MoveTowards(shown, isWanted && there ? 1f : 0f, Time.deltaTime * 4f);
            bool talks = (isWanted || ShowsWords) && radio != null && radio.Current != null;
            wordsShown = Mathf.MoveTowards(wordsShown, talks && there ? 1f : 0f, Time.deltaTime * 6f);
            bool shouts = Time.time < wordStart + wordLasts;
            sign.Fade(there && (shown > 0f || wordsShown > 0f || shouts) ? 1f : 0f);
            if (!there) return;

            sign.Clear();
            float top = 0f;
            if (shown > 0f) top = DrawScore();
            if (talks && wordsShown > 0f) top = DrawWords(radio.Current, top);
            if (shouts) DrawShout(top);
            sign.Apply();
            Follow();
        }

        float DrawScore()
        {
            sign.Panel(new Rect(-Width * 0.5f, 0f, Width, Height), 0.012f, Faded(look.panel), Faded(look.warm * 0.8f), 0.0014f);
            float y = Height - 0.0105f;
            if (page.left != null) sign.Text(page.left, new Vector2(-Width * 0.5f + 0.012f, y), 0.0265f, Faded(look.light));
            bool blink = page.isUrgent && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
            if (page.right != null) sign.Text(page.right, new Vector2(Width * 0.5f - 0.012f, y), 0.0265f, Faded(blink ? look.danger : look.light), SignAlign.Right);

            var bar = new Rect(-Width * 0.5f + 0.03f, 0.0085f, Width - 0.042f, 0.007f);
            sign.Text("[spark]", new Vector2(-Width * 0.5f + 0.012f, 0.0185f), 0.0175f, Faded(look.warm));
            sign.Bar(bar, page.boost, Faded(Color.Lerp(look.danger, look.warm, page.boost * 3f)), Faded(look.panelLight));
            return Height;
        }

        float DrawWords(Line line, float bottom)
        {
            const float Wide = 0.4f;
            const float Size = 0.024f;
            Color color = line.speaker == Speaker.Mira ? look.good : look.rival;
            float high = 0.022f + sign.LinesIn(line.text, Size, Wide - 0.03f) * Size * 1.12f;
            float y = bottom + 0.008f;
            sign.Panel(new Rect(-Wide * 0.5f, y, Wide, high), 0.012f, Faded(look.panel, wordsShown), Faded(color * 0.7f, wordsShown), 0.0014f);
            sign.Text(line.text, new Vector2(0f, y + high - 0.013f), Size, Faded(look.light, wordsShown), SignAlign.Middle, Wide - 0.03f);
            return y + high;
        }

        void DrawShout(float bottom)
        {
            float t = (Time.time - wordStart) / wordLasts;
            float pop = t < 0.18f ? Mathf.Lerp(0.4f, 1.15f, t / 0.18f) : Mathf.Lerp(1.15f, 1f, (t - 0.18f) / 0.12f);
            Color color = wordColor;
            color.a = 1f - Mathf.InverseLerp(0.7f, 1f, t);
            float size = wordSize * pop;
            float y = bottom + 0.02f + size + 0.03f * t;
            sign.Text(word, new Vector2(0.0025f, y - 0.0025f), size, new Color(look.panel.r, look.panel.g, look.panel.b, color.a * 0.8f), SignAlign.Middle);
            sign.Text(word, new Vector2(0f, y), size, color, SignAlign.Middle);
        }

        Color Faded(Color color) => Faded(color, shown);

        static Color Faded(Color color, float strength)
        {
            color.a *= strength;
            return color;
        }

        void Follow()
        {
            // A car in the hand is small, and close to the eyes.
            float size = racer.Car.transform.localScale.y;
            Vector3 spot = racer.Car.transform.position + Vector3.up * (AboveCar * Mathf.Lerp(0.3f, 1f, size));
            bool isFar = (transform.position - spot).sqrMagnitude > 1f;
            transform.position = isFar ? spot : Vector3.SmoothDamp(transform.position, spot, ref speed, 0.07f);
            Vector3 away = transform.position - eyes.position;
            transform.rotation = Quaternion.LookRotation(away);
            transform.localScale = Vector3.one * Mathf.Clamp(away.magnitude / ReadingDistance, 0.35f, 3f);
        }
    }
}
