using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Reads every Menu Input next to it, once each frame.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    [AddComponentMenu("Room Racer/Menu Buttons")]
    public sealed class MenuButtons : MonoBehaviour
    {
        const float StickPushed = 0.55f;
        const float StickLetGo = 0.3f;
        const float FirstRepeat = 0.45f;
        const float NextRepeats = 0.16f;

        // After Meta's menu was open, the buttons rest for this long (seconds).
        const float RestAfterBreak = 0.3f;

        readonly List<MenuInput> inputs = new List<MenuInput>();
        readonly Repeater down = new Repeater();
        readonly Repeater aside = new Repeater();

        float restsUntil;

        public bool IsPadHere { get; private set; }

        public bool Confirm { get; private set; }
        public bool Back { get; private set; }
        public bool Menu { get; private set; }

        /// <summary>1 to go one line down in a list, -1 to go up. Holding the stick repeats it.</summary>
        public int Step { get; private set; }

        /// <summary>1 to push something to the right, like a volume, -1 to the left.</summary>
        public int StepAside { get; private set; }

        /// <summary>Where the player points with a hand or a controller.</summary>
        public Ray? Ray { get; private set; }

        /// <summary>The hand or the controller that points was pinched or pressed.</summary>
        public bool PointPressed { get; private set; }

        /// <summary>
        /// For a card that comes up while the player still drives. For this long no button counts, and a stick has to be let go
        /// first. Otherwise the last touch of the race chooses something.
        /// </summary>
        public void Rest(float seconds)
        {
            restsUntil = Time.unscaledTime + seconds;
            down.WaitForLetGo();
            aside.WaitForLetGo();
            Confirm = Back = PointPressed = false;
            Step = StepAside = 0;
        }

        void Update()
        {
            // The first one who asks. After that everybody sees the same gamepad in this frame.
            IsPadHere = Pad.IsConnected;
            GetComponents(inputs);
            Confirm = Back = Menu = PointPressed = false;
            Ray = null;
            if (!Attention.IsHere)
            {
                Rest(RestAfterBreak);
                return;
            }
            float stick = 0f;
            float side = 0f;
            foreach (MenuInput input in inputs)
            {
                if (!input.isActiveAndEnabled) continue;
                Confirm |= input.ConfirmPressed;
                Back |= input.BackPressed;
                Menu |= input.MenuPressed;
                if (Mathf.Abs(input.Stick) > Mathf.Abs(stick)) stick = input.Stick;
                if (Mathf.Abs(input.StickAside) > Mathf.Abs(side)) side = input.StickAside;
                if (Ray.HasValue || !input.TryGetRay(out Ray ray)) continue;
                Ray = ray;
                PointPressed = input.PointPressed;
            }

            // A stick is never pushed exactly up or down. Only the stronger way counts.
            bool isUpright = Mathf.Abs(stick) >= Mathf.Abs(side);
            Step = down.Read(isUpright ? -stick : 0f);
            StepAside = aside.Read(isUpright ? 0f : side);
            if (Time.unscaledTime < restsUntil) Confirm = Back = PointPressed = false;
        }

        // Turns a stick into steps: one right away, and after a moment more and more.
        sealed class Repeater
        {
            bool pushed;
            float repeatAt;

            public void WaitForLetGo()
            {
                pushed = true;
                repeatAt = float.PositiveInfinity;
            }

            public int Read(float stick)
            {
                float far = Mathf.Abs(stick);
                if (far < StickLetGo) pushed = false;
                if (far < StickPushed) return 0;

                float now = Time.unscaledTime;
                if (pushed && now < repeatAt) return 0;
                repeatAt = now + (pushed ? NextRepeats : FirstRepeat);
                pushed = true;
                return stick > 0f ? 1 : -1;
            }
        }
    }
}
