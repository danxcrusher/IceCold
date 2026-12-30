using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Works out which moment of another player's game we should be showing now.
    /// Messages arrive unevenly over the internet, so we show everything a little late, just enough
    /// for the next message to be here in time. The worse the connection, the later we show it.
    /// </summary>
    public sealed class SenderClock
    {
        const double Forgotten = 5.0;
        const float SmallestDelay = 0.06f;
        const float LargestDelay = 0.6f;
        /// <summary>How much slower or faster than real time others may run while the clock finds its place.</summary>
        const double SlowDown = 0.25, SpeedUp = 0.12;
        const double Jump = 1.2;

        double sentTime;
        double heardAt = double.NegativeInfinity;
        double quickest;
        double shown;
        float unevenness;
        int frame = -1;
        ushort lastStamp;

        /// <summary>How late we show this player on purpose, in seconds.</summary>
        public float Delay => Mathf.Clamp(NetMatch.MoveInterval * 1.2f + unevenness, SmallestDelay, LargestDelay);

        /// <summary>Turns the short time stamp of a message into a time that keeps counting up.</summary>
        public double Hear(ushort stamp, double now)
        {
            bool first = double.IsNegativeInfinity(heardAt);
            double time = first || now - heardAt > Forgotten
                ? sentTime + (first ? 0.0 : now - heardAt)
                : sentTime + (short)(stamp - lastStamp) * 0.001;

            double travel = now - time;
            if (first) { quickest = travel; shown = time - Delay; }
            quickest = System.Math.Min(quickest, travel);
            unevenness = Mathf.Max(unevenness, (float)(travel - quickest));

            // A message that was overtaken by a newer one must not turn the clock back.
            if (first || time > sentTime) { sentTime = time; lastStamp = stamp; heardAt = now; }
            return time;
        }

        /// <summary>The moment to show in this frame. It never jumps; it only runs a little faster or slower.</summary>
        public double Now()
        {
            if (frame == Time.frameCount) return shown;
            frame = Time.frameCount;
            float dt = Time.unscaledDeltaTime;
            // Slowly, because every change here changes how fast the others seem to run.
            unevenness *= Mathf.Exp(-dt / 25f);
            quickest += dt * 0.005;

            double wanted = Time.unscaledTimeAsDouble - quickest - Delay;
            double behind = wanted - shown;
            if (System.Math.Abs(behind) > Jump) shown = wanted;
            else shown += dt * (1.0 + System.Math.Clamp(behind * 0.8, -SlowDown, SpeedUp));
            return shown;
        }
    }

    /// <summary>The last few places another player's fighter told us about, and the smooth path between them.</summary>
    public sealed class RemoteMotion
    {
        const int Kept = 16;
        /// <summary>
        /// A fighter that stands still falls silent. After a silence this long that began with standing still,
        /// it only just started moving. Any other silence means that messages got lost on the way.
        /// </summary>
        const double Pause = 0.2;
        /// <summary>How long a fighter keeps running, slower and slower, when no message arrives.</summary>
        const float LongestGuess = 0.4f;
        /// <summary>After a wrong guess a fighter slides to the right place no faster than this, in metres a second.</summary>
        const float SlideSpeed = 5f;
        const float TooFar = 9f;

        struct Place { public double time; public Vector2 spot; public float yaw; }

        readonly Place[] places = new Place[Kept];
        SenderClock clock;
        int count;
        Vector2 correction;

        public void Forget() { count = 0; clock = null; }

        /// <summary>How late this fighter is shown, in seconds.</summary>
        public float Delay => clock != null ? clock.Delay : 0f;

        /// <param name="shownNow">Where the fighter is on our screen, so that it glides to its new path.</param>
        public void Add(SenderClock sender, double time, Vector2 spot, float yaw, Vector2 shownNow)
        {
            if (sender != clock) { count = 0; correction = Vector2.zero; clock = sender; }
            if (count > 0 && time <= places[count - 1].time) return;

            Vector2 before = count > 0 ? At(clock.Now(), out _) : shownNow - correction;
            if (count == Kept) System.Array.Copy(places, 1, places, 0, --count);
            places[count++] = new Place { time = time, spot = spot, yaw = yaw };

            // If our guess was wrong, slide to the right place instead of jumping there.
            correction += before - At(clock.Now(), out _);
            if (correction.sqrMagnitude > TooFar * TooFar) correction = Vector2.zero;
        }

        public bool Show(float dt, out Vector2 spot, out float yaw)
        {
            if (count == 0) { spot = default; yaw = 0f; return false; }
            float left = correction.magnitude;
            if (left > 0.0001f) correction *= 1f - Mathf.Min(1f - Mathf.Exp(-10f * dt), SlideSpeed * dt / left);
            spot = At(clock.Now(), out yaw) + correction;
            return true;
        }

        Vector2 At(double time, out float yaw)
        {
            int next = 0;
            while (next < count && places[next].time < time) next++;
            if (next == 0) { yaw = places[0].yaw; return places[0].spot; }

            if (next == count)
            {
                // Nothing newer has arrived, so keep going the same way for a moment.
                Place newest = places[count - 1];
                yaw = newest.yaw;
                if (count < 2) return newest.spot;
                Place previous = places[count - 2];
                double gap = newest.time - previous.time;
                // Slowing down evenly, so that it does not stop with a jerk.
                float late = Mathf.Min((float)(time - newest.time), LongestGuess);
                float ahead = (late - late * late / (2f * LongestGuess)) / (float)gap;
                return newest.spot + (newest.spot - previous.spot) * ahead;
            }

            Place from = places[next - 1], to = places[next];
            bool stood = next < 2 || (from.spot - places[next - 2].spot).sqrMagnitude < 0.0004f;
            double start = stood && to.time - from.time > Pause ? to.time - NetMatch.MoveInterval : from.time;
            float t = Mathf.Clamp01((float)((time - start) / (to.time - start)));
            yaw = Mathf.LerpAngle(from.yaw, to.yaw, t);
            return Vector2.Lerp(from.spot, to.spot, t);
        }
    }
}
