using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Something big enough to hide a fighter, such as a tree or a rock. SeeThrough fades it.</summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class Cover : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Cutoff = Shader.PropertyToID("_Cutoff");

        [Tooltip("See-through copy of the normal material.")]
        [SerializeField] Material ghost;
        [Tooltip("Size in metres: a round shape, wide at the bottom and narrower at the top.")]
        [SerializeField] float height = 2f;
        [SerializeField] float bottomRadius = 1f;
        [SerializeField] float topRadius = 1f;
        [Tooltip("For crooked shapes: balls that follow the branches (x, y, z and radius, before scaling). They replace the round shape above.")]
        [SerializeField] Vector4[] balls = new Vector4[0];

        MeshRenderer look;
        Material solid;
        MaterialPropertyBlock block;
        Vector3 foot;
        float scale;
        /// <summary>The balls where they really are, compared to the foot.</summary>
        Vector4[] placed;

        public Vector3 Foot => foot;
        /// <summary>It was broken, so it hides nothing any more.</summary>
        public bool IsGone { get; set; }
        /// <summary>1 is solid, lower is more see-through.</summary>
        public float Opacity { get; private set; } = 1f;

        void Awake()
        {
            look = GetComponent<MeshRenderer>();
            solid = look.sharedMaterial;
            foot = transform.position;
            scale = transform.lossyScale.y;
            placed = new Vector4[balls.Length];
            for (int i = 0; i < balls.Length; i++)
            {
                Vector3 at = transform.TransformPoint(balls[i]) - foot;
                placed[i] = new Vector4(at.x, at.y, at.z, balls[i].w * scale);
            }
        }

        /// <summary>It was put somewhere else.</summary>
        public void Moved() => foot = transform.position;

        /// <summary>True when this stands between a point and the camera.</summary>
        public bool Hides(Vector3 point, Vector3 camera)
        {
            if (IsGone) return false;
            if (placed.Length > 0) return HitsBall(point - foot, camera - foot);
            float dx = camera.x - point.x, dz = camera.z - point.z;
            float ox = foot.x - point.x, oz = foot.z - point.z;
            // Where the line to the camera passes closest to the middle of this object, 0 at the point, 1 at the camera.
            float t = (ox * dx + oz * dz) / Mathf.Max(0.0001f, dx * dx + dz * dz);
            if (t >= 1f) return false;
            // Big trees reach out over a fighter who stands in front of them, and they are widest near the ground.
            t = Mathf.Max(t, 0f);
            return Inside(t) || t > 0f && (Inside(t * 0.6f) || Inside(t * 0.25f));

            bool Inside(float along)
            {
                float up = (point.y + (camera.y - point.y) * along - foot.y) / (height * scale);
                if (up < 0f || up > 1f) return false;
                float radius = Mathf.Lerp(bottomRadius, topRadius, up) * scale, x = ox - dx * along, z = oz - dz * along;
                return x * x + z * z < radius * radius;
            }
        }

        bool HitsBall(Vector3 from, Vector3 to)
        {
            Vector3 line = to - from;
            float length = line.sqrMagnitude;
            for (int i = 0; i < placed.Length; i++)
            {
                Vector4 ball = placed[i];
                float x = ball.x - from.x, y = ball.y - from.y, z = ball.z - from.z;
                float t = Mathf.Clamp01((x * line.x + y * line.y + z * line.z) / length);
                x -= line.x * t;
                y -= line.y * t;
                z -= line.z * t;
                if (x * x + y * y + z * z < ball.w * ball.w) return true;
            }
            return false;
        }

        public void Fade(float opacity)
        {
            if (opacity == Opacity) return;
            Opacity = opacity;
            if (opacity >= 1f)
            {
                look.sharedMaterial = solid;
                look.SetPropertyBlock(null);
                return;
            }
            block ??= new MaterialPropertyBlock();
            Color colour = ghost.GetColor(BaseColor);
            colour.a *= opacity;
            block.SetColor(BaseColor, colour);
            // Leaves are cut out where the picture is too clear, so that limit has to drop together with the opacity.
            block.SetFloat(Cutoff, ghost.GetFloat(Cutoff) * opacity);
            look.sharedMaterial = ghost;
            look.SetPropertyBlock(block);
        }
    }
}
