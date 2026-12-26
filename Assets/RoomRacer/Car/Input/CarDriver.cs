using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Something between the player's hands and the car: driving help, an empty boost tank or a red light.</summary>
    public interface ICarRule
    {
        CarControls Apply(CarControls wish);
    }

    /// <summary>
    /// Hands the player's wishes to the car. It reads every Car Input next to it, so a gamepad, a joystick, a keyboard and
    /// the Quest controllers can all be there at once, and nobody has to choose one.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Car Driver")]
    public sealed class CarDriver : MonoBehaviour
    {
        // From here on a pedal is pushed, and below the other one it was let go. In between it is just moving.
        const float Pushed = 0.6f;
        const float LetGo = 0.25f;

        [SerializeField] Car car;

        readonly List<CarInput> inputs = new List<CarInput>();
        bool wasLetGo;

        /// <summary>Each frame these change what the player asks, one after the other.</summary>
        public List<ICarRule> Rules { get; } = new List<ICarRule>();

        /// <summary>What the player asks for, before the rules.</summary>
        public CarControls Wish { get; private set; }

        /// <summary>True only on the frame the player asks to go back to the track.</summary>
        public bool PutBackPressed { get; private set; }

        /// <summary>True while the player presses a pedal.</summary>
        public bool IsDriving { get; private set; }

        /// <summary>
        /// True only on the frame when the player steps on the gas of a gamepad or a joystick. On a card before a race that means:
        /// let's go. The triggers of the Quest controllers don't count, because with them the player draws and chooses.
        /// </summary>
        public bool SteppedOnGas { get; private set; }

        void Update()
        {
            if (!Attention.IsHere)
            {
                // Nobody drives. The signs still know what the player had in the hands.
                Wish = default;
                IsDriving = PutBackPressed = SteppedOnGas = wasLetGo = false;
                if (Time.timeScale > 0f) Give(default);
                return;
            }
            GetComponents(inputs);
            InHands.Look(inputs);

            // While the game is paused, buttons are for the menu.
            if (Time.timeScale == 0f)
            {
                PutBackPressed = SteppedOnGas = wasLetGo = false;
                return;
            }

            CarControls all = default;
            float gas = 0f;
            PutBackPressed = false;
            foreach (CarInput input in inputs)
            {
                if (!input.isActiveAndEnabled) continue;
                all = CarControls.Combine(all, input.Controls);
                PutBackPressed |= input.PutBackPressed;
                if (input.Kind == InputKind.Gamepad || input.Kind == InputKind.Joystick) gas = Mathf.Max(gas, input.Controls.gas);
            }

            // A throttle lever can stand on full all the time. Only the push counts.
            SteppedOnGas = wasLetGo && gas > Pushed;
            if (gas < LetGo) wasLetGo = true;
            else if (gas > Pushed) wasLetGo = false;
            Wish = all;
            IsDriving = all.gas > 0.1f || all.brake > 0.1f || all.boost;
            Give(all);
        }

        void Give(CarControls wish)
        {
            foreach (ICarRule rule in Rules) wish = rule.Apply(wish);
            car.Controls = wish;
        }
    }
}
