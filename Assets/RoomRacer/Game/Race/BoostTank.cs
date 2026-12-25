using UnityEngine;

namespace RoomRacer
{
    /// <summary>Boost runs out. Sparks and gates fill it, and it fills a little by itself.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Boost Tank")]
    public sealed class BoostTank : MonoBehaviour, ICarRule
    {
        [Tooltip("A full tank lasts this long (seconds).")]
        [Range(0.5f, 10f)] [SerializeField] float lasts = 2.6f;

        [Tooltip("An empty tank is full again after this long (seconds).")]
        [Range(2f, 120f)] [SerializeField] float fillsIn = 24f;

        CarDriver driver;
        bool isEmpty;

        /// <summary>0 to 1.</summary>
        public float Level { get; private set; } = 0.5f;

        public bool IsBurning { get; private set; }

        void Awake() => driver = FindAnyObjectByType<CarDriver>();

        void OnEnable()
        {
            if (driver != null) driver.Rules.Add(this);
        }

        void OnDisable()
        {
            if (driver != null) driver.Rules.Remove(this);
        }

        public void Fill(float amount) => Level = Mathf.Clamp01(Level + amount);
        public void Set(float level) => Level = Mathf.Clamp01(level);

        public CarControls Apply(CarControls wish)
        {
            if (Level <= 0f) isEmpty = true;

            // Once it is empty, the player has to let go of the button first. That stops it from stuttering.
            if (!wish.boost) isEmpty = false;
            IsBurning = wish.boost && !isEmpty;
            Level = Mathf.Clamp01(Level + Time.deltaTime * (IsBurning ? -1f / lasts : 1f / fillsIn));
            wish.boost = IsBurning;
            return wish;
        }
    }
}
