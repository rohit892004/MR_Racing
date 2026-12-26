using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Tells the player which controller the game has found, and what its buttons do. It comes up for a few seconds when somebody
    /// switches one on or takes another one, and it stays while there is nothing to drive with.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Sign))]
    [DefaultExecutionOrder(105)]
    [AddComponentMenu("Room Racer/Controller Sign")]
    public sealed class PadSign : MonoBehaviour
    {
        const float Lasts = 5.5f;

        // Who changes back and forth doesn't want to read the same again so soon (seconds).
        const float SameAgainAfter = 90f;

        // One that was off for this long is announced again (seconds).
        const float WasOff = 3f;

        // Without anything to drive with, the sign waits a moment. Controllers need some time to wake up (seconds).
        const float Patience = 2.5f;

        const float Distance = 1.15f;

        // Over the place where the player looks, so it doesn't hide the car (degrees). It stands above the card when there is one.
        const float Higher = 18f;
        const float Edge = 0.02f;
        const float NameSize = 0.031f;
        const float KeySize = 0.0225f;
        const float SmallSize = 0.0185f;
        const float WidestText = 0.5f;

        [SerializeField] GameLook look;

        readonly Dictionary<string, float> toldAt = new Dictionary<string, float>();
        readonly Dictionary<string, float> seenAt = new Dictionary<string, float>();
        Sign sign;
        Card card;
        Transform eyes;
        string more;
        float height;
        string current;
        float showsUntil;
        float shown;
        float missingSince = float.PositiveInfinity;
        Vector3 speed;

        /// <summary>The player should drive now, and needs something for that.</summary>
        public bool IsNeeded { get; set; }

        /// <summary>For the page about controllers. That shows the same already.</summary>
        public static bool IsQuiet { get; set; }

        /// <summary>Shows the buttons again, with one more line below them.</summary>
        public void Announce(string line)
        {
            more = line;
            showsUntil = Time.unscaledTime + Lasts;
        }

        void Awake()
        {
            sign = GetComponent<Sign>();
            sign.SetUp(look);
            sign.Fade(0f);
            card = FindAnyObjectByType<Card>();
            IsQuiet = false;
        }

        // The Quest controllers fall asleep one by one, and are still the same ones.
        static string KeyOf(CarInput input) => input.Kind == InputKind.QuestControllers ? "quest" : input.Name;

        void LateUpdate()
        {
            if (eyes == null && Camera.main != null) eyes = Camera.main.transform;
            if (eyes == null) return;

            CarInput now = InHands.Now;
            float time = Time.unscaledTime;
            string key = now == null ? null : KeyOf(now);
            bool wasOff = key != null && seenAt.TryGetValue(key, out float seen) && time > seen + WasOff;
            foreach (CarInput one in InHands.There) seenAt[KeyOf(one)] = time;
            if (key != current)
            {
                current = key;
                bool isNews = key != null && (wasOff || !toldAt.TryGetValue(key, out float told) || time > told + SameAgainAfter);
                if (isNews && !IsQuiet)
                {
                    toldAt[key] = time;
                    showsUntil = time + Lasts;
                    more = null;
                    Sounds.Play(Sound.Point);
                }
            }

            if (now != null || !IsNeeded) missingSince = float.PositiveInfinity;
            else if (float.IsPositiveInfinity(missingSince)) missingSince = time;
            bool isMissing = time > missingSince + Patience;
            bool wanted = isMissing || now != null && time < showsUntil && !IsQuiet;
            shown = Mathf.MoveTowards(shown, wanted ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            sign.Fade(shown);
            if (shown <= 0f)
            {
                speed = Vector3.zero;
                return;
            }
            if (wanted) Draw(now);
            Follow(shown < 0.1f);
        }

        void Draw(CarInput now)
        {
            string small = now == null ? "Nothing to drive with" : more == null ? "<good>[check]<> Found" : "You drive with";
            string name = now == null ? "Switch on a gamepad or a joystick" : $"{PadMenu.Icon(now.Kind)} {now.Name}";
            string keys = now == null ? "or take your Quest controllers. The game finds them by itself." : more == null ? PadMenu.Keys() : $"{PadMenu.Keys()}\n{more}";
            float width = Mathf.Min(Mathf.Max(sign.WidthOf(name, NameSize), WidthOfLines(keys), 0.24f), WidestText);
            int lines = 0;
            foreach (string line in keys.Split('\n')) lines += sign.LinesIn(line, KeySize, width);
            height = Edge * 2f + SmallSize * 1.45f + NameSize * 1.4f + lines * KeySize * 1.25f;

            sign.Clear();
            sign.Panel(new Rect(-width * 0.5f - Edge, -height * 0.5f, width + Edge * 2f, height), 0.016f, look.panel, (now == null ? look.danger : look.good) * 0.8f, 0.0016f);
            float y = height * 0.5f - Edge;
            sign.Text(small, new Vector2(0f, y), SmallSize, look.light * 0.85f, SignAlign.Middle);
            y -= SmallSize * 1.45f;
            sign.Text(name, new Vector2(0f, y), NameSize, now == null ? look.light : look.warm, SignAlign.Middle, width);
            y -= NameSize * 1.4f;
            foreach (string line in keys.Split('\n'))
            {
                sign.Text(line, new Vector2(0f, y), KeySize, look.light, SignAlign.Middle, width);
                y -= sign.LinesIn(line, KeySize, width) * KeySize * 1.25f;
            }
            sign.Apply();
        }

        float WidthOfLines(string text)
        {
            float widest = 0f;
            foreach (string line in text.Split('\n')) widest = Mathf.Max(widest, sign.WidthOf(line, KeySize));
            return widest;
        }

        void Follow(bool atOnce)
        {
            Vector3? above = card != null ? card.PlaceAbove(height) : null;
            Vector3 spot = above ?? OverTheGaze();
            float size = above != null ? card.transform.localScale.x : 1f;
            transform.position = atOnce ? spot : Vector3.SmoothDamp(transform.position, spot, ref speed, 0.2f, float.PositiveInfinity, Time.unscaledDeltaTime);
            transform.rotation = above != null ? card.transform.rotation : Quaternion.LookRotation(transform.position - eyes.position);
            transform.localScale = Vector3.one * (atOnce ? size : Mathf.Lerp(transform.localScale.x, size, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime)));
        }

        Vector3 OverTheGaze()
        {
            Vector3 ahead = eyes.forward;
            float up = Mathf.Asin(Mathf.Clamp(ahead.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 level = Vector3.ProjectOnPlane(ahead, Vector3.up);
            if (level.sqrMagnitude < 0.0001f) level = Vector3.ProjectOnPlane(eyes.up, Vector3.up);
            Quaternion way = Quaternion.LookRotation(level.normalized) * Quaternion.Euler(-Mathf.Min(up + Higher, 60f), 0f, 0f);
            return eyes.position + way * Vector3.forward * Distance;
        }
    }
}
