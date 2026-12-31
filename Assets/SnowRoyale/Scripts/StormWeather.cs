using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The snowstorm you see outside the safe circle: flying flakes, blowing drifts and an avalanche of powder snow
    /// that rolls along its front. It is wildest while the circle is closing. Only your own screen draws it, and only when a part of the storm is in view.
    /// </summary>
    public sealed class StormWeather : MonoBehaviour
    {
        static readonly int CircleId = Shader.PropertyToID("_StormCircle");
        static readonly int EyeId = Shader.PropertyToID("_StormEye");
        static readonly int MeId = Shader.PropertyToID("_StormMe");
        static readonly int WindId = Shader.PropertyToID("_StormWind");

        static readonly int ArcId = Shader.PropertyToID("_AvalancheArc");
        static readonly int GroundId = Shader.PropertyToID("_AvalancheGround");

        /// <summary>How many metres of the front are drawn, enough for the widest screen.</summary>
        const float FrontPiece = 80f;
        /// <summary>From this many metres away the ground trembles.</summary>
        const float TremblesFrom = 16f;
        /// <summary>Further than any corner of the screen, in metres from the middle.</summary>
        const float InView = 48f;
        /// <summary>From this many metres away you start to hear the storm.</summary>
        const float WindReach = 30f;
        static readonly Vector3 Wind = new Vector3(-1f, -0.28f, 0.32f);

        [SerializeField] MatchManager match;
        [SerializeField] Renderer flakes;
        [SerializeField] Renderer fog;
        [SerializeField] Renderer avalanche;
        [Tooltip("How hard the camera trembles right at the front.")]
        [SerializeField, Range(0f, 1f)] float tremble = 0.5f;
        [Tooltip("Metres a second, while the storm waits and while it moves.")]
        [SerializeField] float calmWind = 22f;
        [SerializeField] float strongWind = 46f;

        float power;
        float deep;
        float blown;
        float rolled;
        readonly float[] ground = new float[32];

        /// <summary>0 in the safe circle, 1 in the middle of the storm.</summary>
        public float Deep => deep;

        // After MatchManager has moved the camera.
        void LateUpdate()
        {
            Combatant me = match.Player;
            if (me == null) return;
            Storm storm = match.Storm;
            float dt = Time.deltaTime;
            power = Mathf.MoveTowards(power, storm.IsShrinking || storm.IsFinished ? 1f : 0.4f, dt * 0.4f);
            deep = Mathf.MoveTowards(deep, storm.IsOutside(me.Position) ? 1f : 0f, dt * 1.5f);
            blown += Mathf.Lerp(calmWind, strongWind, power) * dt;

            Transform view = match.CameraRig.View.transform;
            Vector3 eye = view.position, down = view.forward;
            eye += down * ((eye.y - match.Watched.y) / Mathf.Max(0.1f, -down.y));

            Vector3 away = me.Position - storm.Center;
            away.y = 0f;
            // Behind the front the roar gets a little quieter again.
            float ahead = storm.Radius - away.magnitude;
            Sounds.Weather(match.Watched, away, deep, ahead > 0f ? 1f - Mathf.Clamp01(ahead / WindReach) : Mathf.Lerp(1f, 0.6f, -ahead / WindReach), power);
            rolled += Mathf.Lerp(0.35f, 1.5f, Mathf.InverseLerp(0.4f, 1f, power)) * dt;
            if (me.IsAlive && match.State == MatchState.Running)
                match.CameraRig.Rumble(tremble * Mathf.InverseLerp(0.4f, 1f, power) * (1f - Mathf.Clamp01(Mathf.Abs(ahead) / TremblesFrom)));

            float x = eye.x - storm.Center.x, z = eye.z - storm.Center.z;
            bool seen = Mathf.Sqrt(x * x + z * z) + InView > storm.Radius;
            if (flakes.enabled != seen) flakes.enabled = fog.enabled = seen;
            RollFront(storm, x, z);
            // The front of the storm needs these too, and that can be further away on a big screen.
            Shader.SetGlobalVector(CircleId, new Vector4(storm.Center.x, storm.Center.z, storm.Radius, power));
            Shader.SetGlobalVector(EyeId, new Vector4(eye.x, eye.y, eye.z, deep));
            Shader.SetGlobalVector(MeId, me.Position);
            Shader.SetGlobalVector(WindId, new Vector4(Wind.x * blown, Wind.y * blown, Wind.z * blown, rolled));
        }

        /// <summary>Tells the clouds which part of the circle is on the screen, and how high the snow is there.</summary>
        void RollFront(Storm storm, float x, float z)
        {
            float away = Mathf.Sqrt(x * x + z * z);
            bool seen = storm.Radius > 0.5f && Mathf.Abs(away - storm.Radius) < InView;
            if (avalanche.enabled != seen) avalanche.enabled = seen;
            if (!seen) return;
            float round = 2f * Mathf.PI * storm.Radius;
            // A whole number of pieces fits round the circle, so that the clouds stay in place when you walk along it.
            float width = 2f * Mathf.PI / Mathf.Max(1, Mathf.FloorToInt(round / FrontPiece));
            float middle = Mathf.Atan2(z, x);
            for (int i = 0; i < ground.Length; i++)
            {
                float a = middle + ((float)i / (ground.Length - 1) - 0.5f) * width;
                ground[i] = GroundMap.Height(storm.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * storm.Radius);
            }
            // Slow phones draw fewer clouds, and a small circle needs fewer.
            float share = (SnowLight.Extras == 0 ? 0.4f : SnowLight.Extras == 1 ? 0.7f : 1f) * Mathf.Min(1f, round / FrontPiece);
            Shader.SetGlobalVector(ArcId, new Vector4(middle, width, share, 0f));
            Shader.SetGlobalFloatArray(GroundId, ground);
        }
    }
}
