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
    /// Hands the player's wishes to the car. It reads every Car Input next to it, so an Xbox controller, a keyboard
    /// and a Quest controller can all be there at once.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Car Driver")]
    public sealed class CarDriver : MonoBehaviour
    {
        [SerializeField] Car car;

        readonly List<CarInput> inputs = new List<CarInput>();

        /// <summary>Each frame these change what the player asks, one after the other.</summary>
        public List<ICarRule> Rules { get; } = new List<ICarRule>();

        /// <summary>What the player asks for, before the rules.</summary>
        public CarControls Wish { get; private set; }

        /// <summary>True only on the frame the player asks to go back to the track.</summary>
        public bool PutBackPressed { get; private set; }

        /// <summary>True while the player presses a pedal.</summary>
        public bool IsDriving { get; private set; }

        void Update()
        {
            // While the game is paused, buttons are for the menu.
            if (Time.timeScale == 0f)
            {
                PutBackPressed = false;
                return;
            }

            GetComponents(inputs);
            CarControls all = default;
            PutBackPressed = false;
            foreach (CarInput input in inputs)
            {
                if (!input.isActiveAndEnabled) continue;
                all = CarControls.Combine(all, input.Controls);
                PutBackPressed |= input.PutBackPressed;
            }
            Wish = all;
            IsDriving = all.gas > 0.1f || all.brake > 0.1f || all.boost;

            foreach (ICarRule rule in Rules) all = rule.Apply(all);
            car.Controls = all;
        }
    }
}
