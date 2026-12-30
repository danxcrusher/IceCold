using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Something that bullets and explosions can break, such as an ice crate. Breakables does the work.</summary>
    [RequireComponent(typeof(MeshRenderer), typeof(Collider))]
    public sealed class Breakable : MonoBehaviour
    {
        [Tooltip("How much damage it takes. An assault rifle does 14 with every hit.")]
        [Min(1f)] public float health = 220f;
        [Tooltip("The pieces it breaks into, made by ShardBuilder. Together they have the shape of the whole thing.")]
        public Mesh[] pieces;
        [Tooltip("Where the middle of each piece is, seen from the foot of the whole thing.")]
        public Vector3[] spots;

        public float Left { get; set; }
        public bool IsBroken { get; private set; }

        void Awake() => Left = health;

        public void Vanish()
        {
            IsBroken = true;
            GetComponent<MeshRenderer>().enabled = false;
            // Nothing invisible may stay in the way.
            GetComponent<Collider>().enabled = false;
            if (TryGetComponent(out Cover cover)) cover.IsGone = true;
        }
    }
}
