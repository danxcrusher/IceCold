using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SnowRoyale
{
    /// <summary>
    /// Breaks ice crates and trees. Online the referee counts the damage and tells everyone when something breaks, so the
    /// same things are gone for everybody. Flying pieces are only for show, so each device throws its own.
    /// </summary>
    public sealed class Breakables : MonoBehaviour
    {
        /// <summary>Explosions are much better at breaking things than at hurting fighters.</summary>
        public const float BlastPower = 4f;
        /// <summary>No single hit counts for more than this. Bigger numbers from the internet are thrown away.</summary>
        const float MostDamage = 400f;
        const float PieceSeconds = 3.5f, BranchSeconds = 1.7f;
        const float ShakeDistance = 14f;
        const float TipSeconds = 0.9f, DropPull = 28f;
        /// <summary>Nothing is wider than this, measured from its foot.</summary>
        const float Widest = 5f;

        [Tooltip("The painted shadows on the snow. Those of broken things are taken away.")]
        [SerializeField] SceneryShadows shadows;

        /// <summary>A crate on its way down, because the one below it broke.</summary>
        sealed class Drop
        {
            public int thing;
            public BoxCollider body;
            public float restHeight, middle, speed;
        }

        /// <summary>A tree that is tipping over.</summary>
        sealed class Tip
        {
            public int thing;
            public Quaternion before;
            public Vector3 way, axis;
            public float time;
        }

        MatchManager match;
        Breakable[] all;
        /// <summary>Where everything stood at the start. Crates on top of each other have neighbouring numbers, from the bottom up.</summary>
        Vector3[] home;
        readonly Dictionary<Collider, int> byCollider = new Dictionary<Collider, int>(1024);
        readonly List<Drop> drops = new List<Drop>();
        readonly List<Tip> tips = new List<Tip>();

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
                return p.x != q.x ? p.x.CompareTo(q.x) : p.z != q.z ? p.z.CompareTo(q.z) : p.y.CompareTo(q.y);
            });
            home = Array.ConvertAll(all, b => b.transform.position);
            for (int i = 0; i < all.Length; i++)
                foreach (Collider body in all[i].GetComponents<Collider>()) byCollider.Add(body, i);
        }

        /// <summary>A bullet hit something that is not a fighter.</summary>
        /// <param name="real">False for bullets of other players, whose own game reports the damage.</param>
        /// <returns>False when it is nothing that can break.</returns>
        public bool Hit(Collider what, float damage, Vector3 at, Vector3 way, bool real)
        {
            if (!byCollider.TryGetValue(what, out int i) || all[i].IsBroken) return false;
            Sounds.Chip(at);
            if (!all[i].tree && all[i].pieces.Length > 0 && Random.value < 0.35f)
            {
                Mesh chip = all[i].pieces[Random.Range(0, all[i].pieces.Length)];
                LooseThings.Throw(chip, Paint(i), at, Random.rotation, (Random.onUnitSphere - way * 1.5f + Vector3.up * 2f) * 1.1f, Random.insideUnitSphere * 9f, 1.6f, 0.4f);
            }
            if (real) Wear(i, damage, way);
            return true;
        }

        /// <summary>An explosion that we are in charge of.</summary>
        public void Blast(Vector3 middle, float radius, float damage)
        {
            float reach = radius + Widest;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].IsBroken) continue;
                Vector3 to = all[i].transform.position - middle;
                if (to.x * to.x + to.z * to.z > reach * reach) continue;
                float distance = (all[i].GetComponent<Collider>().ClosestPoint(middle) - middle).magnitude;
                if (distance < radius) Wear(i, damage * BlastPower * Mathf.Lerp(1f, 0.35f, distance / radius), new Vector3(to.x, 0f, to.z).normalized * 1.6f);
            }
        }

        void Wear(int i, float damage, Vector3 way)
        {
            damage = Mathf.Min(damage, MostDamage);
            if (match.IsOnline)
            {
                if (NetMatch.Current != null) NetMatch.Current.HitCrateRpc((ushort)i, damage, new Vector2(way.x, way.z));
            }
            else if (TakeOff(i, damage))
            {
                Break(i, way);
                match.Spill(i, way);
            }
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
            Breakable thing = all[i];
            way = Vector3.ClampMagnitude(new Vector3(way.x, 0f, way.z), 2f);
            thing.Vanish();
            Settle(i);
            bool seen = LooseThings.IsSeen(thing.transform.position);
            if (thing.tree && seen)
            {
                Vector3 to = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.right;
                tips.Add(new Tip { thing = i, before = thing.transform.rotation, way = to, axis = Vector3.Cross(Vector3.up, to) });
                Sounds.Crack(thing.transform.position);
                return;
            }
            thing.GetComponent<MeshRenderer>().enabled = false;
            if (seen) Burst(i, way);
        }

        /// <summary>Where the thing from a broken box goes: its own place, or next to it when another box comes down there.</summary>
        public Vector3 SpotFor(int box, Vector3 way)
        {
            Vector3 foot = home[box];
            bool free = true;
            for (int k = box - 1; k >= 0 && home[k].x == foot.x && home[k].z == foot.z; k--) free &= all[k].IsBroken;
            for (int k = box + 1; k < all.Length && home[k].x == foot.x && home[k].z == foot.z; k++) free &= all[k].IsBroken;
            if (free) return foot;

            // Best on the side the bullet came from, because the one who shot is there.
            Physics.SyncTransforms();
            way.y = 0f;
            Vector3 back = way.sqrMagnitude > 0.01f ? -way.normalized : Vector3.back;
            float far = all[box].GetComponent<BoxCollider>().size.x * 0.5f * all[box].transform.lossyScale.x + 1.2f;
            int solid = Physics.DefaultRaycastLayers & ~(1 << LooseThings.Layer);
            for (int turn = 0; turn < 8; turn++)
            {
                float side = (turn + 1) / 2 * (turn % 2 == 0 ? 45f : -45f);
                Vector3 spot = foot + Quaternion.Euler(0f, side, 0f) * back * far;
                if (!Physics.CheckSphere(GroundMap.OnGround(spot, 1f), 0.6f, solid, QueryTriggerInteraction.Ignore)) return spot;
            }
            return foot + back * far;
        }

        /// <summary>The nearest box that is still whole.</summary>
        /// <returns>Its number, or -1.</returns>
        public int NearestBox(Vector3 from, float radius)
        {
            int best = -1;
            float bestSqr = radius * radius;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].tree || all[i].IsBroken) continue;
                float x = home[i].x - from.x, z = home[i].z - from.z, sqr = x * x + z * z;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = i;
            }
            return best;
        }

        /// <summary>Everything that stood on a broken crate comes down, on every device to exactly the same place.</summary>
        void Settle(int broken)
        {
            bool Together(int a, int b) => home[a].x == home[b].x && home[a].z == home[b].z;
            int first = broken, free = broken;
            while (first > 0 && Together(first - 1, broken)) first--;
            free = first;
            for (int k = first; k < all.Length && Together(k, broken); k++)
            {
                if (all[k].IsBroken) continue;
                float rest = home[free++].y;
                Transform place = all[k].transform;
                if (place.position.y <= rest + 0.01f) continue;
                Drop drop = drops.Find(d => d.thing == k);
                if (drop == null)
                {
                    var body = all[k].GetComponent<BoxCollider>();
                    drops.Add(drop = new Drop { thing = k, body = body, middle = body.center.y });
                }
                drop.restHeight = rest;
                Shape(drop);
            }
            // All crates look alike from above, so the shadow that is missing now is always the one of the highest place.
            if (shadows != null) shadows.Hide(home[free]);
        }

        /// <summary>The solid part is down at once, so nobody can step into the gap and get stuck.</summary>
        void Shape(Drop drop)
        {
            Transform place = all[drop.thing].transform;
            Vector3 middle = drop.body.center;
            middle.y = drop.middle + (drop.restHeight - place.position.y) / place.lossyScale.y;
            drop.body.center = middle;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int n = drops.Count - 1; n >= 0; n--)
            {
                Drop drop = drops[n];
                Breakable crate = all[drop.thing];
                if (crate.IsBroken) { drops.RemoveAt(n); continue; }
                drop.speed += DropPull * dt;
                Vector3 at = crate.transform.position;
                at.y = Mathf.Max(drop.restHeight, at.y - drop.speed * dt);
                crate.transform.position = at;
                Shape(drop);
                if (at.y > drop.restHeight) continue;
                drops.RemoveAt(n);
                if (crate.TryGetComponent(out Cover cover)) cover.Moved();
                Land(at, 0.3f, 14);
            }
            for (int n = tips.Count - 1; n >= 0; n--)
            {
                Tip tip = tips[n];
                Breakable tree = all[tip.thing];
                tip.time += dt;
                float t = Mathf.Min(1f, tip.time / TipSeconds);
                // Slowly at first and then faster and faster.
                tree.transform.rotation = Quaternion.AngleAxis(84f * t * t * (0.35f + 0.65f * t), tip.axis) * tip.before;
                if (t < 1f) continue;
                tips.RemoveAt(n);
                tree.GetComponent<MeshRenderer>().enabled = false;
                Burst(tip.thing, tip.way);
            }
        }

        void Land(Vector3 at, float shake, int snow)
        {
            if (!LooseThings.IsSeen(at)) return;
            SnowSpray.Burst(GroundMap.OnGround(at, 0.3f), Vector3.zero, snow);
            Sounds.Land(at);
            Shake(at, shake);
        }

        void Shake(Vector3 at, float strength)
        {
            float near = 1f - (match.Watched - at).magnitude / ShakeDistance;
            if (near > 0f) match.CameraRig.Shake(strength * near);
        }

        void Burst(int i, Vector3 way)
        {
            Breakable thing = all[i];
            Transform place = thing.transform;
            Material paint = Paint(i);
            float size = place.lossyScale.x;
            Vector3 middle = place.position + Vector3.up * (0.8f * size);
            for (int n = 0; n < thing.pieces.Length; n++)
            {
                Vector3 at = place.TransformPoint(thing.spots[n]);
                if (thing.tree)
                {
                    at.y = Mathf.Max(at.y, GroundMap.Height(at) + 0.5f);
                    LooseThings.Throw(thing.pieces[n], paint, at, place.rotation, way * Random.Range(0.5f, 2f) + Random.insideUnitSphere * 1.5f + Vector3.up * Random.Range(1f, 3f),
                        Random.insideUnitSphere * 2f, BranchSeconds + Random.value * 0.5f, size * 0.6f);
                    SnowSpray.Burst(at, way, 7);
                    continue;
                }
                Vector3 outward = (at - middle).normalized;
                LooseThings.Throw(thing.pieces[n], paint, at, place.rotation, outward * Random.Range(1.4f, 3.2f) + way * Random.Range(1f, 2.4f) + Vector3.up * Random.Range(0.8f, 3f),
                    Random.insideUnitSphere * 5f, PieceSeconds + Random.value, size);
            }
            if (thing.tree) Sounds.Land(place.position + way * 3f);
            else
            {
                SnowSpray.Burst(middle, way, 26);
                Sounds.Shatter(middle);
            }
            Shake(place.position, thing.tree ? 0.45f : 0.35f);
        }

        Material Paint(int i) => all[i].GetComponent<MeshRenderer>().sharedMaterial;
    }
}
