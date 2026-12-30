using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Everything that really falls: ice pieces, empty magazines and bodies. The hills have no physics shape, so small
    /// patches of ground are made where something falls. All objects are used again and again, and there is a limit for
    /// each kind of device, so a big fight never makes the game slow.
    /// </summary>
    public sealed partial class LooseThings : MonoBehaviour
    {
        /// <summary>Bullets, sight and running fighters ignore this layer.</summary>
        public const int Layer = 2;
        /// <summary>Further from the middle of the screen than this nobody sees it.</summary>
        const float Seen = 32f;
        const float ShrinkSeconds = 0.5f;
        const int Patches = 8, Across = 7;
        const float Cell = 2f;

        static readonly int[] MostPieces = { 14, 30, 48 }, MostBodies = { 2, 4, 7 };

        sealed class Piece
        {
            public Transform place;
            public Rigidbody body;
            public BoxCollider box;
            public MeshFilter shape;
            public MeshRenderer look;
            public float until, size;
        }

        sealed class Patch
        {
            public MeshCollider body;
            public Mesh shape;
            public Vector3 middle;
            public float usedAt = float.NegativeInfinity;
        }

        [AutoStaticsCleanup] static LooseThings current;

        readonly Piece[] pieces = new Piece[48];
        readonly Patch[] patches = new Patch[Patches];
        readonly Vector3[] points = new Vector3[Across * Across];
        MatchManager match;
        PhysicsMaterial snow, ice;
        int bodies;

        /// <summary>How many pieces are lying around now. For tests.</summary>
        public static int PieceCount
        {
            get
            {
                int count = 0;
                if (current != null) foreach (Piece p in current.pieces) if (p != null && p.place.gameObject.activeSelf) count++;
                return count;
            }
        }

        public static int BodyCount => current == null ? 0 : current.bodies;

        void Awake()
        {
            current = this;
            match = GetComponentInParent<MatchManager>();
            snow = new PhysicsMaterial("Snow") { dynamicFriction = 0.75f, staticFriction = 0.85f, bounciness = 0.05f };
            ice = new PhysicsMaterial("Ice") { dynamicFriction = 0.08f, staticFriction = 0.1f, bounciness = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
        }

        void OnDestroy() { if (current == this) current = null; }

        public static bool IsSeen(Vector3 at)
        {
            if (current == null) return false;
            Vector3 from = current.match.Watched;
            float x = at.x - from.x, z = at.z - from.z;
            return x * x + z * z < Seen * Seen;
        }

        /// <summary>Asks for one of the few places for falling bodies. Give it back with ReturnBody.</summary>
        public static bool TakeBody(bool mustHave)
        {
            if (current == null || !mustHave && current.bodies >= MostBodies[SnowLight.Extras]) return false;
            current.bodies++;
            return true;
        }

        public static void ReturnBody() { if (current != null) current.bodies--; }

        /// <summary>Throws one object. It lies around for a while and then shrinks away.</summary>
        public static void Throw(Mesh shape, Material paint, Vector3 at, Quaternion turn, Vector3 speed, Vector3 spin, float seconds, float size = 1f)
        {
            if (current == null || shape == null || !IsSeen(at)) return;
            Ground(at);
            Piece p = current.Next();
            p.until = Time.time + seconds;
            p.size = size;
            p.shape.sharedMesh = shape;
            p.look.sharedMaterial = paint;
            p.box.center = shape.bounds.center;
            // Slightly smaller than it looks, so pieces that begin side by side do not push each other away.
            p.box.size = Vector3.Max(shape.bounds.size * 0.82f, Vector3.one * 0.02f);
            p.place.localScale = Vector3.one * size;
            p.place.SetPositionAndRotation(at, turn);
            p.place.gameObject.SetActive(true);
            p.body.position = at;
            p.body.rotation = turn;
            p.body.linearVelocity = speed;
            p.body.angularVelocity = spin;
            p.body.WakeUp();
        }

        Piece Next()
        {
            int most = MostPieces[SnowLight.Extras], best = 0;
            for (int i = 0; i < most; i++)
            {
                if (pieces[i] == null) return pieces[i] = Make();
                if (!pieces[i].place.gameObject.activeSelf) return pieces[i];
                if (pieces[i].until < pieces[best].until) best = i;
            }
            return pieces[best];
        }

        Piece Make()
        {
            var go = new GameObject("Piece") { layer = Layer };
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var p = new Piece { place = go.transform, shape = go.AddComponent<MeshFilter>(), look = go.AddComponent<MeshRenderer>(), box = go.AddComponent<BoxCollider>(), body = go.AddComponent<Rigidbody>() };
            p.body.mass = 2f;
            p.body.angularDamping = 0.4f;
            p.body.interpolation = RigidbodyInterpolation.Interpolate;
            p.body.maxDepenetrationVelocity = 2f;
            p.look.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return p;
        }

        void Update()
        {
            float now = Time.time;
            for (int i = 0; i < pieces.Length; i++)
            {
                Piece p = pieces[i];
                if (p == null || !p.place.gameObject.activeSelf) continue;
                float left = p.until - now;
                if (left <= 0f) p.place.gameObject.SetActive(false);
                else if (left < ShrinkSeconds)
                {
                    // Gun parts are measured from the grip, so shrink around the middle instead of around that.
                    Vector3 middle = p.place.TransformPoint(p.box.center);
                    p.place.localScale = Vector3.one * (p.size * left / ShrinkSeconds);
                    p.place.position += middle - p.place.TransformPoint(p.box.center);
                }
            }
        }

        void FixedUpdate()
        {
            for (int i = 0; i < pieces.Length; i++)
                if (pieces[i] != null && pieces[i].place.gameObject.activeSelf && !pieces[i].body.IsSleeping()) KeepAbove(pieces[i].body);
        }

        /// <summary>Something very fast can slip through the thin ground, or roll off the end of its patch.</summary>
        public static void KeepAbove(Rigidbody body)
        {
            Vector3 at = body.position;
            float ground = GroundMap.Height(at);
            if (at.y > ground - 0.05f) return;
            body.position = new Vector3(at.x, ground + 0.05f, at.z);
            Vector3 speed = body.linearVelocity;
            body.linearVelocity = new Vector3(speed.x * 0.7f, Mathf.Max(0f, speed.y), speed.z * 0.7f);
        }

        /// <summary>
        /// The same for one end of a part that hangs on joints. It only gets speed, because moving it would tear the
        /// joints apart.
        /// </summary>
        public static void LiftEnd(Rigidbody body, Vector3 end)
        {
            float deep = GroundMap.Height(end) + 0.02f - end.y;
            if (deep <= 0f) return;
            float missing = Mathf.Min(deep * 12f, 4f) - body.GetPointVelocity(end).y;
            if (missing <= 0f) return;
            Vector3 arm = end - body.worldCenterOfMass;
            body.linearVelocity += Vector3.up * (missing * 0.5f);
            if (arm.sqrMagnitude > 0.001f) body.angularVelocity += Vector3.Cross(arm, Vector3.up) * (missing * 0.5f / arm.sqrMagnitude);
        }

        /// <summary>Makes sure there is solid ground around a spot.</summary>
        public static void Ground(Vector3 at)
        {
            if (current == null) return;
            // The same grid as the map, so the solid ground is exactly the ground you see.
            var middle = new Vector3(Mathf.Round(at.x / Cell) * Cell, 0f, Mathf.Round(at.z / Cell) * Cell);
            Patch best = null;
            for (int i = 0; i < Patches; i++)
            {
                Patch p = current.patches[i] ??= current.MakePatch();
                if (Mathf.Abs(p.middle.x - middle.x) <= Cell && Mathf.Abs(p.middle.z - middle.z) <= Cell && p.usedAt >= 0f)
                {
                    p.usedAt = Time.time;
                    return;
                }
                if (best == null || p.usedAt < best.usedAt) best = p;
            }
            for (int z = 0; z < Across; z++)
                for (int x = 0; x < Across; x++)
                    current.points[z * Across + x] = GroundMap.OnGround(middle + new Vector3(x - Across / 2, 0f, z - Across / 2) * Cell);
            best.middle = middle;
            best.usedAt = Time.time;
            best.shape.vertices = current.points;
            if (best.shape.GetIndexCount(0) == 0) best.shape.triangles = Squares();
            best.shape.RecalculateBounds();
            best.body.sharedMesh = null;
            best.body.sharedMesh = best.shape;
            best.body.sharedMaterial = GroundMap.Snow(at) < 0.5f ? current.ice : current.snow;
        }

        Patch MakePatch()
        {
            var go = new GameObject("Ground Patch") { layer = Layer };
            go.transform.SetParent(transform, false);
            go.transform.position = Vector3.zero;
            return new Patch { body = go.AddComponent<MeshCollider>(), shape = new Mesh { name = "Ground Patch" } };
        }

        static int[] Squares()
        {
            var triangles = new int[(Across - 1) * (Across - 1) * 6];
            int t = 0;
            for (int z = 0; z < Across - 1; z++)
                for (int x = 0; x < Across - 1; x++)
                {
                    int a = z * Across + x, b = a + 1, c = a + Across, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = d;
                    triangles[t++] = a; triangles[t++] = d; triangles[t++] = b;
                }
            return triangles;
        }
    }
}
