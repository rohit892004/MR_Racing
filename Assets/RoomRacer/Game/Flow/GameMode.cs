using System.Collections;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// One more way to play. The main menu lists every Game Mode that is on the Game or under it. To add one, write a class
    /// like Together and put it there.
    /// </summary>
    public abstract class GameMode : MonoBehaviour
    {
        /// <summary>The line in the main menu.</summary>
        public abstract string Title { get; }

        /// <summary>
        /// Everything that happens, as steps from top to bottom. When they are over, the main menu comes back. The menu button
        /// belongs to the mode.
        /// </summary>
        public abstract IEnumerator Play(Stage stage);

        /// <summary>Others play too at this moment. Then the game can't stand still while the player opens Meta's menu.</summary>
        public virtual bool IsWithOthers => false;

        /// <summary>A server somewhere keeps something about this player. Settings > Privacy then offers to delete it.</summary>
        public virtual bool IsKnownOutside => false;

        /// <summary>Deletes that, after asking the player.</summary>
        public virtual IEnumerator Forget(Stage stage)
        {
            yield break;
        }
    }
}
