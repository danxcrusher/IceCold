using System;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>The blizzard that closes in on the map.</summary>
    public sealed class Storm : MonoBehaviour
    {
        [Serializable]
        public struct Phase
        {
            public float wait;
            public float shrink;
            public float radius;
            public float damagePerSecond;
        }

        [SerializeField] Transform wall;
        [SerializeField] LineRenderer nextRing;
        [SerializeField] float startRadius = 145f;
        [SerializeField] Phase[] phases =
        {
            new Phase { wait = 40f, shrink = 30f, radius = 75f, damagePerSecond = 2f },
            new Phase { wait = 30f, shrink = 25f, radius = 45f, damagePerSecond = 4f },
            new Phase { wait = 25f, shrink = 20f, radius = 25f, damagePerSecond = 7f },
            new Phase { wait = 20f, shrink = 15f, radius = 10f, damagePerSecond = 12f },
            new Phase { wait = 15f, shrink = 15f, radius = 0f, damagePerSecond = 20f },
        };

        const int RingPoints = 64;

        readonly Vector3[] ring = new Vector3[RingPoints];
        MatchManager match;
        Vector3 fromCenter;
        float fromRadius;
        float phaseTime;
        float damageTimer;
        int phase;

        public Vector3 Center { get; private set; }
        public float Radius { get; private set; }
        public Vector3 NextCenter { get; private set; }
        public float NextRadius { get; private set; }
        public bool IsShrinking => phase < phases.Length && phaseTime >= phases[phase].wait;
        public bool IsFinished => phase >= phases.Length;

        public float SecondsToChange
        {
            get
            {
                if (IsFinished) return 0f;
                Phase p = phases[phase];
                return IsShrinking ? p.wait + p.shrink - phaseTime : p.wait - phaseTime;
            }
        }

        public void Init(MatchManager owner)
        {
            match = owner;
            Center = fromCenter = Vector3.zero;
            Radius = fromRadius = startRadius;
            nextRing.positionCount = RingPoints;
            nextRing.loop = true;
            PickNext();
            RefreshWall();
        }

        public bool IsOutside(Vector3 position) => PlanarSqr(position, Center) > Radius * Radius;

        public void Tick(float dt)
        {
            if (!IsFinished)
            {
                phaseTime += dt;
                Phase p = phases[phase];
                if (phaseTime >= p.wait)
                {
                    float t = Mathf.Clamp01((phaseTime - p.wait) / Mathf.Max(0.01f, p.shrink));
                    Center = Vector3.Lerp(fromCenter, NextCenter, t);
                    Radius = Mathf.Lerp(fromRadius, NextRadius, t);
                    RefreshWall();
                    if (t >= 1f) Advance();
                }
            }

            damageTimer += dt;
            if (damageTimer < 1f) return;
            damageTimer -= 1f;
            float damage = phases[Mathf.Min(phase, phases.Length - 1)].damagePerSecond;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                if (fighters[i].IsAlive && IsOutside(fighters[i].Position))
                    fighters[i].TakeDamage(damage, null);
            }
        }

        void Advance()
        {
            phase++;
            phaseTime = 0f;
            fromCenter = Center;
            fromRadius = Radius;
            if (IsFinished) nextRing.enabled = false;
            else PickNext();
        }

        void PickNext()
        {
            NextRadius = phases[phase].radius;
            // Stay inside the current circle, and keep the first circle on the map.
            float room = Mathf.Min(Radius - NextRadius, match.MapHalfSize - NextRadius);
            Vector2 offset = UnityEngine.Random.insideUnitCircle * Mathf.Max(0f, room);
            NextCenter = Center + new Vector3(offset.x, 0f, offset.y);

            bool visible = NextRadius > 0.5f;
            nextRing.enabled = visible;
            if (!visible) return;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RingPoints;
                ring[i] = NextCenter + new Vector3(Mathf.Cos(a) * NextRadius, 0.06f, Mathf.Sin(a) * NextRadius);
            }
            nextRing.SetPositions(ring);
        }

        void RefreshWall()
        {
            wall.position = Center;
            float r = Mathf.Max(0.01f, Radius);
            wall.localScale = new Vector3(r, 1f, r);
        }

        static float PlanarSqr(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
        }
    }
}
