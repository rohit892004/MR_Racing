using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Lays a road by itself: a loop on the free floor around the player, with bends that a car can take. It looks where there is
    /// room, tries out many loops and keeps the best one. Every number gives another road.
    /// </summary>
    public sealed class RoadMaker
    {
        // The floor is looked at in squares. All these are metres.
        const float Square = 0.2f;
        const int Squares = 37;
        const float StepUp = 0.06f;
        const float FreeBeside = 0.1f;
        const float Shortest = 0.55f;
        const float Longest = 1.9f;
        const float LongestRoad = 11f;
        const float ShortestRoad = 3.6f;
        const float ShortestInSmallRoom = 2.8f;
        const float AheadOfPlayer = 1.2f;
        const float AroundFeet = 0.6f;

        // Stands in for the car.
        const float CarHeight = 0.14f;
        const float CarRadius = 0.08f;

        // At the first ball the car waits for the start, this far behind it.
        const float WaitsBehind = 0.5f;

        const int Balls = 8;
        const int Tries = 70;
        const int MoreTries = 250;

        readonly TrackSettings settings;
        readonly ISurfaceProbe room;
        readonly TrackPath path = new TrackPath();
        readonly float[,] heights = new float[Squares, Squares];
        readonly float[,] space = new float[Squares, Squares];
        readonly Vector3[] balls = new Vector3[Balls];
        readonly float[] radius = new float[Balls];
        readonly float[] angle = new float[Balls];
        Vector3 corner;
        float floor;
        float needed;
        float shortest;

        public RoadMaker(TrackSettings settings, ISurfaceProbe room)
        {
            this.settings = settings;
            this.room = room;
        }

        /// <summary>
        /// The points of a closed loop. Eyes is where the player's head is, and ahead where it looks. A road for several cars is
        /// wider, so it needs more room. Without any free floor it is a small loop in front of the player.
        /// </summary>
        public List<Vector3> Make(Vector3 eyes, Vector3 ahead, int number, float width = 0f)
        {
            needed = Mathf.Max(width, settings.width) * 0.5f + FreeBeside;
            shortest = Shortest + (needed - FreeBeside - settings.width * 0.5f);
            var dice = new System.Random(number * 7919 + 17);
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude > 0.001f ? ahead.normalized : Vector3.forward;
            LookAtFloor(eyes);
            MeasureSpace();

            var best = new List<Vector3>();
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < Tries || best.Count == 0 && i < MoreTries; i++)
            {
                // Not enough room for a wide road, or not in front of the player: then a narrower one, anywhere.
                bool isPicky = i < Tries;
                if (i == Tries)
                {
                    needed = settings.width * 0.5f + FreeBeside * 0.5f;
                    shortest = Shortest * 0.85f;
                }
                if (!TryLoop(eyes, ahead, dice, isPicky)) continue;
                float score = Judge(eyes, ahead) + (float)dice.NextDouble() * 1.5f;
                if (score <= bestScore) continue;
                bestScore = score;
                best.Clear();
                best.AddRange(balls);
            }
            if (best.Count == 0) SmallLoop(eyes, ahead, best);
            else
            {
                BeginWhereItIsStraight(best);
                if (dice.Next(2) == 0) AddHill(best, dice);
            }
            return best;
        }

        // From the height of the eyes straight down. A table is found before the floor under it, and that is no place for a road.
        void LookAtFloor(Vector3 eyes)
        {
            corner = new Vector3(eyes.x - (Squares - 1) * 0.5f * Square, eyes.y, eyes.z - (Squares - 1) * 0.5f * Square);
            var found = new List<float>();
            for (int x = 0; x < Squares; x++)
                for (int z = 0; z < Squares; z++)
                {
                    bool hits = room.TryGetHeight(corner + new Vector3(x * Square, 0f, z * Square), 0f, 2.6f, out float height);
                    heights[x, z] = hits ? height : float.PositiveInfinity;
                    if (hits) found.Add(height);
                }
            found.Sort();
            floor = found.Count > 0 ? found[found.Count / 12] : eyes.y - 1.5f;
        }

        // How far every free square is from the next thing in the way.
        void MeasureSpace()
        {
            for (int x = 0; x < Squares; x++)
                for (int z = 0; z < Squares; z++)
                {
                    bool isFree = Mathf.Abs(heights[x, z] - floor) < StepUp && x > 0 && z > 0 && x < Squares - 1 && z < Squares - 1
                        && !room.IsBlocked(new Vector3(corner.x + x * Square, floor + CarHeight, corner.z + z * Square), CarRadius);
                    space[x, z] = isFree ? 100f : 0f;
                }
            const float Straight = Square;
            const float Across = Square * 1.414f;
            for (int x = 1; x < Squares; x++)
                for (int z = 1; z < Squares - 1; z++)
                    space[x, z] = Mathf.Min(space[x, z], Mathf.Min(Mathf.Min(space[x - 1, z], space[x, z - 1]) + Straight, Mathf.Min(space[x - 1, z - 1], space[x - 1, z + 1]) + Across));
            for (int x = Squares - 2; x >= 0; x--)
                for (int z = Squares - 2; z > 0; z--)
                    space[x, z] = Mathf.Min(space[x, z], Mathf.Min(Mathf.Min(space[x + 1, z], space[x, z + 1]) + Straight, Mathf.Min(space[x + 1, z - 1], space[x + 1, z + 1]) + Across));
        }

        float SpaceAt(Vector3 spot)
        {
            int x = Mathf.RoundToInt((spot.x - corner.x) / Square);
            int z = Mathf.RoundToInt((spot.z - corner.z) / Square);
            return x < 0 || z < 0 || x >= Squares || z >= Squares ? 0f : space[x, z];
        }

        // From a middle, as far out as there is room in eight directions.
        bool TryLoop(Vector3 eyes, Vector3 ahead, System.Random dice, bool isPicky)
        {
            float Between(float from, float to) => from + (to - from) * (float)dice.NextDouble();
            Vector3 middle = isPicky ? new Vector3(eyes.x, floor, eyes.z) + ahead * AheadOfPlayer + new Vector3(Between(-1.4f, 1.4f), 0f, Between(-1.4f, 1.4f)) : OpenPlace(dice);
            float turn = Between(0f, 360f);
            float most = Between(1.1f, Longest) + shortest - Shortest;
            for (int i = 0; i < Balls; i++)
            {
                angle[i] = turn + (i + Between(-0.14f, 0.14f)) * 360f / Balls;
                Vector3 way = Quaternion.Euler(0f, angle[i], 0f) * Vector3.forward;
                float reach = 0f;
                for (float far = shortest; far <= most + 0.001f && SpaceAt(middle + way * far) >= needed; far += 0.1f) reach = far;
                if (reach < shortest) return false;
                radius[i] = Mathf.Max(reach * Between(0.72f, 1f), shortest);
            }

            // Next to a long arm there is no short one, or the bend between them gets too tight.
            for (int round = 0; round < 3; round++)
                for (int i = 0; i < Balls; i++)
                    radius[i] = Mathf.Min(radius[i], 1.5f * Mathf.Min(radius[(i + 1) % Balls], radius[(i + Balls - 1) % Balls]));
            for (int i = 0; i < Balls; i++)
                balls[i] = middle + Quaternion.Euler(0f, angle[i], 0f) * Vector3.forward * radius[i] + Vector3.up * settings.lift;

            path.Build(balls, true, settings, null);
            if (path.Issues != TrackIssue.None || path.Length < (isPicky ? ShortestRoad : ShortestInSmallRoom)) return false;
            for (int i = 0; i < path.Samples.Count; i += 2)
                if (SpaceAt(path.Samples[i].position) < needed - 0.05f) return false;
            return true;
        }

        // One of the places with the most room around them.
        Vector3 OpenPlace(System.Random dice)
        {
            float most = 0f;
            foreach (float one in space) most = Mathf.Max(most, one);
            int x = 0;
            int z = 0;
            for (int i = 0; i < 4000; i++)
            {
                x = dice.Next(Squares);
                z = dice.Next(Squares);
                if (most > 0f && space[x, z] >= most * 0.75f) break;
            }
            return new Vector3(corner.x + x * Square, floor, corner.z + z * Square);
        }

        // Long roads are good, as long as the player sees them and doesn't stand on them.
        float Judge(Vector3 eyes, Vector3 ahead)
        {
            int behind = 0;
            int underFeet = 0;
            foreach (TrackSample sample in path.Samples)
            {
                Vector3 from = sample.position - eyes;
                from.y = 0f;
                if (Vector3.Dot(from, ahead) < -0.3f) behind++;
                if (from.magnitude < AroundFeet) underFeet++;
            }
            float all = Mathf.Max(path.Samples.Count, 1);
            return Mathf.Min(path.Length, LongestRoad) - 5f * behind / all - 45f * underFeet / all;
        }

        // The start line is at the first ball.
        void BeginWhereItIsStraight(List<Vector3> points)
        {
            path.Build(points, true, settings, null);
            int first = 0;
            float least = float.PositiveInfinity;
            for (int i = 0; i < points.Count; i++)
            {
                float trouble = path.TroubleAt(path.Nearest(points[i]), WaitsBehind);
                if (trouble >= least) continue;
                least = trouble;
                first = i;
            }
            points.AddRange(points.GetRange(0, first));
            points.RemoveRange(0, first);
        }

        // One soft hill, where there is enough road to go up and down. The start stays level.
        void AddHill(List<Vector3> points, System.Random dice)
        {
            int at = 2 + dice.Next(points.Count - 3);
            points[at] += Vector3.up * (0.14f + 0.12f * (float)dice.NextDouble());
        }

        void SmallLoop(Vector3 eyes, Vector3 ahead, List<Vector3> points)
        {
            Vector3 middle = new Vector3(eyes.x, floor + settings.lift, eyes.z) + ahead * AheadOfPlayer;
            Vector3 aside = Vector3.Cross(Vector3.up, ahead);
            for (int i = 0; i < Balls; i++)
            {
                float turn = i * Mathf.PI * 2f / Balls;
                points.Add(middle + aside * (Mathf.Sin(turn) * 0.95f) + ahead * (Mathf.Cos(turn) * 0.7f));
            }
        }
    }
}
