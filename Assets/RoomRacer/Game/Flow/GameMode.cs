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
    }
}
