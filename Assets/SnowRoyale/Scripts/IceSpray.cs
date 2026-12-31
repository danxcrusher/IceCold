using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The guns shoot ice. This makes the crystals that a flying shard leaves behind and the splinters when it breaks.
    /// It is only for the eyes: BulletSystem decides what is hit. Everything is one particle system for the splinters
    /// and one for the frost, with a limit for each kind of device.
    /// </summary>
    public sealed partial class IceSpray : MonoBehaviour
    {
        static readonly int[] MostSplinters = { 110, 240, 400 };
        /// <summary>Metres between two crystals behind a shard.</summary>
        static readonly float[] Gaps = { 2.4f, 1.3f, 0.8f };
        static readonly Color32 Clear = new Color32(255, 255, 255, 255), Dark = new Color32(150, 190, 235, 255);
        static readonly Color Frost = new Color(0.3f, 0.62f, 0.95f, 0.5f);

        [SerializeField] Mesh splinter;
        [SerializeField] Material ice, frost;

        [AutoStaticsCleanup] static IceSpray current;
        ParticleSystem splinters, puffs;

        /// <summary>For tests.</summary>
        public static int Count => current == null ? 0 : current.splinters.particleCount;

        void Awake()
        {
            current = this;
            splinters = Make("Splinters", 400, ParticleSystemRenderMode.Mesh, ice, 1.2f, 0.1f);
            puffs = Make("Frost", 90, ParticleSystemRenderMode.Billboard, frost, 0f, 1.7f);
        }

        void OnDestroy() { if (current == this) current = null; }

        ParticleSystem Make(string label, int most, ParticleSystemRenderMode mode, Material paint, float gravity, float endSize)
        {
            var holder = new GameObject(label);
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, endSize));
            if (mode == ParticleSystemRenderMode.Billboard)
            {
                ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
                fade.enabled = true;
                var away = new Gradient();
                away.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                fade.color = away;
            }
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.renderMode = mode;
            if (mode == ParticleSystemRenderMode.Mesh) look.mesh = splinter;
            look.sharedMaterial = paint;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        /// <summary>Crystals that fall off a shard on its way.</summary>
        /// <param name="left">Metres until the next crystal. Each shard remembers its own.</param>
        public static void Trail(ref float left, Vector3 from, Vector3 path)
        {
            if (current == null) return;
            float length = path.magnitude;
            left -= length;
            if (left > 0f) return;
            float gap = Gaps[SnowLight.Extras];
            Vector3 way = path / length;
            while (left <= 0f)
            {
                Vector3 at = from + way * (length + left);
                left += gap * Random.Range(0.7f, 1.3f);
                if (!LooseThings.IsSeen(at) || current.splinters.particleCount >= MostSplinters[SnowLight.Extras]) continue;
                Vector3 side = Random.insideUnitSphere;
                current.Splinter(at + side * 0.07f, way * Random.Range(2f, 5f) + side * 0.8f, Random.Range(0.18f, 0.34f), Random.Range(0.22f, 0.42f), side);
                if (SnowLight.Extras > 0) current.Puff(at, way * 1.5f, 0.42f, 0.26f);
            }
        }

        /// <summary>A shard breaks on something.</summary>
        /// <param name="strong">1 for a normal gun.</param>
        public static void Shatter(Vector3 at, Vector3 way, float strong = 1f)
        {
            if (current == null || !LooseThings.IsSeen(at)) return;
            int count = Mathf.RoundToInt((SnowLight.Extras == 0 ? 5f : 9f) * strong);
            for (int i = 0; i < count; i++)
            {
                if (current.splinters.particleCount >= MostSplinters[SnowLight.Extras]) break;
                Vector3 side = Random.insideUnitSphere;
                // Most of it bounces back towards the shooter.
                Vector3 speed = way * Random.Range(-3.2f, 0.6f) + side * 3f + Vector3.up * Random.Range(1f, 3.4f);
                current.Splinter(at + side * 0.06f, speed, Random.Range(0.2f, 0.42f), Random.Range(0.3f, 0.6f), side);
            }
            current.Puff(at - way * 0.1f, way * -0.6f, 0.75f * Mathf.Sqrt(strong), 0.2f);
        }

        void Splinter(Vector3 at, Vector3 speed, float size, float seconds, Vector3 turn) =>
            splinters.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = speed, rotation3D = turn * 180f, angularVelocity3D = turn * 500f,
                startSize = size, startLifetime = seconds, startColor = turn.x > 0f ? Clear : Dark
            }, 1);

        void Puff(Vector3 at, Vector3 speed, float size, float seconds) =>
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = speed, startSize = size * Random.Range(0.8f, 1.2f), startLifetime = seconds, startColor = Frost
            }, 1);
    }
}
