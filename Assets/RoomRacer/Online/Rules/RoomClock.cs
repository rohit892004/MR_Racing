using System;

namespace RoomRacer.Online
{
    /// <summary>
    /// The same time on every device. It asks the server for the time again and again, and trusts the answers that came
    /// back the fastest, because those say most exactly when the server gave them.
    /// </summary>
    public sealed class RoomClock
    {
        const int Kept = 10;

        // Farther off than this it jumps, otherwise it runs a little faster or slower (seconds).
        const double Jump = 0.25;
        const double Hurry = 0.05;

        readonly double[] offsets = new double[Kept];
        readonly double[] trips = new double[Kept];
        int count;
        int next;
        double offset;
        double wanted;

        /// <summary>False until the first answer.</summary>
        public bool IsSet { get; private set; }

        /// <summary>There and back (seconds).</summary>
        public double Trip { get; private set; }

        /// <summary>The room's time. Local is this device's own clock (seconds).</summary>
        public double Now(double local) => local + offset;

        /// <summary>For the device that makes the time itself.</summary>
        public void Set(double local, double room)
        {
            offset = wanted = room - local;
            count = next = 0;
            Trip = 0.0;
            IsSet = true;
        }

        public void Forget()
        {
            count = next = 0;
            IsSet = false;
        }

        /// <summary>
        /// The room has moved to another server. Its clock went on, so the time is still about right, but old answers say
        /// nothing about the new way.
        /// </summary>
        public void AskAgain() => count = next = 0;

        /// <summary>The server's answer to a question that was sent at a time of this device's own clock.</summary>
        public void OnAnswer(double sentAt, double roomTime, double local)
        {
            double trip = local - sentAt;
            if (trip < 0.0 || trip > 5.0) return;
            bool isFirst = !IsSet;
            IsSet = true;
            offsets[next] = roomTime - (sentAt + local) * 0.5;
            trips[next] = trip;
            next = (next + 1) % Kept;
            count = Math.Min(count + 1, Kept);

            int best = 0;
            double sum = 0.0;
            for (int i = 0; i < count; i++)
            {
                sum += trips[i];
                if (trips[i] < trips[best]) best = i;
            }
            Trip = sum / count;
            wanted = offsets[best];
            if (isFirst || Math.Abs(wanted - offset) > Jump) offset = wanted;
        }

        /// <summary>Call this every frame.</summary>
        public void Tick(double time)
        {
            double most = time * Hurry;
            offset += Math.Max(-most, Math.Min(most, wanted - offset));
        }
    }
}
