using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SnowRoyale
{
    /// <summary>
    /// Breaks ice crates. Online the referee counts the damage and tells everyone when a crate breaks, so the same
    /// crates are gone for everybody. The flying pieces are only for show, so each device throws its own.
    /// </summary>
    public sealed class Breakables : MonoBehaviour
    {
        /// <summary>Explosions are much better at breaking things than at hurting fighters.</summary>
        public const float BlastPower = 4f;
        /// <summary>No single hit counts for more than this. Bigger numbers from the internet are thrown away.</summary>
        const float MostDamage = 400f;
        const float PieceSeconds = 3.5f;
        const float ShakeDistance = 14f;

        [Tooltip("The painted shadows on the snow. Those of broken crates are taken away.")]
        [SerializeField] SceneryShadows shadows;

        MatchManager match;
        Breakable[] all;
        readonly Dictionary<Collider, int> byCollider = new Dictionary<Collider, int>(256);

        public int Count => all.Length;
        public Breakable this[int i] => all[i];

        public void Init(MatchManager owner)
        {
            match = owner;
            all = FindObjectsByType<Breakable>();
            // Everybody needs the same numbers, so sort by something that is the same on every device.
            Array.Sort(all, (a, b) =>
            {
                Vector3 p = a.transform.position, q = b.transform.position;
                return p.x != q.x ? p.x.CompareTo(q.x) : p.z.CompareTo(q.z);
            });
            for (int i = 0; i < all.Length; i++) byCollider.Add(all[i].GetComponent<Collider>(), i);
        }

        /// <summary>A bullet hit something that is not a fighter.</summary>
        /// <param name="real">False for bullets of other players, whose own game reports the damage.</param>
        /// <returns>False when it is nothing that can break.</returns>
        public bool Hit(Collider what, float damage, Vector3 at, Vector3 way, bool real)
        {
            if (!byCollider.TryGetValue(what, out int i) || all[i].IsBroken) return false;
            Sounds.Chip(at);
            if (all[i].pieces.Length > 0 && Random.value < 0.35f)
            {
                Mesh chip = all[i].pieces[Random.Range(0, all[i].pieces.Length)];
                LooseThings.Throw(chip, Paint(i), at, Random.rotation, (Random.onUnitSphere - way * 1.5f + Vector3.up * 2f) * 1.1f, Random.insideUnitSphere * 9f, 1.6f, 0.28f);
            }
            if (real) Wear(i, damage, way);
            return true;
        }

        /// <summary>An explosion that we are in charge of.</summary>
        public void Blast(Vector3 middle, float radius, float damage)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].IsBroken) continue;
                Vector3 way = all[i].transform.position + Vector3.up * 0.8f - middle;
                float distance = Mathf.Max(0f, way.magnitude - 0.9f);
                if (distance < radius) Wear(i, damage * BlastPower * Mathf.Lerp(1f, 0.35f, distance / radius), way.normalized * 1.6f);
            }
        }

        void Wear(int i, float damage, Vector3 way)
        {
            damage = Mathf.Min(damage, MostDamage);
            if (match.IsOnline)
            {
                if (NetMatch.Current != null) NetMatch.Current.HitCrateRpc((ushort)i, damage, new Vector2(way.x, way.z));
            }
            else if (TakeOff(i, damage)) Break(i, way);
        }

        /// <summary>Only for whoever decides: the referee, or the one player when playing alone.</summary>
        /// <returns>True when that was too much for it.</returns>
        public bool TakeOff(int i, float damage)
        {
            // Written so that broken numbers from the internet are thrown away too.
            if (i < 0 || i >= all.Length || all[i].IsBroken || !(damage > 0f) || damage > MostDamage) return false;
            all[i].Left -= damage;
            return all[i].Left <= 0f;
        }

        public void Break(int i, Vector3 way)
        {
            if (i < 0 || i >= all.Length || all[i].IsBroken) return;
            Breakable crate = all[i];
            Transform place = crate.transform;
            Vector3 middle = place.position + Vector3.up * 0.8f;
            way = Vector3.ClampMagnitude(new Vector3(way.x, 0f, way.z), 2f);
            Material paint = Paint(i);
            crate.Vanish();
            if (shadows != null) shadows.Hide(place.position);
            if (!LooseThings.IsSeen(middle)) return;

            for (int n = 0; n < crate.pieces.Length; n++)
            {
                Vector3 at = place.TransformPoint(crate.spots[n]);
                Vector3 outward = (at - middle).normalized;
                LooseThings.Throw(crate.pieces[n], paint, at, place.rotation, outward * Random.Range(1.2f, 2.6f) + way * Random.Range(1f, 2.4f) + Vector3.up * Random.Range(0.8f, 3f),
                    Random.insideUnitSphere * 5f, PieceSeconds + Random.value, place.lossyScale.x);
            }
            SnowSpray.Burst(middle, way, 26);
            Sounds.Shatter(middle);
            float near = 1f - (match.Watched - middle).magnitude / ShakeDistance;
            if (near > 0f) match.CameraRig.Shake(0.35f * near);
        }

        Material Paint(int i) => all[i].GetComponent<MeshRenderer>().sharedMaterial;
    }
}
