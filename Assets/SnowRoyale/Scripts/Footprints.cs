using System.Runtime.InteropServices;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnowRoyale
{
    /// <summary>
    /// Draws the footprints of every yeti. They fade a few seconds after the step, so a running yeti leaves a short
    /// trail. All prints are one mesh, drawn once. When it is full, the oldest print makes room for the newest.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed partial class Footprints : MonoBehaviour
    {
        const int Most = 256;
        static readonly int Life = Shader.PropertyToID("_Life");

        [StructLayout(LayoutKind.Sequential)]
        struct Corner
        {
            public Vector3 Position;
            public Vector2 Picture;
            public Vector4 About;
        }

        [Tooltip("Length and width of one print's square, in metres.")]
        [SerializeField] float size = 0.64f;
        [SerializeField] Light sun;

        [AutoStaticsCleanup] static Footprints current;

        readonly Corner[] corners = new Corner[4];
        Mesh mesh;
        MeshRenderer look;
        float life;
        float goneAt;
        int next;

        void Awake()
        {
            current = this;
            look = GetComponent<MeshRenderer>();
            look.enabled = false;
            life = look.sharedMaterial.GetFloat(Life);

            mesh = new Mesh { name = "Footprints" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Most * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            // Strength zero: nothing to see yet.
            mesh.SetVertexBufferData(new Corner[Most * 4], 0, 0, Most * 4);
            var triangles = new ushort[Most * 6];
            for (int i = 0; i < Most; i++)
            {
                int t = i * 6, v = i * 4;
                triangles[t] = (ushort)v;
                triangles[t + 1] = triangles[t + 3] = (ushort)(v + 2);
                triangles[t + 2] = triangles[t + 5] = (ushort)(v + 1);
                triangles[t + 4] = (ushort)(v + 3);
            }
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            Destroy(mesh);
        }

        void Update()
        {
            if (look.enabled && Time.time > goneAt) look.enabled = false;
        }

        /// <summary>Leaves one print, if there is snow here to step in.</summary>
        /// <param name="at">The middle of the foot.</param>
        /// <param name="toes">Which way the foot points.</param>
        /// <param name="who">Where the fighter stands.</param>
        public static void Press(Vector3 at, Vector3 toes, bool left, Vector3 who)
        {
            if (current == null) return;
            float snow = GroundMap.Snow(at);
            Sounds.Step(who, snow);
            toes.y = 0f;
            if (snow > 0.05f && toes.sqrMagnitude > 0.0001f) { current.Add(at, toes.normalized, left, snow); SnowSpray.Kick(GroundMap.OnGround(at, 0.05f), toes.normalized, GroundMap.Deep(at)); }
        }

        void Add(Vector3 at, Vector3 toes, bool left, float snow)
        {
            // The shader counts with this clock too. The other one starts again with every new match, and then all
            // prints look too old and are never seen.
            float now = Time.time;
            var side = new Vector3(toes.z, 0f, -toes.x);
            Vector3 shine = -sun.transform.forward;
            // Two hundredths of the picture towards the sun is about as wide as the wall of the print.
            var about = new Vector4(now, snow, Vector3.Dot(shine, side) * 0.02f, Vector3.Dot(shine, toes) * 0.04f);
            for (int i = 0; i < 4; i++)
            {
                float across = i & 1, along = i >> 1;
                corners[i].Position = GroundMap.OnGround(at + side * ((across - 0.5f) * size) + toes * ((along - 0.5f) * size), 0.015f);
                corners[i].Picture = new Vector2((across + (left ? 0f : 1f)) * 0.5f, along);
                corners[i].About = about;
            }
            mesh.SetVertexBufferData(corners, 0, next * 4, 4, 0,
                MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers);
            next = (next + 1) % Most;
            goneAt = now + life;
            look.enabled = true;
        }
    }
}
