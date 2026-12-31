using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>Draws the storm, the next circle, other fighters and your arrow on a map, all in one go.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapMarks : MaskableGraphic
    {
        const int Sides = 72;
        /// <summary>The storm is painted this far beyond its edge, in metres.</summary>
        const float Beyond = 900f;

        [SerializeField] Color32 inStorm = new Color32(96, 78, 214, 110);
        [SerializeField] Color32 stormEdge = new Color32(120, 96, 255, 255);
        [SerializeField] Color32 nextEdge = new Color32(255, 255, 255, 235);
        [SerializeField] Color32 foe = new Color32(255, 60, 50, 255);
        [SerializeField] Color32 me = new Color32(255, 150, 30, 255);
        [SerializeField] Color32 rim = new Color32(16, 24, 48, 255);
        [Tooltip("How big the arrow and the dots are, for a screen that is 900 high.")]
        [SerializeField] float size = 13f;

        MatchManager match;
        Vector2 middle;
        float perMetre;
        bool seesAll;

        /// <param name="centre">The spot in the world that is in the middle of the picture.</param>
        /// <param name="reach">Metres from there to the edge of the picture.</param>
        public void Show(MatchManager owner, Vector2 centre, float reach, bool all)
        {
            match = owner;
            middle = centre;
            perMetre = rectTransform.rect.width * 0.5f / reach;
            seesAll = all;
            SetVerticesDirty();
        }

        Vector2 On(Vector3 at) => new Vector2(at.x - middle.x, at.z - middle.y) * perMetre;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (match == null || match.Player == null) return;
            Storm storm = match.Storm;
            if (!storm.IsCalm)
            {
                Vector2 eye = On(storm.Center);
                float edge = storm.Radius * perMetre;
                Ring(mesh, eye, edge, edge + Beyond * perMetre, inStorm);
                Line(mesh, eye, edge, 3f, stormEdge);
                if (!storm.IsFinished) Line(mesh, On(storm.NextCenter), storm.NextRadius * perMetre, 2.5f, nextEdge);
            }
            if (seesAll)
            {
                IReadOnlyList<Combatant> fighters = match.Fighters;
                for (int i = 0; i < fighters.Count; i++)
                {
                    if (!fighters[i].IsAlive || fighters[i] == match.Player) continue;
                    Vector2 at = On(fighters[i].Position);
                    Dot(mesh, at, size * 0.66f, rim);
                    Dot(mesh, at, size * 0.48f, foe);
                }
            }
            Vector2 here = On(match.Player.Position);
            Arrow(mesh, here, match.Player.Yaw, size * 1.45f, rim);
            Arrow(mesh, here, match.Player.Yaw, size, me);
        }

        static void Line(VertexHelper mesh, Vector2 at, float radius, float width, Color32 colour) =>
            Ring(mesh, at, Mathf.Max(0f, radius - width * 0.5f), radius + width * 0.5f, colour);

        static void Ring(VertexHelper mesh, Vector2 at, float inner, float outer, Color32 colour)
        {
            int first = mesh.currentVertCount;
            for (int i = 0; i <= Sides; i++)
            {
                float turn = i * Mathf.PI * 2f / Sides;
                var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                mesh.AddVert(at + way * inner, colour, Vector4.zero);
                mesh.AddVert(at + way * outer, colour, Vector4.zero);
                if (i == 0) continue;
                int k = first + i * 2;
                mesh.AddTriangle(k - 2, k - 1, k + 1);
                mesh.AddTriangle(k - 2, k + 1, k);
            }
        }

        static void Dot(VertexHelper mesh, Vector2 at, float radius, Color32 colour)
        {
            const int Corners = 10;
            int first = mesh.currentVertCount;
            mesh.AddVert(at, colour, Vector4.zero);
            for (int i = 0; i < Corners; i++)
            {
                float turn = i * Mathf.PI * 2f / Corners;
                mesh.AddVert(at + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * radius, colour, Vector4.zero);
                mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % Corners);
            }
        }

        /// <summary>Points the way the yeti looks.</summary>
        static void Arrow(VertexHelper mesh, Vector2 at, float yaw, float length, Color32 colour)
        {
            float turn = yaw * Mathf.Deg2Rad;
            var ahead = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) * length;
            var side = new Vector2(ahead.y, -ahead.x);
            int first = mesh.currentVertCount;
            mesh.AddVert(at + ahead, colour, Vector4.zero);
            mesh.AddVert(at - ahead * 0.8f + side * 0.75f, colour, Vector4.zero);
            mesh.AddVert(at - ahead * 0.4f, colour, Vector4.zero);
            mesh.AddVert(at - ahead * 0.8f - side * 0.75f, colour, Vector4.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
