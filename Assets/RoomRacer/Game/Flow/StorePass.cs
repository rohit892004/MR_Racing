using UnityEngine;

namespace RoomRacer
{
    public enum StoreAnswer
    {
        /// <summary>Still asking, or there is no store to ask.</summary>
        None,
        Yes,
        No,
    }

    /// <summary>
    /// Asks the store whether this player may play. The game goes on in the meantime, and only a clear no ends it.
    /// </summary>
    public abstract class StorePass : MonoBehaviour
    {
        /// <summary>The one in this game, or null.</summary>
        public static StorePass Here { get; private set; }

        public StoreAnswer Answer { get; protected set; }

        protected virtual void OnEnable() => Here = this;

        protected virtual void OnDisable()
        {
            if (Here == this) Here = null;
        }
    }
}
