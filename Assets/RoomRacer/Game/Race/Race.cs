using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// The rules and the score of one race. It only knows where the car is. Drawing gates, playing sounds and moving
    /// Echo is the work of others, who listen to its events.
    /// </summary>
    public sealed class Race
    {
        readonly Course course;
        Vector3 lastSpot;
        bool hasSpot;
        float lapStart;

        public Race(Course course, Goal goal)
        {
            this.course = course;
            Goal = goal;
        }

        public Goal Goal { get; }
        public int Laps { get; set; } = 1;
        public int SparksToCatch { get; set; }

        /// <summary>Seconds on the clock at the start. Infinity for a race without one.</summary>
        public float TimeLeft { get; set; } = float.PositiveInfinity;

        /// <summary>The clock never shows more than this.</summary>
        public float MostTime { get; set; } = float.PositiveInfinity;

        /// <summary>What a gate adds to the clock (seconds).</summary>
        public float TimePerGate { get; set; }

        /// <summary>The gate to pass next.</summary>
        public int NextGate { get; private set; }

        /// <summary>Gates passed since the start line.</summary>
        public int GatesPassed { get; private set; }

        public int SparksCaught { get; private set; }

        /// <summary>Seconds since GO.</summary>
        public float Seconds { get; private set; }

        public float BestLap { get; private set; }
        public float LastLap { get; private set; }
        public float LapTime => HasStarted ? Seconds - lapStart : 0f;

        /// <summary>The car has crossed the start line.</summary>
        public bool HasStarted { get; private set; }

        public int LapsDone => GatesPassed / Mathf.Max(course.Gates.Count, 1);
        public int GatesToPass => Laps * course.Gates.Count;
        public bool IsOver { get; private set; }
        public bool HasWon { get; private set; }

        /// <summary>Raised with the number of the gate. Also for the start line at the beginning.</summary>
        public event Action<int> GatePassed;

        public event Action LapDone;
        public event Action Ended;

        /// <summary>How much of the task is done, 0 to 1.</summary>
        public float Done => Goal == Goal.Sparks ? (float)SparksCaught / Mathf.Max(SparksToCatch, 1) : (float)GatesPassed / Mathf.Max(GatesToPass, 1);

        /// <summary>How far the car has come since the start line (metres). Place is where it is on the road.</summary>
        public float DistanceDriven(float place)
        {
            if (!HasStarted) return -Mathf.Repeat(-place, course.Length);
            int count = course.Gates.Count;
            float last = course.Length * GatesPassed / count;
            float gap = course.Length / count;
            float past = Mathf.Repeat(place - course.Gates[GatesPassed % count].place, course.Length);

            // Behind the last gate it passed, the car has come no further than that gate.
            return last + (past < course.Length * 0.5f ? Mathf.Min(past, gap) : 0f);
        }

        /// <summary>One frame of the race.</summary>
        public void Tick(float time, Vector3 car)
        {
            if (IsOver) return;
            Seconds += time;
            if (hasSpot && course.Gates.Count > 0 && course.Passes(NextGate, lastSpot, car)) PassGate();
            lastSpot = car;
            hasSpot = true;
            if (IsOver) return;

            TimeLeft -= time;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                End(false);
            }
        }

        /// <summary>Call this after the car was put somewhere else, so the jump doesn't count as driving.</summary>
        public void ForgetSpot() => hasSpot = false;

        public void CatchSpark()
        {
            if (IsOver) return;
            SparksCaught++;
            if (Goal == Goal.Sparks && SparksCaught >= SparksToCatch) End(true);
        }

        /// <summary>Echo has crossed the finish line.</summary>
        public void RivalFinished() => End(false);

        void PassGate()
        {
            int gate = NextGate;
            NextGate = (NextGate + 1) % course.Gates.Count;
            if (!HasStarted)
            {
                HasStarted = true;
                lapStart = Seconds;
                GatePassed?.Invoke(gate);
                return;
            }

            GatesPassed++;
            TimeLeft = Mathf.Min(TimeLeft + TimePerGate, MostTime);
            GatePassed?.Invoke(gate);
            if (gate != 0) return;

            LastLap = Seconds - lapStart;
            if (BestLap <= 0f || LastLap < BestLap) BestLap = LastLap;
            lapStart = Seconds;
            LapDone?.Invoke();
            if (Goal != Goal.Sparks && LapsDone >= Laps) End(true);
        }

        void End(bool won)
        {
            if (IsOver) return;
            IsOver = true;
            HasWon = won;
            Ended?.Invoke();
        }
    }
}
