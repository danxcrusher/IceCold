using System;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Knows where the painted shadows of things that can break are. All shadows are joined into a few big meshes, so
    /// a single one cannot just be switched off. ShadowBuilder fills this in.
    /// </summary>
    public sealed class SceneryShadows : MonoBehaviour
    {
        [Serializable]
        public struct Spot
        {
            public Vector3 foot;
            public MeshFilter piece;
            public int first, count;
        }

        public Spot[] spots = Array.Empty<Spot>();

        /// <summary>Folds the shadow of the thing that stood here up into nothing.</summary>
        public void Hide(Vector3 foot)
        {
            foreach (Spot spot in spots)
            {
                if ((spot.foot - foot).sqrMagnitude > 0.01f) continue;
                // Unity makes our own copy of the mesh here, so the saved one stays whole.
                Mesh mesh = spot.piece.mesh;
                Vector3[] points = mesh.vertices;
                for (int i = 1; i < spot.count; i++) points[spot.first + i] = points[spot.first];
                mesh.vertices = points;
                return;
            }
        }
    }
}
