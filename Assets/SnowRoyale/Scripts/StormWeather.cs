using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The snowstorm you see outside the safe circle: flying flakes and blowing drifts. It blows hardest while the
    /// circle is closing. Only your own screen draws it, and only when a part of the storm is in view.
    /// </summary>
    public sealed class StormWeather : MonoBehaviour
    {
        static readonly int CircleId = Shader.PropertyToID("_StormCircle");
        static readonly int EyeId = Shader.PropertyToID("_StormEye");
        static readonly int MeId = Shader.PropertyToID("_StormMe");
        static readonly int WindId = Shader.PropertyToID("_StormWind");

        /// <summary>Further than any corner of the screen, in metres from the middle.</summary>
        const float InView = 48f;
        static readonly Vector3 Wind = new Vector3(-1f, -0.28f, 0.32f);

        [SerializeField] MatchManager match;
        [SerializeField] Renderer flakes;
        [SerializeField] Renderer fog;
        [Tooltip("Metres a second, while the storm waits and while it moves.")]
        [SerializeField] float calmWind = 17f;
        [SerializeField] float strongWind = 32f;

        float power;
        float deep;
        float blown;

        /// <summary>0 in the safe circle, 1 in the middle of the storm. Meant for the sound of the wind too.</summary>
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
            eye += down * ((eye.y - me.Position.y) / Mathf.Max(0.1f, -down.y));

            float x = eye.x - storm.Center.x, z = eye.z - storm.Center.z;
            bool seen = Mathf.Sqrt(x * x + z * z) + InView > storm.Radius;
            if (flakes.enabled != seen) flakes.enabled = fog.enabled = seen;
            // The front of the storm needs these too, and that can be further away on a big screen.
            Shader.SetGlobalVector(CircleId, new Vector4(storm.Center.x, storm.Center.z, storm.Radius, power));
            Shader.SetGlobalVector(EyeId, new Vector4(eye.x, eye.y, eye.z, deep));
            Shader.SetGlobalVector(MeId, me.Position);
            Shader.SetGlobalVector(WindId, Wind * blown);
        }
    }
}
