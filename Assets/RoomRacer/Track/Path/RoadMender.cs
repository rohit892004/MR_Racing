using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Mends a loop that the player drew. Where a part is red, it moves the road a little to the side, just as far as the car
    /// needs. All the rest stays as it was drawn. It works in small steps, so the headset never has to wait for it.
    /// </summary>
    public sealed class RoadMender
    {
        // Two balls closer together than this are one. Between them the road would turn on the spot (metres).
        const float Doubles = 0.3f;

        // A ball this close to the red part is moved. Without one, the road gets another ball there (metres).
        const float UseBall = 0.4f;

        // The road only goes around things on the level where it lies. Up on a table is no way around. But a ball that landed on a bag
        // or a chair may come down again, to the balls beside it (metres).
        const float SameLevel = 0.12f;

        // How much a change is worth: a metre of red, a metre without space beside the car, the square of the metres that a ball was
        // moved, and a bend of one radian.
        const float Red = 10f;
        const float Narrow = 2f;
        const float Moved = 1.2f;
        const float Bent = 0.4f;

        // The balls before and after a moved one come along by half, when they are this close. That makes a bend instead of a kink (metres).
        const float ComeAlong = 0.9f;

        // Stands in for the car beside the middle of the road.
        const float CarHeight = 0.14f;
        const float CarRadius = 0.08f;
        const float LookAround = 1f;

        const int Ways = 8;
        const int MostRounds = 12;

        // By then nobody wants to wait any longer. What it found so far still counts.
        const int MostTries = 260;
        const int Fewest = 3;

        static readonly float[] Shifts = { 0.06f, 0.12f, 0.25f, 0.4f, 0.55f, 0.75f, 1f };

        readonly TrackSettings settings;
        readonly ISurfaceProbe room;
        readonly TrackPath path = new TrackPath();
        readonly List<Ball> balls = new List<Ball>();
        readonly List<Ball> trial = new List<Ball>();
        readonly List<Ball> better = new List<Ball>();
        readonly List<Vector3> spots = new List<Vector3>();
        readonly List<Vector3> hopeless = new List<Vector3>();
        IEnumerator work;

        struct Ball
        {
            public Vector3 spot;
            public Vector3 drawn;
        }

        public RoadMender(TrackSettings settings, ISurfaceProbe room)
        {
            this.settings = settings;
            this.room = room;
        }

        public bool IsBusy => work != null;

        /// <summary>The balls as they are best so far.</summary>
        public IEnumerable<Vector3> Points
        {
            get
            {
                foreach (Ball one in balls) yield return one.spot;
            }
        }

        /// <summary>At least one ball is somewhere else now, or gone.</summary>
        public bool HasChanged { get; private set; }

        /// <summary>How often it built the road to try something.</summary>
        public int Tries { get; private set; }

        public void Begin(IReadOnlyList<Vector3> points)
        {
            balls.Clear();
            hopeless.Clear();
            path.ForgetRoom();
            foreach (Vector3 point in points) balls.Add(new Ball { spot = point, drawn = point });
            HasChanged = false;
            Tries = 0;
            DropDoubles();
            work = Work();
        }

        public void Stop() => work = null;

        /// <summary>A little more work: it tries one more road. False when there is nothing left to do.</summary>
        public bool Step()
        {
            if (work != null && (Tries >= MostTries || !work.MoveNext())) work = null;
            return work != null;
        }

        // The start stays where it is, so of two balls the later one goes.
        void DropDoubles()
        {
            for (int i = balls.Count - 1; i > 0 && balls.Count > Fewest; i--)
            {
                Vector3 before = balls[i - 1].spot - balls[i].spot;
                Vector3 after = balls[(i + 1) % balls.Count].spot - balls[i].spot;
                if (!IsClose(before) && !IsClose(after)) continue;
                balls.RemoveAt(i);
                HasChanged = true;
            }
        }

        static bool IsClose(Vector3 gap) => Mathf.Abs(gap.y) < SameLevel && gap.x * gap.x + gap.z * gap.z < Doubles * Doubles;

        IEnumerator Work()
        {
            for (int round = 0; round < MostRounds; round++)
            {
                Build(balls);
                if (path.Issues == TrackIssue.None || !FindRed(out TrackSample worst, out float length)) yield break;
                yield return null;

                int ball = BallNear(worst);
                bool isNew = ball < 0;
                Vector3 from = isNew ? worst.position : balls[ball].spot;
                int place = isNew ? worst.segment + 1 : ball;
                float before = balls[(place + balls.Count - 1) % balls.Count].spot.y;
                float after = balls[(isNew ? place : place + 1) % balls.Count].spot.y;
                float low = Mathf.Min(from.y, Mathf.Min(before, after));
                float high = Mathf.Max(from.y, Mathf.Max(before, after));
                float redBefore = RedMetres();
                float best = Judge(balls, from) - 0.05f;
                float bestRed = redBefore;
                bool found = false;

                // Near is better than far. As soon as one distance is enough, the rest isn't tried.
                foreach (float shift in Shifts)
                {
                    for (int way = 0; way < Ways; way++)
                    {
                        // The ways to the sides come first.
                        Vector3 aside = Quaternion.AngleAxis(way * 360f / Ways, Vector3.up) * worst.right;
                        aside.y = 0f;
                        if (!TryGround(from + aside.normalized * shift, low, high, out Vector3 spot)) continue;
                        trial.Clear();
                        trial.AddRange(balls);
                        if (isNew) trial.Insert(place, new Ball { spot = spot, drawn = from });
                        else trial[place] = new Ball { spot = spot, drawn = balls[ball].drawn };
                        Consider(from, ref best, ref bestRed, ref found);
                        yield return null;

                        if (!TakeNeighboursAlong(place, (spot - from) * 0.5f)) continue;
                        Consider(from, ref best, ref bestRed, ref found);
                        yield return null;
                    }
                    if (found && bestRed < redBefore - length * 0.9f) break;
                }

                if (!isNew && balls.Count > Fewest && ball > 0)
                {
                    // Sometimes the ball itself is what makes the bend.
                    trial.Clear();
                    trial.AddRange(balls);
                    trial.RemoveAt(ball);
                    Consider(from, ref best, ref bestRed, ref found);
                    yield return null;
                }

                if (!found)
                {
                    hopeless.Add(worst.position);
                    continue;
                }
                balls.Clear();
                balls.AddRange(better);
                HasChanged = true;
            }
        }

        // The start stays where it is. False when nobody is close enough to come along.
        bool TakeNeighboursAlong(int place, Vector3 way)
        {
            bool any = false;
            for (int step = -1; step <= 1; step += 2)
            {
                int i = (place + step + trial.Count) % trial.Count;
                Vector3 gap = trial[i].spot - trial[place].spot;
                gap.y = 0f;
                float level = trial[i].spot.y;
                float other = trial[place].spot.y;
                if (i == 0 || gap.magnitude > ComeAlong) continue;
                if (!TryGround(trial[i].spot + new Vector3(way.x, 0f, way.z), Mathf.Min(level, other), Mathf.Max(level, other), out Vector3 spot)) continue;
                trial[i] = new Ball { spot = spot, drawn = trial[i].drawn };
                any = true;
            }
            return any;
        }

        void Consider(Vector3 around, ref float best, ref float bestRed, ref bool found)
        {
            Build(trial);
            float cost = Judge(trial, around);
            if (cost >= best) return;
            best = cost;
            bestRed = RedMetres();
            found = true;
            better.Clear();
            better.AddRange(trial);
        }

        void Build(List<Ball> from)
        {
            spots.Clear();
            foreach (Ball one in from) spots.Add(one.spot);
            path.Build(spots, true, settings, room);
            Tries++;
        }

        float StepLength => path.Length / Mathf.Max(path.Samples.Count, 1);

        float RedMetres()
        {
            int red = 0;
            foreach (TrackSample one in path.Samples) if (one.issues != TrackIssue.None) red++;
            return red * StepLength;
        }

        // Lower is better. The path has to be the one of these balls.
        float Judge(List<Ball> of, Vector3 around)
        {
            float cost = RedMetres() * Red;
            foreach (Ball one in of)
            {
                Vector3 moved = one.spot - one.drawn;
                cost += (moved.x * moved.x + moved.z * moved.z) * Moved;
            }
            float step = StepLength;
            float usual = settings.width * 0.5f - CarRadius;
            for (int i = 0; i < path.Samples.Count; i++)
            {
                TrackSample road = path.Samples[i];
                cost += Mathf.Abs(road.bend) * step * Bent;
                if (i % 2 != 0 || road.issues != TrackIssue.None || (road.position - around).sqrMagnitude > LookAround * LookAround) continue;
                for (int side = -1; side <= 1; side += 2)
                    if (room.IsBlocked(road.position + road.right * (side * usual) + Vector3.up * CarHeight, CarRadius)) cost += step * 2f * Narrow;
            }
            return cost;
        }

        // The middle of the longest red part that it didn't give up on yet.
        bool FindRed(out TrackSample middle, out float length)
        {
            IReadOnlyList<TrackSample> samples = path.Samples;
            int count = samples.Count;
            middle = default;
            length = 0f;
            int first = 0;
            while (first < count && samples[first].issues != TrackIssue.None) first++;
            int from = -1;
            for (int k = 1; k <= count; k++)
            {
                int i = (first + k) % count;
                bool isRed = samples[i].issues != TrackIssue.None;
                if (isRed && from < 0) from = k;
                if (isRed && k < count || from < 0) continue;
                float long_ = (k - from) * StepLength;
                TrackSample centre = samples[(first + (from + k - 1) / 2) % count];
                from = -1;
                if (long_ <= length || IsHopeless(centre.position)) continue;
                length = long_;
                middle = centre;
            }
            return length > 0f;
        }

        bool IsHopeless(Vector3 spot)
        {
            foreach (Vector3 one in hopeless) if ((one - spot).sqrMagnitude < 0.3f * 0.3f) return true;
            return false;
        }

        int BallNear(TrackSample red)
        {
            int nearest = -1;
            float least = UseBall;
            for (int i = 0; i < balls.Count; i++)
            {
                Vector3 gap = balls[i].spot - red.position;
                gap.y = 0f;
                if (gap.magnitude >= least) continue;
                least = gap.magnitude;
                nearest = i;
            }
            return nearest;
        }

        // On a surface between these heights, or a little over or under them, and not inside of something.
        bool TryGround(Vector3 wanted, float low, float high, out Vector3 spot)
        {
            spot = wanted;
            if (!room.TryGetHeight(new Vector3(wanted.x, high, wanted.z), SameLevel, high - low + SameLevel + settings.lift, out float height)) return false;
            spot.y = height + settings.lift;
            return !room.IsBlocked(spot + Vector3.up * CarHeight, CarRadius);
        }
    }
}
