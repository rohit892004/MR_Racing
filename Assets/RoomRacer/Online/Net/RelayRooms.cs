using System;
using Unity.Networking.Transport.Relay;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>A place on a relay. Asking for one takes a moment, because the relay is somewhere else.</summary>
    public sealed class RelayPlace
    {
        public bool IsDone { get; private set; }

        /// <summary>None if it worked.</summary>
        public Refusal Problem { get; private set; }

        /// <summary>For Unity's transport.</summary>
        public RelayServerData Way { get; private set; }

        /// <summary>Others come to this server with it.</summary>
        public string Code { get; private set; }

        public void Succeed(RelayServerData way, string code)
        {
            Way = way;
            Code = code;
            IsDone = true;
        }

        public void Fail(Refusal problem)
        {
            Problem = problem;
            IsDone = true;
        }
    }

    /// <summary>
    /// Rooms on the internet without a server of our own. One of the headsets is the server, and a relay in a data center near it
    /// passes the messages on, so nobody has to change anything on a router. A list in the cloud says which rooms there are.
    /// This is only what the game needs from it. The part that knows Unity's cloud is Unity Relay.
    /// </summary>
    public abstract class RelayRooms : MonoBehaviour
    {
        /// <summary>The codes of these rooms start with this digit.</summary>
        public const int Digit = 9;

        /// <summary>The one in this game, or null.</summary>
        public static RelayRooms Here { get; private set; }

        /// <summary>What it does, for finding out what went wrong.</summary>
        public Action<string> Log { get; set; } = text => { };

        /// <summary>
        /// Only rooms with the same word here are found. Empty in the game. Tests use a word of their own, so no player ever ends
        /// up in a test.
        /// </summary>
        public string Circle { get; set; } = "";

        /// <summary>The cloud knows this headset, so rooms can be opened and found.</summary>
        public abstract bool IsReady { get; }

        /// <summary>Why it isn't ready, for the player. Empty while it is only not ready yet.</summary>
        public abstract string Trouble { get; }

        /// <summary>The cloud gave this headset a number, and still has it.</summary>
        public abstract bool IsKnown { get; }

        /// <summary>Deletes that number, here and in the cloud. Says at the end whether it worked.</summary>
        public abstract void Forget(Action<bool> done);

        /// <summary>From now on it looks for rooms and tells this finder about them. Null stops that.</summary>
        public abstract void LookFor(Finder finder);

        /// <summary>For the headset that will be the server.</summary>
        public abstract RelayPlace Open();

        /// <summary>For a player who wants to go to a server.</summary>
        public abstract RelayPlace Join(string code);

        /// <summary>The server tells how its room is doing, so the list is right. It may do that as often as it likes.</summary>
        public abstract void Tell(ServerCard card, string code);

        /// <summary>The room is over, or moves to another server.</summary>
        public abstract void Close();

        protected virtual void OnEnable() => Here = this;

        protected virtual void OnDisable()
        {
            if (Here == this) Here = null;
        }
    }
}
