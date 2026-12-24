using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Tilted top-down camera that follows the player and leans toward where they aim.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] Vector3 offset = new Vector3(0f, 18f, -12f);
        [SerializeField] float smoothTime = 0.12f;

        Vector3 focus;
        Vector3 focusVelocity;
        float trauma;

        public Camera View { get; private set; }

        void Awake() => View = GetComponent<Camera>();

        public void Snap(Vector3 position)
        {
            focus = position;
            focusVelocity = Vector3.zero;
            transform.position = focus + offset;
        }

        public void Shake(float amount) => trauma = Mathf.Min(1f, trauma + amount);

        public void Follow(Combatant target, float dt)
        {
            Vector3 wanted = target.Position + target.AimInput * target.Weapon.cameraLead;
            focus = Vector3.SmoothDamp(focus, wanted, ref focusVelocity, smoothTime, Mathf.Infinity, dt);
            Place(dt);
        }

        public void Settle(float dt) => Place(dt);

        void Place(float dt)
        {
            trauma = Mathf.Max(0f, trauma - dt * 2.5f);
            float shake = trauma * trauma * 0.6f;
            float t = Time.time * 28f;
            Vector3 jitter = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, t) - 0.5f) * shake;
            transform.position = focus + offset + jitter;
        }
    }
}
