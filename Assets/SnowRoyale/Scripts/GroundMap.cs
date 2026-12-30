using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Knows how high the snow is everywhere. Fighters, bullets, guns and the storm all ask this, so the hills
    /// need no physics shape of their own. Without a map in the scene the ground is simply flat.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed partial class GroundMap : MonoBehaviour
    {
        /// <summary>Ground rising this far above the straight line between two fighters stops shots and sight.</summary>
        public const float RidgeHeight = 1.8f;

        [Tooltip("Heights made by MapBuilder: two bytes for every grid point.")]
        [SerializeField] TextAsset heights;
        [Tooltip("Where the ice and the deep snow are, made by MapBuilder: one byte each for every point.")]
        [SerializeField] TextAsset ice;
        [SerializeField] int iceSize;
        [SerializeField] int size;
        [SerializeField] float cell = 2f;
        [SerializeField] float highest = 1f;

        static readonly int PictureId = Shader.PropertyToID("_GroundHeights"), PictureSizeId = Shader.PropertyToID("_GroundHeightsSize");
        [AutoStaticsCleanup] static GroundMap current;

        float[] grid;
        byte[] frozen;
        Texture2D picture;

        void Awake()
        {
            byte[] bytes = heights.bytes;
            grid = new float[size * size];
            for (int i = 0; i < grid.Length; i++)
                grid[i] = (bytes[i * 2] | bytes[i * 2 + 1] << 8) / 65535f * highest;
            if (ice != null) frozen = ice.bytes;
            current = this;

            // The mist lies on the hills, so the graphics chip needs the heights too.
            picture = new Texture2D(size, size, TextureFormat.RHalf, false, true) { name = "Heights", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var half = new ushort[grid.Length];
            for (int i = 0; i < grid.Length; i++) half[i] = Mathf.FloatToHalf(grid[i]);
            picture.SetPixelData(half, 0);
            picture.Apply(false, true);
            Shader.SetGlobalTexture(PictureId, picture);
            Shader.SetGlobalVector(PictureSizeId, new Vector4(size, cell, 0f, 0f));
        }

        void OnDestroy()
        {
            Destroy(picture);
            if (current == this) current = null;
        }

        public static float Height(Vector3 at) => current == null ? 0f : current.Sample(at.x, at.z);

        /// <summary>The same spot, standing on the snow.</summary>
        public static Vector3 OnGround(Vector3 at, float above = 0f)
        {
            at.y = Height(at) + above;
            return at;
        }

        /// <summary>1 on snow, 0 on ice, and in between along the shore.</summary>
        public static float Snow(Vector3 at) => 1f - Look(at, 0);

        /// <summary>1 where fresh snow lies deep, 0 where it is firm.</summary>
        public static float Deep(Vector3 at) => Look(at, 1);

        static float Look(Vector3 at, int which)
        {
            if (current == null || current.frozen == null) return 0f;
            int across = current.iceSize;
            float scale = across / ((current.size - 1) * current.cell);
            int x = Mathf.Clamp((int)(at.x * scale + across * 0.5f), 0, across - 1);
            int z = Mathf.Clamp((int)(at.z * scale + across * 0.5f), 0, across - 1);
            return current.frozen[(z * across + x) * 2 + which] / 255f;
        }

        /// <summary>The direction straight out of the slope.</summary>
        public static Vector3 Normal(Vector3 at)
        {
            if (current == null) return Vector3.up;
            const float reach = 0.8f;
            float x = current.Sample(at.x - reach, at.z) - current.Sample(at.x + reach, at.z);
            float z = current.Sample(at.x, at.z - reach) - current.Sample(at.x, at.z + reach);
            return new Vector3(x, reach * 2f, z).normalized;
        }

        /// <summary>True when a hill stands between two points that are already at eye height.</summary>
        public static bool RidgeBetween(Vector3 from, Vector3 to)
        {
            if (current == null) return false;
            int steps = Mathf.CeilToInt((to - from).magnitude / 2f);
            for (int i = 1; i < steps; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)i / steps);
                if (current.Sample(p.x, p.z) > p.y + RidgeHeight) return true;
            }
            return false;
        }

        /// <summary>Matches the drawn triangles exactly, so feet touch the snow.</summary>
        float Sample(float x, float z)
        {
            float half = (size - 1) * 0.5f;
            float gx = Mathf.Clamp(x / cell + half, 0f, size - 1.001f);
            float gz = Mathf.Clamp(z / cell + half, 0f, size - 1.001f);
            int ix = (int)gx, iz = (int)gz;
            float fx = gx - ix, fz = gz - iz;
            int i = iz * size + ix;
            float a = grid[i], b = grid[i + 1], c = grid[i + size], d = grid[i + size + 1];
            return fx > fz ? a + (b - a) * fx + (d - b) * fz : a + (d - c) * fx + (c - a) * fz;
        }
    }
}
