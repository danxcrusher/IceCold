using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Bird's-eye camera: high up, tilted down, following the player and leaning toward where they aim.
    /// It moves closer or further by itself so phones and computers both see enough of the map.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        [Tooltip("How much the camera looks down on a normal wide screen. 90 is straight down. At 40 you see about as far up and down as left and right.")]
        [SerializeField, Range(30f, 85f)] float lookDown = 40f;
        [Tooltip("The same on a very wide phone screen. It sees more at the sides, so it needs to see further up too.")]
        [SerializeField, Range(30f, 85f)] float lookDownWide = 36f;
        [Tooltip("How far the player stands above the middle of the screen, as a part of the view size. The camera sees further at the top than at the bottom, and this evens it out.")]
        [SerializeField, Range(0f, 0.4f)] float shift = 0.18f;
        [Tooltip("How softly the view zooms when you pick up a gun that sees further or less far. Bigger is slower.")]
        [SerializeField, Range(0f, 2f)] float zoomSmoothTime = 0.45f;
        [Tooltip("A small lens angle gives the flat, map-like look.")]
        [SerializeField, Range(15f, 60f)] float lensAngle = 30f;
        [Tooltip("How softly the camera follows. Bigger is slower and softer.")]
        [SerializeField, Range(0f, 0.6f)] float smoothTime = 0.15f;
        [Tooltip("How softly the view slides toward where you aim. Bigger is slower and softer.")]
        [SerializeField, Range(0f, 1f)] float aimSmoothTime = 0.4f;

        /// <summary>Width divided by height of a normal wide screen, and of a very wide phone.</summary>
        const float NormalScreen = 16f / 9f, WideScreen = 2.2f;

        Vector3 focus;
        Vector3 focusVelocity;
        Vector3 lead;
        Vector3 leadVelocity;
        Vector3 offset;
        float trauma;
        // Each gun has its own view size, see WeaponData.
        float viewSize = 24f;
        float zoomVelocity;

        [Header("The last knockout in slow motion")]
        [SerializeField, Range(20f, 60f)] float dramaTilt = 31f;
        [SerializeField, Range(4f, 18f)] float dramaView = 6.5f;

        float drama, dramaVelocity, dramaTime;
        Vector3 dramaSpot;

        public Camera View { get; private set; }

        void Awake()
        {
            View = GetComponent<Camera>();
            Frame();
        }

        public void Snap(Combatant target)
        {
            focus = GroundMap.OnGround(target.Position);
            viewSize = target.Weapon.viewSize;
            zoomVelocity = 0f;
            focusVelocity = lead = leadVelocity = Vector3.zero;
            Frame();
            transform.position = focus + offset;
        }

        public void Shake(float amount) => trauma = Mathf.Min(1f, trauma + amount * GameSettings.Get(Setting.Shake));

        /// <summary>Keeps trembling for as long as it is called.</summary>
        public void Rumble(float level) => trauma = Mathf.Max(trauma, level * GameSettings.Get(Setting.Shake));

        public void Follow(Combatant target, float dt)
        {
            // The aim slide is softer than the follow, so spinning around does not whip the whole view.
            Vector3 wantedLead = target.AimInput * target.Weapon.cameraLead;
            lead = Vector3.SmoothDamp(lead, wantedLead, ref leadVelocity, aimSmoothTime, Mathf.Infinity, dt);
            viewSize = Mathf.SmoothDamp(viewSize, target.Weapon.viewSize, ref zoomVelocity, zoomSmoothTime, Mathf.Infinity, dt);
            focus = Vector3.SmoothDamp(focus, GroundMap.OnGround(target.Position) + lead, ref focusVelocity, smoothTime, Mathf.Infinity, dt);
            Place(dt);
        }

        /// <summary>
        /// Metres from a fighter to the edge of the screen in one direction, while holding this gun and aiming that
        /// way. It uses a normal wide screen for everyone, so bullets fly just as far on every phone and computer.
        /// </summary>
        public float EdgeDistance(WeaponData weapon, Vector3 direction)
        {
            float lens = lensAngle * 0.5f * Mathf.Deg2Rad, down = lookDown * Mathf.Deg2Rad;
            float away = weapon.viewSize * 0.5f / Mathf.Tan(lens);
            float high = away * Mathf.Sin(down), back = away * Mathf.Cos(down);
            // The fighter stands this far above the middle of the screen.
            float above = weapon.viewSize * shift;
            float edge = float.MaxValue;
            if (direction.z > 0.001f) edge = (high / Mathf.Tan(down - lens) - back - above) / direction.z;
            else if (direction.z < -0.001f) edge = (back - high / Mathf.Tan(down + lens) + above) / -direction.z;
            // The sides of the screen spread out with distance, like everything the camera sees.
            float spread = Mathf.Tan(lens) * NormalScreen;
            float closing = Mathf.Abs(direction.x) - direction.z * Mathf.Cos(down) * spread;
            if (closing > 0.001f) edge = Mathf.Min(edge, (away + above * Mathf.Cos(down)) * spread / closing);
            return edge + weapon.cameraLead;
        }

        public void Settle(float dt) => Place(dt);

        /// <summary>Flies down to a fighter and slowly round it.</summary>
        /// <param name="real">Real seconds, because game time hardly moves meanwhile.</param>
        public void Watch(Vector3 spot, float real)
        {
            dramaSpot = dramaTime > 0f ? Vector3.Lerp(dramaSpot, spot, 1f - Mathf.Exp(-6f * real)) : spot;
            dramaTime += real;
            drama = Mathf.SmoothDamp(drama, 1f, ref dramaVelocity, 0.22f, Mathf.Infinity, real);
            Place(real);
        }

        /// <summary>Works out where the camera sits for this screen shape. Cheap enough to run every frame.</summary>
        void Frame()
        {
            float halfLens = lensAngle * 0.5f * Mathf.Deg2Rad;
            // On a tall screen the width is the short side, so back away until the width fits.
            float shortSide = Mathf.Min(1f, View.aspect);
            float ease = Mathf.SmoothStep(0f, 1f, drama);
            float down = Mathf.Lerp(Mathf.Lerp(lookDown, lookDownWide, Mathf.InverseLerp(NormalScreen, WideScreen, View.aspect)), dramaTilt, ease);
            float distance = Mathf.Lerp(viewSize, dramaView, ease) * 0.5f / (Mathf.Tan(halfLens) * shortSide);

            Quaternion look = Quaternion.Euler(down, (10f * dramaTime - 12f) * ease, 0f);
            offset = look * Vector3.back * distance + Vector3.back * (viewSize * shift * (1f - ease));
            transform.rotation = look;
            View.fieldOfView = lensAngle;

            // Only draw as far as the ground at the top of the screen, plus some for valleys and the storm wall.
            float topAngle = down * Mathf.Deg2Rad - halfLens;
            View.farClipPlane = offset.y / Mathf.Sin(topAngle) * Mathf.Cos(halfLens) + 60f;
        }

        void Place(float dt)
        {
            Frame();
            trauma = Mathf.Max(0f, trauma - dt * 2.5f);
            float shake = trauma * trauma * 0.6f;
            float t = Time.time * 28f;
            Vector3 jitter = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, t) - 0.5f) * shake;
            transform.position = Vector3.Lerp(focus, dramaSpot, Mathf.SmoothStep(0f, 1f, drama)) + offset + jitter;
        }
    }
}
