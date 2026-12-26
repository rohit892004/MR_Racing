using System;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// How far the player's own car has come in a race. Everybody drives the same metres on another road, and all of them
    /// finish at their big arch. So the start line can be anywhere on the road. The arches have to be passed in order, and a
    /// short cut over the floor doesn't count.
    /// </summary>
    public sealed class RoadRun
    {
        // An arch this close after the start line is not needed (metres).
        const float RightAtTheStart = 0.3f;

        readonly Course course;
        Vector3 lastSpot;
        bool hasSpot;
        float archWay;
        float nextWay;

        public RoadRun(Course course, float metres)
        {
            this.course = course;
            Metres = metres;
            Start = Mathf.Repeat((course.Gates.Count > 0 ? course.Gates[0].place : 0f) - metres, course.Length);
            SetWay(-1f);
        }

        /// <summary>So far everybody has to drive.</summary>
        public float Metres { get; }

        /// <summary>The place of the start line on this road (metres from its beginning).</summary>
        public float Start { get; }

        /// <summary>Metres since the start line, below zero in front of it.</summary>
        public float Way { get; private set; }

        public float MetresToGo => Mathf.Max(0f, Metres - Way);

        /// <summary>The arch to pass next.</summary>
        public int NextGate { get; private set; }

        public bool HasFinished => archWay >= Metres - 0.01f;

        /// <summary>The number of the arch that was passed.</summary>
        public event Action<int> GatePassed;

        /// <summary>From metres since the start line to the place on this road.</summary>
        public float PlaceOf(float way) => Mathf.Repeat(Start + way, course.Length);

        /// <summary>One frame. Place is where the car is on the road, and spot where it is in the room.</summary>
        public void Tick(float place, Vector3 spot)
        {
            if (hasSpot && course.Passes(NextGate, lastSpot, spot))
            {
                int passed = NextGate;
                archWay = nextWay;
                FindNext();
                GatePassed?.Invoke(passed);
            }
            lastSpot = spot;
            hasSpot = true;
            float past = Mathf.Repeat(place - Start - archWay, course.Length);
            if (past < course.Length * 0.5f) Way = archWay + Mathf.Min(past, nextWay - archWay);

            // In front of the start line, or driven back behind an arch. Behind an arch nothing gets lost.
            else Way = archWay <= 0f ? past - course.Length : archWay;
        }

        /// <summary>Call this after the car was put somewhere else, so the jump doesn't count as driving.</summary>
        public void ForgetSpot() => hasSpot = false;

        /// <summary>Goes on from here, for example when the server says so.</summary>
        public void SetWay(float way)
        {
            hasSpot = false;
            Way = way;
            archWay = 0f;
            NextGate = -1;
            FindNext();
            while (nextWay <= way && nextWay < Metres - 0.01f)
            {
                archWay = nextWay;
                FindNext();
            }
        }

        void FindNext()
        {
            if (NextGate >= 0)
            {
                float before = course.Gates[NextGate].place;
                NextGate = (NextGate + 1) % course.Gates.Count;
                nextWay = archWay + Mathf.Repeat(course.Gates[NextGate].place - before, course.Length);
                return;
            }
            nextWay = float.PositiveInfinity;
            for (int i = 0; i < course.Gates.Count; i++)
            {
                float way = Mathf.Repeat(course.Gates[i].place - Start, course.Length);
                if (way < RightAtTheStart) way += course.Length;
                if (way >= nextWay) continue;
                nextWay = way;
                NextGate = i;
            }
        }
    }
}
