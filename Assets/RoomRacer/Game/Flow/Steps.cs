using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Runs a story that is written as a list of steps: say this, wait for a button, drive, and so on. It works like a
    /// coroutine, but it can be stopped in the middle together with everything inside it, and it stands still while
    /// the game is paused.
    /// </summary>
    public sealed class Steps
    {
        readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();

        public bool IsRunning => stack.Count > 0;

        /// <summary>Drops what was running and starts this.</summary>
        public void Run(IEnumerator steps)
        {
            stack.Clear();
            stack.Push(steps);
        }

        public void Stop() => stack.Clear();

        /// <summary>Goes on until a step wants to wait. Call this once every frame.</summary>
        public void Update()
        {
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                bool goesOn = top.MoveNext();

                // A step can also start something else, or stop everything.
                if (stack.Count == 0 || stack.Peek() != top) return;
                if (!goesOn) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
                else return;
            }
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.deltaTime) yield return null;
        }
    }
}
