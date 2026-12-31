using System;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The blizzard that closes in on the map. Its path comes from one number, the seed, so every player
    /// in an online match sees the same storm.
    /// </summary>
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

        const int RingPoints = 256;
        const int WallSides = 96;
        const float WallTop = 6f;
        const float WallRoot = 5f;

        readonly Vector3[] ring = new Vector3[RingPoints];
        readonly Vector3[] wallPoints = new Vector3[WallSides * 2];
        Mesh wallMesh;
        MatchManager match;
        System.Random dice;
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
        /// <summary>True when there is no storm in this match.</summary>
        public bool IsCalm { get; private set; }
        public bool IsFinished => phase >= phases.Length;

        /// <summary>Seconds until the storm has reached the next circle.</summary>
        public float SecondsToClosed => IsFinished ? 0f : phases[phase].wait + phases[phase].shrink - phaseTime;

        public float SecondsToChange
        {
            get
            {
                if (IsFinished) return 0f;
                Phase p = phases[phase];
                return IsShrinking ? p.wait + p.shrink - phaseTime : p.wait - phaseTime;
            }
        }

        public void Init(MatchManager owner, int seed, ModeRules rules)
        {
            match = owner;
            dice = new System.Random(seed);
            IsCalm = rules.Peaceful;
            phase = rules.StormSteps;
            phaseTime = damageTimer = 0f;
            Center = fromCenter = Vector3.zero;
            Radius = fromRadius = phase > 0 ? phases[phase - 1].radius : startRadius;
            nextRing.positionCount = RingPoints;
            nextRing.loop = true;
            PickNext();
            if (wallMesh == null) MakeWall();
            RefreshWall();
        }

        public bool IsOutside(Vector3 position) => !IsCalm && PlanarSqr(position, Center) > Radius * Radius;

        public void Tick(float dt)
        {
            if (IsCalm) return;
            // A slow frame can cross into the next phase, so carry the extra time over.
            for (phaseTime += dt; !IsFinished;)
            {
                Phase p = phases[phase];
                if (phaseTime >= p.wait)
                {
                    float t = Mathf.Clamp01((phaseTime - p.wait) / Mathf.Max(0.01f, p.shrink));
                    Center = Vector3.Lerp(fromCenter, NextCenter, t);
                    Radius = Mathf.Lerp(fromRadius, NextRadius, t);
                    RefreshWall();
                    if (t >= 1f) { Advance(phaseTime - p.wait - p.shrink); continue; }
                }
                break;
            }

            damageTimer += dt;
            if (damageTimer < 1f) return;
            damageTimer %= 1f;
            float damage = phases[Mathf.Min(phase, phases.Length - 1)].damagePerSecond;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                if (fighters[i].IsAlive && fighters[i].IsMine && IsOutside(fighters[i].Position))
                    fighters[i].TakeDamage(damage, null);
            }
        }

        void Advance(float extraTime)
        {
            phase++;
            phaseTime = extraTime;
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
            float reach = Mathf.Sqrt((float)dice.NextDouble()) * Mathf.Max(0f, room);
            float angle = (float)dice.NextDouble() * Mathf.PI * 2f;
            NextCenter = Center + new Vector3(Mathf.Cos(angle) * reach, 0f, Mathf.Sin(angle) * reach);

            bool visible = NextRadius > 0.5f && !IsCalm;
            nextRing.enabled = visible;
            if (!visible) return;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RingPoints;
                ring[i] = GroundMap.OnGround(NextCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * NextRadius, 0.25f);
            }
            nextRing.SetPositions(ring);
        }

        void RefreshWall()
        {
            float r = Mathf.Max(0.01f, Radius);
            for (int i = 0; i < WallSides; i++)
            {
                float a = i * Mathf.PI * 2f / WallSides;
                Vector3 p = GroundMap.OnGround(Center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                wallPoints[i * 2] = p + Vector3.down * WallRoot;
                wallPoints[i * 2 + 1] = p + Vector3.up * WallTop;
            }
            wallMesh.SetVertices(wallPoints);
            wallMesh.RecalculateBounds();
        }

        /// <summary>The wall is bent to follow the hills, so its points are moved instead of stretching one shape.</summary>
        void MakeWall()
        {
            wallMesh = new Mesh { name = "Storm Wall" };
            wallMesh.MarkDynamic();
            wallMesh.SetVertices(wallPoints);
            var triangles = new int[WallSides * 6];
            for (int i = 0; i < WallSides; i++)
            {
                int a = i * 2, b = (i + 1) % WallSides * 2, t = i * 6;
                triangles[t] = a; triangles[t + 1] = a + 1; triangles[t + 2] = b + 1;
                triangles[t + 3] = a; triangles[t + 4] = b + 1; triangles[t + 5] = b;
            }
            wallMesh.triangles = triangles;
            // How high up the curtain each point is, so the snow can thin out towards the top.
            var heights = new Vector2[WallSides * 2];
            for (int i = 0; i < WallSides; i++) heights[i * 2] = new Vector2(0f, -WallRoot / WallTop);
            for (int i = 0; i < WallSides; i++) heights[i * 2 + 1] = new Vector2(0f, 1f);
            wallMesh.uv = heights;
            wall.GetComponent<MeshFilter>().sharedMesh = wallMesh;
            wall.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            wall.localScale = Vector3.one;
        }

        void OnDestroy()
        {
            if (wallMesh != null) Destroy(wallMesh);
        }

        static float PlanarSqr(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
        }
    }
}
