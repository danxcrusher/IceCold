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

        MeshRenderer look;
        Material solid;
        MaterialPropertyBlock block;
        Vector3 foot;
        float scale;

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
        }

        /// <summary>True when this stands between a point and the camera.</summary>
        public bool Hides(Vector3 point, Vector3 camera)
        {
            if (IsGone) return false;
            float dx = camera.x - point.x, dz = camera.z - point.z;
            float ox = foot.x - point.x, oz = foot.z - point.z;
            // Where the line to the camera passes closest to the middle of this object, 0 at the point, 1 at the camera.
            float t = (ox * dx + oz * dz) / Mathf.Max(0.0001f, dx * dx + dz * dz);
            if (t <= 0f || t >= 1f) return false;
            float up = (point.y + (camera.y - point.y) * t - foot.y) / (height * scale);
            if (up < 0f || up > 1f) return false;
            float radius = Mathf.Lerp(bottomRadius, topRadius, up) * scale;
            ox -= dx * t;
            oz -= dz * t;
            return ox * ox + oz * oz < radius * radius;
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
