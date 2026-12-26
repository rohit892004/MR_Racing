using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Turns the placed points into a road: evenly spaced samples, each with a position, a direction and a
    /// distance from the start. The mesh and the collider are made from this, and the car will read it too.
    /// </summary>
    public sealed class TrackPath
    {
        // The road climbs over anything lower than this by itself. Must stay below TrackSettings.minHeadroom:
        // looking down from any higher, a track in a tunnel would find the bridge instead of the floor.
        const float LookFromAbove = 0.2f;
        const float LookBelow = 0.3f;

        // Stands in for the car when checking for walls and boxes. High and small enough not to touch a 45 degree ramp.
        const float CarHeight = 0.14f;
        const float CarRadius = 0.08f;

        // Direction, slope and bend are judged over this much track on each side, so a bumpy scan doesn't matter.
        const float JudgeOver = 0.15f;

        // Two parts of the track this close in height are on the same level and can join.
        const float SameLevel = 0.08f;

        // Parts closer together than this along the track are neighbours, not a meeting of two parts.
        const float SkipNearby = 1f;

        // Next to a joint, the road takes this long to get back to its own height.
        const float JointEase = 0.4f;

        // A wide road: how tight its inside edge may be, how much stays free beside it, and how fast each side may come in
        // or go out (metres per metre).
        const float InsideRadius = 0.15f;
        const float FreeBeside = 0.03f;
        const float Flare = 0.3f;

        // A bend that is too tight is spread over this much road on each side, again and again until it is fine (metres).
        const float EaseOver = 0.2f;
        const int MostEasing = 40;

        // Lifting the first ball of an open road by more than this looks wrong (metres).
        const float MostLiftAtEnds = 0.03f;

        // Every bend of a wide road is spread over this much more road on each side, twice (metres).
        const float RoundOver = 0.28f;
        const float WideStep = 0.05f;
        const float SideBump = 0.04f;

        readonly List<TrackSample> samples = new List<TrackSample>();
        readonly List<Segment> segments = new List<Segment>();
        readonly List<Vector3> spots = new List<Vector3>();
        readonly List<Vector3> before = new List<Vector3>();
        readonly List<float> tight = new List<float>();
        readonly List<int> owner = new List<int>();
        readonly List<float> floor = new List<float>();
        float[] height = new float[0];
        float[] lift = new float[0];
        float[] average = new float[0];
        float[] joint = new float[0];
        float[] half = new float[0];
        bool[] meets = new bool[0];
        readonly List<int> meetings = new List<int>();

        public IReadOnlyList<TrackSample> Samples => samples;
        public float Length { get; private set; }
        public bool IsClosed { get; private set; }

        /// <summary>
        /// How wide the road should be, for several cars side by side (metres). The next build makes it as wide as there is
        /// room for, and nowhere narrower than in the settings. 0 is the width from the settings.
        /// </summary>
        public float WantedWidth { get; set; }

        /// <summary>Everything that is wrong anywhere on the track.</summary>
        public TrackIssue Issues { get; private set; }

        /// <summary>No part of the road is narrower than this (metres). 0 without a road.</summary>
        public float Narrowest
        {
            get
            {
                float least = samples.Count > 0 ? float.PositiveInfinity : 0f;
                foreach (TrackSample one in samples) least = Mathf.Min(least, one.half * 2f);
                return least;
            }
        }

        /// <summary>Rebuilds the road. Pass null as the room to ignore real surfaces.</summary>
        public void Build(IReadOnlyList<Vector3> points, bool closed, TrackSettings settings, ISurfaceProbe room)
        {
            samples.Clear();
            Length = 0f;
            Issues = TrackIssue.None;
            IsClosed = closed && points.Count >= 3;
            int segmentCount = points.Count < 2 ? 0 : IsClosed ? points.Count : points.Count - 1;
            MatchSegmentCount(segmentCount);
            if (segmentCount == 0) return;

            LayOutCurve(points, settings.sampleStep);
            if (WantedWidth > settings.width + 0.001f) RoundOff(settings.sampleStep);
            EaseBends(settings);
            FollowRoom(settings, settings.followRoom ? room : null);
            SmoothHeights(settings);
            JoinLevels(settings);
            WriteSamples();
            FindIssues(settings, room);
            Widen(settings, settings.followRoom ? room : null);
        }

        /// <summary>Forgets what was measured in the room, so the next build looks again.</summary>
        public void ForgetRoom() => segments.Clear();

        /// <summary>
        /// Where the road passes a placed point. At the foot of a ramp this can be a few centimetres above the
        /// point itself. Needs at least two points.
        /// </summary>
        public Vector3 AtPoint(int index) =>
            samples[index < segments.Count ? segments[index].first : samples.Count - 1].position;

        /// <summary>The road at a distance from the start. On a closed loop the distance wraps around.</summary>
        public TrackSample Evaluate(float distance)
        {
            if (samples.Count == 0) return default;
            distance = IsClosed ? Mathf.Repeat(distance, Length) : Mathf.Clamp(distance, 0f, Length);

            int low = 0;
            int high = samples.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (samples[middle].distance <= distance) low = middle;
                else high = middle - 1;
            }

            TrackSample from = samples[low];
            bool atEnd = low == samples.Count - 1;
            if (atEnd && !IsClosed) return from;

            TrackSample to = samples[atEnd ? 0 : low + 1];
            float end = atEnd ? Length : to.distance;
            float t = Mathf.InverseLerp(from.distance, end, distance);
            from.position = Vector3.Lerp(from.position, to.position, t);
            from.forward = Vector3.Slerp(from.forward, to.forward, t);
            from.right = Vector3.Slerp(from.right, to.right, t);
            from.up = Vector3.Slerp(from.up, to.up, t);
            from.half = Mathf.Lerp(from.half, to.half, t);
            from.distance = distance;
            return from;
        }

        /// <summary>How far along the road the closest spot is. Give a range to look only around one distance.</summary>
        public float Nearest(Vector3 spot, float around = 0f, float range = float.PositiveInfinity)
        {
            float found = around;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < samples.Count; i++)
            {
                float apart = Mathf.Abs(samples[i].distance - around);
                if (IsClosed) apart = Mathf.Min(apart, Length - apart);
                if (apart > range) continue;

                float gap = (samples[i].position - spot).sqrMagnitude;
                if (gap >= closest) continue;
                closest = gap;
                found = samples[i].distance;
            }
            return found;
        }

        /// <summary>
        /// Where cars can wait best for a start: level, straight and wide. They stand up to so many metres behind it, and need a road
        /// of this width.
        /// </summary>
        public float BestStart(float behind, float width = 0f)
        {
            const float Step = 0.1f;
            float best = 0f;
            float least = float.PositiveInfinity;
            for (float place = 0f; place < Length; place += Step)
            {
                float trouble = TroubleAt(place, behind, width);
                if (trouble >= least) continue;
                least = trouble;
                best = place;
            }
            return best;
        }

        /// <summary>How badly cars wait behind this place. 0 where the road is level, straight and wide enough.</summary>
        public float TroubleAt(float place, float behind, float width = 0f)
        {
            // As bad as each other: a slope of ten degrees, a bend with a radius of half a metre, and ten centimetres too little on each side.
            const float PerDegree = 0.1f;
            const float PerBend = 0.5f;
            const float PerMetre = 10f;
            const float Step = 0.1f;
            const float Ahead = 0.3f;
            float worst = 0f;
            for (float at = -behind; at <= Ahead; at += Step)
            {
                TrackSample road = Evaluate(place + at);
                worst = Mathf.Max(worst, Vector3.Angle(road.up, Vector3.up) * PerDegree + Mathf.Abs(road.bend) * PerBend + Mathf.Max(0f, width * 0.5f - road.half) * PerMetre);
            }
            return worst;
        }

        void MatchSegmentCount(int count)
        {
            while (segments.Count < count) segments.Add(new Segment());
            if (segments.Count > count) segments.RemoveRange(count, segments.Count - count);
        }

        // Step 1: a curve through the points.
        void LayOutCurve(IReadOnlyList<Vector3> points, float spacing)
        {
            spots.Clear();
            owner.Clear();
            for (int i = 0; i < segments.Count; i++)
            {
                Segment segment = segments[i];
                segment.first = spots.Count;
                TrackCurve.AddSpots(
                    PointOrMirror(points, i - 1), PointOrMirror(points, i), PointOrMirror(points, i + 1), PointOrMirror(points, i + 2),
                    spacing, spots);
                segment.count = spots.Count - segment.first;
                for (int k = 0; k < segment.count; k++) owner.Add(i);
            }
            if (IsClosed) return;

            spots.Add(points[points.Count - 1]);
            owner.Add(segments.Count - 1);
        }

        // Step 1b, only for a wide road: gentler bends. The inside edge is far from the middle, and where the road turns on the
        // spot it would run into itself.
        void RoundOff(float spacing)
        {
            int reach = Mathf.Max(1, Mathf.RoundToInt(RoundOver / spacing));
            for (int round = 0; round < 2; round++)
            {
                before.Clear();
                before.AddRange(spots);
                for (int i = 0; i < spots.Count; i++)
                {
                    // Near the ends of an open road there is less to look at on one side, so it looks at less on both.
                    int far = IsClosed ? reach : Mathf.Min(reach, Mathf.Min(i, spots.Count - 1 - i));
                    Vector3 sum = Vector3.zero;
                    for (int k = -far; k <= far; k++) sum += before[Neighbour(i, k)];
                    sum /= 2 * far + 1;
                    spots[i] = new Vector3(sum.x, spots[i].y, sum.z);
                }
            }
        }

        // Step 1c: nobody has to know how tight a bend may be. Where a car can't get around, the road takes a shortcut past the ball.
        void EaseBends(TrackSettings settings)
        {
            int count = spots.Count;
            int window = Mathf.Max(1, Mathf.RoundToInt(JudgeOver / settings.sampleStep));
            int reach = Mathf.Max(1, Mathf.RoundToInt(EaseOver / settings.sampleStep));
            float most = 0.95f / settings.minTurnRadius;
            if (count < 2 * window + 1) return;
            for (int round = 0; round < MostEasing; round++)
            {
                tight.Clear();
                bool isFine = true;
                for (int i = 0; i < count; i++)
                {
                    Vector2 here = TrackCurve.FromAbove(spots[i]);
                    Vector2 came = here - TrackCurve.FromAbove(spots[Neighbour(i, -window)]);
                    Vector2 goes = TrackCurve.FromAbove(spots[Neighbour(i, window)]) - here;
                    bool isTight = Vector2.Angle(came, goes) * Mathf.Deg2Rad > most * 0.5f * (came.magnitude + goes.magnitude);
                    tight.Add(isTight ? 1f : 0f);
                    isFine &= !isTight;
                }
                if (isFine) return;
                before.Clear();
                before.AddRange(spots);
                for (int i = 0; i < count; i++)
                {
                    float share = 0f;
                    for (int k = -reach; k <= reach; k++) share = Mathf.Max(share, tight[Neighbour(i, k)] * (1f - Mathf.Abs(k) / (reach + 1f)));
                    if (share <= 0f || !IsClosed && (i == 0 || i == count - 1)) continue;
                    Vector3 middle = (before[Neighbour(i, -2)] + before[Neighbour(i, -1)] + before[Neighbour(i, 1)] + before[Neighbour(i, 2)]) * 0.25f;
                    spots[i] = new Vector3(Mathf.Lerp(spots[i].x, middle.x, share), spots[i].y, Mathf.Lerp(spots[i].z, middle.z, share));
                }
            }
        }

        // An open track has nothing before its first point or after its last one, so mirror the neighbour.
        // That keeps the ends straight.
        Vector3 PointOrMirror(IReadOnlyList<Vector3> points, int index)
        {
            int count = points.Count;
            if (IsClosed) index = (index + count) % count;
            if (index < 0) return 2f * points[0] - points[1];
            if (index >= count) return 2f * points[count - 1] - points[count - 2];
            return points[index];
        }

        // Step 2: find the real surface under the track, so it stays on top of ramps and boards.
        void FollowRoom(TrackSettings settings, ISurfaceProbe room)
        {
            floor.Clear();
            for (int i = 0; i < spots.Count; i++)
            {
                Segment segment = segments[owner[i]];
                int k = i - segment.first;
                bool isPoint = k == 0 || k == segment.count;
                float lowest = isPoint ? spots[i].y : float.NegativeInfinity;
                if (room != null)
                {
                    if (!segment.surface.TryGet(k, spots[i], out float surface))
                    {
                        surface = LookDown(i, settings, room);
                        segment.surface.Set(k, spots[i], surface);
                    }
                    lowest = Mathf.Max(lowest, surface);
                }
                floor.Add(lowest);
            }
        }

        // The highest surface under the left side, the middle and the right side of the road.
        float LookDown(int index, TrackSettings settings, ISurfaceProbe room)
        {
            Vector3 along = spots[Neighbour(index, 1)] - spots[Neighbour(index, -1)];
            along.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, along.normalized) * (settings.width * 0.45f);

            float highest = float.NegativeInfinity;
            for (int lane = -1; lane <= 1; lane++)
            {
                if (room.TryGetHeight(spots[index] + side * lane, LookFromAbove, LookBelow, out float surface))
                    highest = Mathf.Max(highest, surface + settings.lift);
            }
            return highest;
        }

        // Step 3: round off the start and end of ramps, without ever going below the surface.
        void SmoothHeights(TrackSettings settings)
        {
            int count = spots.Count;
            if (height.Length < count)
            {
                height = new float[count * 2];
                lift = new float[count * 2];
                average = new float[count * 2];
                joint = new float[count * 2];
                meets = new bool[count * 2];
            }

            int reach = Mathf.RoundToInt(settings.rampRounding / settings.sampleStep);
            for (int i = 0; i < count; i++) height[i] = Mathf.Max(spots[i].y, floor[i]);
            StartRampsEarly(settings);
            Soften(height, count, reach);

            // Softening also shaves the top off a ramp. Lift the road back over it, along with its
            // neighbours, so it stays one smooth curve.
            for (int i = 0; i < count; i++)
            {
                lift[i] = 0f;
                for (int k = -2 * reach; k <= 2 * reach; k++)
                {
                    int j = Neighbour(i, k);
                    lift[i] = Mathf.Max(lift[i], floor[j] - height[j]);
                }
            }
            Soften(lift, count, reach);

            for (int i = 0; i < count; i++)
            {
                Vector3 spot = spots[i];
                spot.y = Mathf.Max(height[i] + lift[i], floor[i]);
                spots[i] = spot;
            }
        }

        // Between the floor and a table there is often not enough way for a gentle ramp. Then the road leaves the floor sooner, and
        // comes back to it later.
        void StartRampsEarly(TrackSettings settings)
        {
            int count = spots.Count;
            float most = Mathf.Tan(settings.easySlope * Mathf.Deg2Rad);
            for (int i = 0; i < count; i++) lift[i] = height[i];
            for (int round = 0; round < (IsClosed ? 2 : 1); round++)
            {
                for (int i = 0; i < count; i++) lift[i] = Mathf.Max(lift[i], lift[Neighbour(i, -1)] - most * StepTo(i, -1));
                for (int i = count - 1; i >= 0; i--) lift[i] = Mathf.Max(lift[i], lift[Neighbour(i, 1)] - most * StepTo(i, 1));
            }

            // While an open road is still too short for that, its ends stay where the player put them.
            if (!IsClosed && Mathf.Max(lift[0] - height[0], lift[count - 1] - height[count - 1]) > MostLiftAtEnds) return;
            Array.Copy(lift, height, count);
        }

        float StepTo(int index, int step) => TrackCurve.FromAbove(spots[Neighbour(index, step)] - spots[index]).magnitude;

        // Replaces every value with the average around it, three times. That turns corners into curves.
        void Soften(float[] values, int count, int reach)
        {
            for (int round = 0; round < 3; round++)
            {
                for (int i = 0; i < count; i++)
                {
                    float sum = 0f;
                    for (int k = -reach; k <= reach; k++) sum += values[Neighbour(i, k)];
                    average[i] = sum / (2 * reach + 1);
                }
                Array.Copy(average, values, count);
            }
        }

        // Step 4: where the road meets another part of itself on the same level, bring both to one height. Then
        // they look like one joint, and a car rolls over it without a bump.
        void JoinLevels(TrackSettings settings)
        {
            int count = spots.Count;
            Array.Clear(joint, 0, count);
            Array.Clear(meets, 0, count);
            FindMeetings(settings);
            if (meetings.Count == 0) return;

            // The highest spot of a joint sets its height.
            for (int i = 0; i < count; i++) height[i] = spots[i].y;
            ShareLargest(height);
            for (int i = 0; i < count; i++) lift[i] = height[i] - spots[i].y;

            // On a slope that would lift the road a lot, so there both parts stay as they are.
            for (int i = 0; i < count; i++) average[i] = lift[i] > SameLevel ? 1f : 0f;
            ShareLargest(average);
            for (int i = 0; i < count; i++) if (average[i] > 0f) lift[i] = 0f;

            int ease = Mathf.Max(1, Mathf.RoundToInt(JointEase / settings.sampleStep));
            for (int i = 0; i < count; i++)
            {
                average[i] = lift[i];
                for (int k = 1; k <= ease && !meets[i]; k++)
                {
                    float left = 1f - (float)k / (ease + 1);
                    left = left * left * (3f - 2f * left);
                    average[i] = Mathf.Max(average[i], left * Mathf.Max(lift[Neighbour(i, k)], lift[Neighbour(i, -k)]));
                }
            }
            for (int i = 0; i < count; i++) spots[i] += Vector3.up * average[i];
        }

        // Gives every spot of a joint the largest value found in it. The value goes from one part to the other, and
        // along each part.
        void ShareLargest(float[] values)
        {
            for (int round = 0; round < 4; round++)
            {
                for (int m = 0; m < meetings.Count; m += 2)
                {
                    int a = meetings[m];
                    int b = meetings[m + 1];
                    values[a] = values[b] = Mathf.Max(values[a], values[b]);
                }
                for (int i = 0; i < spots.Count; i++) TakeLarger(values, i, Neighbour(i, -1));
                for (int i = spots.Count - 1; i >= 0; i--) TakeLarger(values, i, Neighbour(i, 1));
            }
        }

        void TakeLarger(float[] values, int index, int from)
        {
            if (meets[index] && meets[from]) values[index] = Mathf.Max(values[index], values[from]);
        }

        // Fills meetings with pairs of spots, one from each part.
        void FindMeetings(TrackSettings settings)
        {
            const int Stride = 2;
            const int FadeSteps = 4;
            int count = spots.Count;
            int apart = Mathf.CeilToInt(SkipNearby / settings.sampleStep);
            float touching = settings.width * settings.width;
            float covering = touching * 0.5f;
            meetings.Clear();

            for (int i = 0; i < count; i += Stride)
            {
                int end = IsClosed ? Mathf.Min(count, i + count - apart) : count;
                for (int j = i + apart; j < end; j += Stride)
                {
                    Vector3 gap = spots[j] - spots[i];
                    float distance = gap.x * gap.x + gap.z * gap.z;
                    if (distance > touching || Mathf.Abs(gap.y) > SameLevel) continue;

                    meetings.Add(i);
                    meetings.Add(j);
                    meets[i] = meets[Neighbour(i, 1)] = meets[j] = meets[Neighbour(j, 1)] = true;
                    if (distance < covering) joint[i] = joint[Neighbour(i, 1)] = joint[j] = joint[Neighbour(j, 1)] = 1f;
                }
            }

            const float Fade = 1f / FadeSteps;
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < count; i++) joint[i] = Mathf.Max(joint[i], joint[Neighbour(i, -1)] - Fade);
                for (int i = count - 1; i >= 0; i--) joint[i] = Mathf.Max(joint[i], joint[Neighbour(i, 1)] - Fade);
            }
        }

        // Step 5: directions and distances.
        void WriteSamples()
        {
            float distance = 0f;
            for (int i = 0; i < spots.Count; i++)
            {
                if (i > 0) distance += Vector3.Distance(spots[i - 1], spots[i]);
                Vector3 forward = (spots[Neighbour(i, 1)] - spots[Neighbour(i, -1)]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                samples.Add(new TrackSample
                {
                    position = spots[i],
                    forward = forward,
                    right = right,
                    up = Vector3.Cross(forward, right),
                    distance = distance,
                    segment = owner[i],
                    joint = joint[i],
                });
            }
            Length = IsClosed ? distance + Vector3.Distance(spots[spots.Count - 1], spots[0]) : distance;

            for (int i = 0; i < samples.Count; i++)
            {
                TrackSample sample = samples[i];
                sample.bend = BendAround(i, 1);
                samples[i] = sample;
            }
        }

        float BendAround(int index, int window)
        {
            TrackSample before = samples[Neighbour(index, -window)];
            TrackSample after = samples[Neighbour(index, window)];
            float turn = Vector2.SignedAngle(TrackCurve.FromAbove(after.forward), TrackCurve.FromAbove(before.forward));
            float ground = TrackCurve.FromAbove(after.position - before.position).magnitude;
            return turn * Mathf.Deg2Rad / Mathf.Max(ground, 0.001f);
        }

        // Step 6: mark what a car can't drive.
        void FindIssues(TrackSettings settings, ISurfaceProbe room)
        {
            int window = Mathf.Max(1, Mathf.RoundToInt(JudgeOver / settings.sampleStep));
            for (int i = 0; i < samples.Count; i++)
            {
                TrackIssue found = room == null ? TrackIssue.None : CheckSpace(i, settings, room);

                Vector3 step = samples[Neighbour(i, window)].position - samples[Neighbour(i, -window)].position;
                float ground = TrackCurve.FromAbove(step).magnitude;
                float slope = Mathf.Atan2(Mathf.Abs(step.y), ground) * Mathf.Rad2Deg;
                if (slope > settings.maxSlope) found |= TrackIssue.TooSteep;

                if (Mathf.Abs(BendAround(i, window)) * settings.minTurnRadius > 1f) found |= TrackIssue.TurnTooTight;

                Mark(i, found);
            }
            FindLowCrossings(settings);
        }

        TrackIssue CheckSpace(int index, TrackSettings settings, ISurfaceProbe room)
        {
            Segment segment = segments[owner[index]];
            int k = index - segment.first;
            Vector3 road = spots[index];
            if (segment.space.TryGet(k, road, out TrackIssue found)) return found;

            if (room.IsBlocked(road + Vector3.up * CarHeight, CarRadius)) found = TrackIssue.SomethingInTheWay;
            else if (room.HasCeiling(road, settings.minHeadroom)) found = TrackIssue.NotEnoughHeadroom;
            segment.space.Set(k, road, found);
            return found;
        }

        // Where the track passes over itself, the car needs room below. Crossing at the same height is fine.
        void FindLowCrossings(TrackSettings settings)
        {
            int stride = Mathf.Max(1, Mathf.RoundToInt(JudgeOver / settings.sampleStep));
            float reach = settings.width * 0.9f;

            for (int i = 0; i < spots.Count; i += stride)
            {
                Vector3 here = spots[i];
                for (int j = i + stride; j < spots.Count; j += stride)
                {
                    Vector3 gap = spots[j] - here;
                    if (gap.x * gap.x + gap.z * gap.z > reach * reach) continue;

                    float apart = samples[j].distance - samples[i].distance;
                    if (IsClosed) apart = Mathf.Min(apart, Length - apart);
                    float drop = Mathf.Abs(gap.y);
                    if (apart < SkipNearby || drop < SameLevel || drop > settings.minHeadroom) continue;

                    for (int k = 0; k < stride; k++)
                    {
                        Mark(Neighbour(i, k), TrackIssue.NotEnoughHeadroom);
                        Mark(Neighbour(j, k), TrackIssue.NotEnoughHeadroom);
                    }
                }
            }
        }

        void Mark(int index, TrackIssue issue)
        {
            TrackSample sample = samples[index];
            sample.issues |= issue;
            samples[index] = sample;
            Issues |= issue;
        }

        // Step 7: as wide as wanted, but narrower in tight bends, beside another part of the road and next to real things.
        void Widen(TrackSettings settings, ISurfaceProbe room)
        {
            int count = samples.Count;
            if (half.Length < count) half = new float[count * 2];
            float usual = settings.width * 0.5f;
            float most = WantedWidth * 0.5f;
            for (int i = 0; i < count; i++) half[i] = usual;
            if (most > usual + 0.001f)
            {
                // The sharpest spot near by counts. An average would hide it.
                int window = Mathf.Max(1, Mathf.RoundToInt(JudgeOver / settings.sampleStep));
                for (int i = 0; i < count; i++) lift[i] = Mathf.Abs(BendAround(i, 2));
                for (int i = 0; i < count; i++)
                {
                    float sharpest = 0.001f;
                    for (int k = -window; k <= window; k++) sharpest = Mathf.Max(sharpest, lift[Neighbour(i, k)]);
                    half[i] = Mathf.Min(most, 1f / sharpest - InsideRadius);
                    if (room != null && half[i] > usual) half[i] = Mathf.Min(half[i], FreeSide(i, usual, half[i], 1f, room), FreeSide(i, usual, half[i], -1f, room));
                }
                KeepPartsApart(settings, usual);

                // Slowly, so nobody runs into a corner.
                for (int round = 0; round < 2; round++)
                {
                    for (int i = 0; i < count; i++) half[i] = Mathf.Min(half[i], half[Neighbour(i, -1)] + Flare * settings.sampleStep);
                    for (int i = count - 1; i >= 0; i--) half[i] = Mathf.Min(half[i], half[Neighbour(i, 1)] + Flare * settings.sampleStep);
                }
            }
            for (int i = 0; i < count; i++)
            {
                TrackSample sample = samples[i];
                sample.half = Mathf.Max(half[i], usual);
                samples[i] = sample;
            }
        }

        // How far the road can go to one side before something real is there, or before the table ends.
        float FreeSide(int index, float usual, float most, float side, ISurfaceProbe room)
        {
            TrackSample road = samples[index];
            bool liesOnSomething = room.TryGetHeight(road.position, 0.05f, 0.1f, out _);
            for (float reach = usual + WideStep; reach < most + WideStep; reach += WideStep)
            {
                Vector3 edge = road.position + road.right * (side * Mathf.Min(reach, most));
                bool isBlocked = room.IsBlocked(edge - road.right * (side * CarRadius) + Vector3.up * CarHeight, CarRadius);
                bool hasGround = room.TryGetHeight(edge, LookFromAbove, 0.1f, out float ground);
                if (isBlocked || hasGround && ground > edge.y + SideBump || liesOnSomething && !hasGround) return reach - WideStep;
            }
            return most;
        }

        // Two parts beside each other share the space between them.
        void KeepPartsApart(TrackSettings settings, float usual)
        {
            int count = samples.Count;
            int stride = Mathf.Max(1, Mathf.RoundToInt(0.1f / settings.sampleStep));
            float reach = WantedWidth + FreeBeside * 2f;
            for (int i = 0; i < count; i += stride)
            {
                for (int j = i + stride; j < count; j += stride)
                {
                    Vector3 gap = samples[j].position - samples[i].position;
                    float beside = gap.x * gap.x + gap.z * gap.z;
                    if (beside > reach * reach || Mathf.Abs(gap.y) > settings.minHeadroom) continue;
                    float along = samples[j].distance - samples[i].distance;
                    if (IsClosed) along = Mathf.Min(along, Length - along);

                    // The road just before and after is no other part. In a hairpin it comes back beside itself.
                    if (along < Mathf.Sqrt(beside) * 1.5f + 0.1f) continue;
                    float share = Mathf.Max(Mathf.Sqrt(beside) * 0.5f - FreeBeside, usual);
                    for (int k = 0; k < stride; k++)
                    {
                        int a = Neighbour(i, k), b = Neighbour(j, k);
                        half[a] = Mathf.Min(half[a], share);
                        half[b] = Mathf.Min(half[b], share);
                    }
                }
            }
        }

        // The sample some steps away. Wraps on a loop, stops at the ends of an open track.
        int Neighbour(int index, int steps)
        {
            int count = spots.Count;
            return IsClosed ? ((index + steps) % count + count) % count : Mathf.Clamp(index + steps, 0, count - 1);
        }

        sealed class Segment
        {
            public int first;
            public int count;
            public readonly Memory<float> surface = new Memory<float>();
            public readonly Memory<TrackIssue> space = new Memory<TrackIssue>();
        }

        // Asking the room is the slow part, so an answer is kept for as long as its spot stays where it is.
        sealed class Memory<T>
        {
            readonly List<Vector3> spots = new List<Vector3>();
            readonly List<T> answers = new List<T>();

            public bool TryGet(int index, Vector3 spot, out T answer)
            {
                bool known = index < spots.Count && (spots[index] - spot).sqrMagnitude < 1e-8f;
                answer = known ? answers[index] : default;
                return known;
            }

            public void Set(int index, Vector3 spot, T answer)
            {
                if (index == spots.Count)
                {
                    spots.Add(spot);
                    answers.Add(answer);
                    return;
                }
                spots[index] = spot;
                answers[index] = answer;
            }
        }
    }
}
