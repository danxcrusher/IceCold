using System.Collections.Generic;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Guns and power-ups lying on the snow. They come out of boxes, or from fighters who are out.</summary>
    public sealed class LootSystem : MonoBehaviour
    {
        sealed class Pickup
        {
            public int id;
            public Transform view;
            public MeshFilter filter, glow;
            public MeshRenderer look, shine;
            /// <summary>The light under guns, from the prefab.</summary>
            public Material gunShine;
            /// <summary>Null for a power-up.</summary>
            public WeaponData weapon;
            public PowerUp power;
            public Vector3 position;
        }

        const float PickupRadius = 1.6f;
        const float SpinRadius = 25f;

        [SerializeField] GameObject pickupPrefab;
        [Header("Power-ups")]
        [SerializeField] Mesh vest;
        [SerializeField] Mesh bolt;
        [SerializeField] Mesh drone;
        [SerializeField] Material paint;
        [Tooltip("For the coloured spot under power-ups.")]
        [SerializeField] Material shine;
        [Tooltip("The coloured spot under each kind of thing.")]
        [SerializeField] Mesh gunGlow, vestGlow, boltGlow, droneGlow;

        readonly List<Pickup> active = new List<Pickup>(96);
        readonly Stack<Pickup> spare = new Stack<Pickup>(32);

        /// <summary>Every gun on the ground has a number that is the same for all players.</summary>
        public int NextId { get; private set; }

        /// <summary>With a slow connection the referee's answer may take this long, in seconds.</summary>
        const float LongestAnswer = 8f;

        // The gun we already hold although the referee has not said yes yet, and the one to go back to if it says no.
        int askedId = -1;
        WeaponData askedFrom;
        Combatant askedBy;
        float askedAt;

        public void Clear()
        {
            for (int i = 0; i < active.Count; i++)
            {
                active[i].view.gameObject.SetActive(false);
                spare.Push(active[i]);
            }
            active.Clear();
            NextId = 0;
            askedId = -1;
        }

        public bool Contains(int id) => IndexOf(id) >= 0;

        public bool IsGun(int id)
        {
            int i = IndexOf(id);
            return i >= 0 && active[i].weapon != null;
        }

        /// <returns>The gun that was removed, or null if it was already gone.</returns>
        public WeaponData Remove(int id)
        {
            int i = IndexOf(id);
            if (i < 0) return null;
            WeaponData weapon = active[i].weapon;
            RemoveAt(i);
            return weapon;
        }

        /// <summary>The referee says who got something.</summary>
        public void Settle(int id, Combatant taker)
        {
            if (id == askedId)
            {
                askedId = -1;
                Combatant me = askedBy;
                // Somebody else was quicker, so we have to give it back.
                if (taker != me && me != null && me.IsAlive) me.Equip(askedFrom);
                return;
            }
            int i = IndexOf(id);
            if (i < 0) return;
            PowerUp power = active[i].power;
            WeaponData weapon = Remove(id);
            if (power != PowerUp.None && taker != null && taker.IsMine) taker.Use(power);
            if (weapon != null && taker != null && taker.IsMine) taker.Equip(weapon);
        }

        public void Drop(WeaponData weapon, Vector3 position) => Drop(weapon, position, NextId);

        public void Drop(PowerUp power, Vector3 position, int id)
        {
            Pickup p = power switch
            {
                PowerUp.Armor => Place(position, id, vest, paint, vestGlow),
                PowerUp.Speed => Place(position, id, bolt, paint, boltGlow),
                _ => Place(position, id, drone, paint, droneGlow),
            };
            p.power = power;
        }

        public void Drop(WeaponData weapon, Vector3 position, int id)
        {
            Pickup p = Place(position, id, weapon.mesh, weapon.material, gunGlow);
            p.weapon = weapon;
        }

        Pickup Place(Vector3 position, int id, Mesh mesh, Material material, Mesh glow)
        {
            NextId = Mathf.Max(NextId, id + 1);
            Pickup p;
            if (spare.Count > 0)
            {
                p = spare.Pop();
            }
            else
            {
                GameObject view = Instantiate(pickupPrefab, transform);
                p = new Pickup { view = view.transform, filter = view.GetComponentInChildren<MeshFilter>() };
                p.look = p.filter.GetComponent<MeshRenderer>();
                p.glow = p.view.Find("Glow").GetComponent<MeshFilter>();
                p.shine = p.glow.GetComponent<MeshRenderer>();
                p.gunShine = p.shine.sharedMaterial;
            }
            position = GroundMap.OnGround(position);
            p.id = id;
            p.weapon = null;
            p.power = PowerUp.None;
            p.position = position;
            p.filter.sharedMesh = mesh;
            p.glow.sharedMesh = glow;
            p.shine.sharedMaterial = glow == gunGlow ? p.gunShine : shine;
            if (material != null) p.look.sharedMaterial = material;
            // Guns are measured from the grip, so put the middle over the spot or long ones would swing around it.
            Transform gun = p.filter.transform;
            Vector3 middle = gun.localRotation * Vector3.Scale(mesh.bounds.center, gun.localScale);
            gun.localPosition = new Vector3(-middle.x, gun.localPosition.y, -middle.z);
            p.view.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, GroundMap.Normal(position)));
            p.view.gameObject.SetActive(true);
            active.Add(p);
            return p;
        }

        bool IsWanted(Pickup p, Combatant who) =>
            p.weapon != null ? who.Weapon.weaponClass == WeaponClass.Pistol : who.CanUse(p.power);

        /// <summary>The gun this fighter is standing on, or null.</summary>
        public WeaponData Peek(Combatant who)
        {
            int i = Nearest(who.Position, PickupRadius);
            return i < 0 ? null : active[i].weapon;
        }

        /// <summary>
        /// Takes the gun underfoot and leaves the old one behind, unless it was the starting pistol.
        /// Online the referee decides, but we hold the gun at once, so that it also feels quick on slow internet.
        /// </summary>
        public bool TryTake(Combatant who)
        {
            int i = Nearest(who.Position, PickupRadius);
            if (i < 0) return false;

            WeaponData old = who.Weapon;
            if (who.IsOnline)
            {
                if (NetMatch.Current == null || !who.MayAskForLoot()) return false;
                bool waiting = askedId >= 0 && Time.unscaledTime - askedAt < LongestAnswer;
                if (who.IsPlayer && waiting) return false;
                int id = active[i].id;
                // The referee's own answer comes at once, and it still has to find the gun on the ground.
                if (who.IsPlayer && !NetMatch.Current.IsOwner)
                {
                    askedId = id;
                    askedFrom = old;
                    askedBy = who;
                    askedAt = Time.unscaledTime;
                    who.Equip(active[i].weapon);
                    RemoveAt(i);
                }
                NetMatch.Current.AskForLootRpc(id, who.NetworkId, (byte)old.weaponClass);
                return true;
            }

            who.Equip(active[i].weapon);
            RemoveAt(i);

            if (old.weaponClass != WeaponClass.Pistol) Drop(old, who.Position);
            return true;
        }

        /// <summary>The nearest thing this bot can use.</summary>
        public bool TryFindNearest(Combatant who, float radius, out Vector3 position)
        {
            position = who.Position;
            float bestSqr = radius * radius;
            bool found = false;
            for (int i = 0; i < active.Count; i++)
            {
                float sqr = (active[i].position - who.Position).sqrMagnitude;
                if (sqr >= bestSqr || !IsWanted(active[i], who)) continue;
                bestSqr = sqr;
                position = active[i].position;
                found = true;
            }
            return found;
        }

        /// <summary>Power-ups work as soon as somebody who can use them walks over them.</summary>
        void Touch(Combatant who)
        {
            for (int i = 0; i < active.Count; i++)
            {
                Pickup p = active[i];
                if (p.power == PowerUp.None || (p.position - who.Position).sqrMagnitude > PickupRadius * PickupRadius || !who.CanUse(p.power)) continue;
                if (who.IsOnline)
                {
                    // The referee answers with who got it.
                    if (NetMatch.Current != null && who.MayAskForLoot()) NetMatch.Current.AskForLootRpc(p.id, who.NetworkId, (byte)who.Weapon.weaponClass);
                    return;
                }
                who.Use(p.power);
                RemoveAt(i);
                return;
            }
        }

        public void Tick(float dt, Vector3 focus, IReadOnlyList<Combatant> fighters)
        {
            // Everybody gets a turn often enough, and it costs little on small phones.
            for (int i = Time.frameCount % 3; i < fighters.Count; i += 3)
                if (fighters[i].IsAlive && fighters[i].IsMine) Touch(fighters[i]);
            for (int i = 0; i < active.Count; i++)
            {
                Pickup p = active[i];
                if ((p.position - focus).sqrMagnitude > SpinRadius * SpinRadius) continue;
                // A vest and a bolt are flat, so they only swing and always show their good side.
                if (p.power == PowerUp.None || p.power == PowerUp.Uav) p.view.Rotate(0f, 90f * dt, 0f);
                else p.view.rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2.5f + p.id) * 35f, 0f);
            }
        }

        void RemoveAt(int i)
        {
            Pickup p = active[i];
            p.view.gameObject.SetActive(false);
            active[i] = active[active.Count - 1];
            active.RemoveAt(active.Count - 1);
            spare.Push(p);
        }

        int IndexOf(int id)
        {
            for (int i = 0; i < active.Count; i++)
                if (active[i].id == id) return i;
            return -1;
        }

        /// <summary>The nearest gun.</summary>
        int Nearest(Vector3 from, float radius)
        {
            int best = -1;
            float bestSqr = radius * radius;
            for (int i = 0; i < active.Count; i++)
            {
                float sqr = (active[i].position - from).sqrMagnitude;
                if (sqr >= bestSqr || active[i].weapon == null) continue;
                bestSqr = sqr;
                best = i;
            }
            return best;
        }
    }
}
