using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Light that shots and explosions give for a moment: the flash itself, the glow on the snow below it, and the mist
    /// around it lighting up. All of it is brighter than white, so it glows where the device can show that.
    /// Real lamps would be far too slow for phones with thirty fighters shooting.
    /// </summary>
    public sealed partial class Flashes : MonoBehaviour
    {
        const int Most = 48, Lights = 4;
        static readonly int LightsId = Shader.PropertyToID("_FlashLights");
        /// <summary>The guns shoot ice, so their light is cold.</summary>
        static readonly Color Cold = new Color(0.16f, 0.6f, 1f);

        [SerializeField] Material glow;

        [AutoStaticsCleanup] static Flashes current;

        readonly Vector4[] lights = new Vector4[Lights];
        ParticleSystem flames, ground;
        int next;

        void Awake()
        {
            current = this;
            flames = Make("Flames", ParticleSystemRenderMode.Billboard);
            ground = Make("Lit Snow", ParticleSystemRenderMode.HorizontalBillboard);
            Shader.SetGlobalVectorArray(LightsId, lights);
        }

        void OnDestroy() { if (current == this) current = null; }

        ParticleSystem Make(string label, ParticleSystemRenderMode mode)
        {
            var holder = new GameObject(label);
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Most;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var out1 = new Gradient();
            out1.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.8f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = out1;
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.renderMode = mode;
            look.maxParticleSize = 2f;
            look.sharedMaterial = glow;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        public static void Shot(Vector3 muzzle, Vector3 way, WeaponData weapon)
        {
            if (current == null || !LooseThings.IsSeen(muzzle)) return;
            float strong = Mathf.Lerp(0.55f, 1.25f, Mathf.InverseLerp(7f, 60f, weapon.damage));
            current.Flame(muzzle + way * 0.1f, Vector3.zero, 1.15f * strong, 0.06f, 1f);
            current.Flame(muzzle + way * 0.45f, way * 2f, 0.75f * strong, 0.05f, 0.95f);
            current.Flame(muzzle + way * 0.75f, way * 3f, 0.45f * strong, 0.045f, 0.85f);
            current.Shine(muzzle + way * 0.3f, 3.6f * strong, 0.09f, 0.3f * strong);
        }

        public static void Blast(Vector3 at, float radius)
        {
            if (current == null || !LooseThings.IsSeen(at)) return;
            current.Flame(at + Vector3.up * 0.7f, Vector3.up, radius * 1.3f, 0.2f, 1f);
            current.Shine(at + Vector3.up * 0.6f, radius * 3.4f, 0.4f, 1.1f);
        }

        /// <summary>The last knockout of a match.</summary>
        public static void Impact(Vector3 at, Vector3 way)
        {
            if (current == null) return;
            for (int i = 0; i < 5; i++)
                current.Flame(at + way * (0.12f * i), way * (3f * i) + Vector3.up * 0.4f, 1.1f - i * 0.17f, 0.12f + 0.03f * i, 0.9f);
            current.Shine(at, 6f, 0.22f, 0.7f);
        }

        void Flame(Vector3 at, Vector3 speed, float size, float seconds, float bright) =>
            flames.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = speed, startSize = size * Random.Range(0.85f, 1.15f), startLifetime = seconds,
                rotation = Random.Range(0f, 360f), startColor = Cold * new Color(bright, bright, bright, 1f)
            }, 1);

        void Shine(Vector3 at, float wide, float seconds, float strength)
        {
            ground.Emit(new ParticleSystem.EmitParams
            {
                position = GroundMap.OnGround(at, 0.35f), velocity = Vector3.zero, startSize = wide, startLifetime = seconds,
                startColor = new Color(Cold.r, Cold.g, Cold.b, 1f) * new Color(0.3f, 0.3f, 0.3f, 1f)
            }, 1);
            lights[next] = new Vector4(at.x, at.y, at.z, Mathf.Max(lights[next].w * 0.5f, strength));
            next = (next + 1) % Lights;
        }

        void LateUpdate()
        {
            float fade = Mathf.Exp(-14f * Time.deltaTime);
            for (int i = 0; i < Lights; i++) lights[i].w *= fade;
            Shader.SetGlobalVectorArray(LightsId, lights);
        }
    }
}
