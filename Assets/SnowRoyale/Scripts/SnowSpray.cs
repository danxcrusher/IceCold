using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Bits of snow that fly up from running feet and where bullets hit. All of them are one particle system.</summary>
    public sealed partial class SnowSpray : MonoBehaviour
    {
        const int Most = 220;
        static readonly Color32 Light = new Color32(236, 244, 255, 255), Blue = new Color32(178, 202, 236, 255);

        [SerializeField] Mesh piece;
        [SerializeField] Material paint;

        [AutoStaticsCleanup] static SnowSpray current;
        ParticleSystem pieces;

        void Awake()
        {
            current = this;
            pieces = gameObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = pieces.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Most;
            main.gravityModifier = 1.1f;
            ParticleSystem.EmissionModule emission = pieces.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = pieces.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule shrink = pieces.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var look = GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.mesh = piece;
            look.sharedMaterial = paint;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy() { if (current == this) current = null; }

        /// <summary>A foot kicks snow backwards. Deep snow flies higher.</summary>
        public static void Kick(Vector3 at, Vector3 forward, float deep)
        {
            if (current != null) current.Throw(at, forward * -0.9f, 2 + Mathf.RoundToInt(deep * 4f), 1.2f + deep, 0.09f + 0.05f * deep);
        }

        /// <summary>A bullet hit something with snow on it.</summary>
        public static void Hit(Vector3 at, Vector3 forward)
        {
            if (current != null) current.Throw(at, forward * -1.6f, 5, 1.8f, 0.13f);
        }

        /// <summary>A whole crate bursts, or a tree is shaken.</summary>
        public static void Burst(Vector3 at, Vector3 way, int count)
        {
            if (current != null) current.Throw(at, way, count, 3.2f, 0.2f, 0.6f);
        }

        void Throw(Vector3 at, Vector3 way, int count, float up, float size, float wide = 0.08f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 side = Random.insideUnitSphere;
                pieces.Emit(new ParticleSystem.EmitParams
                {
                    position = at + side * wide,
                    velocity = way * Random.Range(0.5f, 1.2f) + side * (0.7f + wide * 3f) + Vector3.up * (up * Random.Range(0.6f, 1.3f)),
                    rotation3D = side * 180f,
                    startLifetime = Random.Range(0.25f, 0.5f),
                    startSize = size * Random.Range(0.6f, 1.4f),
                    startColor = (i & 1) == 0 ? Blue : Light
                }, 1);
            }
        }
    }
}
