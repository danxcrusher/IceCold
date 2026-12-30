using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The last knockout of a match in slow motion. Everything that uses game time slows down by itself: running,
    /// bullets, animation and physics. The camera, the sound and this clock run on real time, so it always ends.
    /// </summary>
    public sealed class FinalKill
    {
        const float Freeze = 0.1f, Slow = 1.6f, SpeedUp = 0.8f, Hold = 0.25f;
        const float SlowSpeed = 0.2f, FreezeSpeed = 0.03f;

        float normalStep;
        float time;

        public bool Active { get; private set; }
        public Combatant Victim { get; private set; }
        public MatchState Result { get; private set; }
        /// <summary>How often it was shown. Never more than once, because every match loads the scene again.</summary>
        public int Count { get; private set; }
        /// <summary>1 in the middle of the slow motion, 0 when it is over.</summary>
        public float Strength { get; private set; }

        /// <returns>False when this match already had its slow motion.</returns>
        public bool Begin(Combatant victim, MatchState result)
        {
            if (Count > 0) return false;
            Count++;
            Active = true;
            Victim = victim;
            Result = result;
            time = 0f;
            normalStep = Time.fixedDeltaTime;
            Sounds.Note(Sound.Final, 0.9f);
            Tick(0f);
            return true;
        }

        /// <param name="real">Real seconds since the last picture.</param>
        /// <returns>True at the moment it ends.</returns>
        public bool Tick(float real)
        {
            if (!Active) return false;
            // A stutter must not eat the best moment.
            time += Mathf.Min(real, 0.05f);
            float back = Mathf.SmoothStep(0f, 1f, (time - Freeze - Slow) / SpeedUp);
            Strength = Mathf.Clamp01(time / 0.12f) * (1f - back);
            SetSpeed(time < Freeze ? FreezeSpeed : Mathf.Lerp(SlowSpeed, 1f, back * back));
            SnowLight.SetDrama(Strength);
            if (time < Freeze + Slow + SpeedUp + Hold) return false;
            End();
            return true;
        }

        void SetSpeed(float speed)
        {
            Time.timeScale = speed;
            // Physics takes smaller steps, or falling bodies would move in jerks.
            Time.fixedDeltaTime = normalStep * Mathf.Max(speed, 0.1f);
            Sounds.SlowDown(speed);
        }

        /// <summary>Also called when the scene closes, because the speed of time outlives scenes.</summary>
        public void End()
        {
            if (!Active) return;
            Active = false;
            Strength = 0f;
            SetSpeed(1f);
            SnowLight.SetDrama(0f);
        }
    }
}
