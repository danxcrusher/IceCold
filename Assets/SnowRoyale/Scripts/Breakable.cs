using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Something that bullets and explosions can break: an ice crate or a tree. Breakables does the work.</summary>
    [RequireComponent(typeof(MeshRenderer), typeof(Collider))]
    public sealed class Breakable : MonoBehaviour
    {
        [Tooltip("How much damage it takes. An assault rifle does 14 with every hit.")]
        [Min(1f)] public float health = 110f;
        [Tooltip("It tips over before it bursts. Crates burst at once, and what stood on them drops down.")]
        public bool tree;
        [Tooltip("The pieces it breaks into, made by ShardBuilder. Together they have the shape of the whole thing.")]
        public Mesh[] pieces;
        [Tooltip("Where the middle of each piece is, seen from the foot of the whole thing.")]
        public Vector3[] spots;

        public float Left { get; set; }
        public bool IsBroken { get; private set; }

        void Awake() => Left = health;

        /// <summary>From now on nobody bumps into it. It can still be seen until its look is switched off.</summary>
        public void Vanish()
        {
            IsBroken = true;
            // Nothing invisible may stay in the way.
            foreach (Collider body in GetComponents<Collider>()) body.enabled = false;
            if (TryGetComponent(out Cover cover)) cover.IsGone = true;
        }
    }
}
