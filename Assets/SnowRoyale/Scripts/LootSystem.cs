using System.Collections.Generic;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Guns lying on the snow.</summary>
    public sealed class LootSystem : MonoBehaviour
    {
        sealed class Pickup
        {
            public int id;
            public Transform view;
            public MeshFilter filter;
            public MeshRenderer look;
            public WeaponData weapon;
            public Vector3 position;
        }

        const float PickupRadius = 1.6f;
        const float SpinRadius = 25f;

        [SerializeField] GameObject pickupPrefab;

        readonly List<Pickup> active = new List<Pickup>(96);
        readonly Stack<Pickup> spare = new Stack<Pickup>(32);

        /// <summary>Every gun on the ground has a number that is the same for all players.</summary>
        public int NextId { get; private set; }

        public void Clear()
        {
            for (int i = 0; i < active.Count; i++)
            {
                active[i].view.gameObject.SetActive(false);
                spare.Push(active[i]);
            }
            active.Clear();
            NextId = 0;
        }

        public bool Contains(int id) => IndexOf(id) >= 0;

        /// <returns>The gun that was removed, or null if it was already gone.</returns>
        public WeaponData Remove(int id)
        {
            int i = IndexOf(id);
            if (i < 0) return null;
            WeaponData weapon = active[i].weapon;
            RemoveAt(i);
            return weapon;
        }

        public void Drop(WeaponData weapon, Vector3 position) => Drop(weapon, position, NextId);

        public void Drop(WeaponData weapon, Vector3 position, int id)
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
            }
            position = GroundMap.OnGround(position);
            p.id = id;
            p.weapon = weapon;
            p.position = position;
            p.filter.sharedMesh = weapon.mesh;
            if (weapon.material != null) p.look.sharedMaterial = weapon.material;
            // Guns are measured from the grip, so put the middle over the spot or long ones would swing around it.
            Transform gun = p.filter.transform;
            Vector3 middle = gun.localRotation * Vector3.Scale(weapon.mesh.bounds.center, gun.localScale);
            gun.localPosition = new Vector3(-middle.x, gun.localPosition.y, -middle.z);
            p.view.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, GroundMap.Normal(position)));
            p.view.gameObject.SetActive(true);
            active.Add(p);
        }

        /// <summary>The gun this fighter is standing on, or null.</summary>
        public WeaponData Peek(Combatant who)
        {
            int i = Nearest(who.Position, PickupRadius);
            return i < 0 ? null : active[i].weapon;
        }

        /// <summary>
        /// Takes the gun underfoot and leaves the old one behind, unless it was the starting pistol.
        /// Online this only asks the referee, so the gun arrives a moment later.
        /// </summary>
        public bool TryTake(Combatant who)
        {
            int i = Nearest(who.Position, PickupRadius);
            if (i < 0) return false;

            WeaponData old = who.Weapon;
            if (who.IsOnline)
            {
                if (NetMatch.Current == null || !who.MayAskForLoot()) return false;
                NetMatch.Current.AskForLootRpc(active[i].id, who.NetworkId, (byte)old.weaponClass);
                return true;
            }

            who.Equip(active[i].weapon);
            RemoveAt(i);

            if (old.weaponClass != WeaponClass.Pistol) Drop(old, who.Position);
            return true;
        }

        public bool TryFindNearest(Vector3 from, float radius, out Vector3 position)
        {
            int i = Nearest(from, radius);
            position = i < 0 ? from : active[i].position;
            return i >= 0;
        }

        public void Tick(float dt, Vector3 focus)
        {
            for (int i = 0; i < active.Count; i++)
            {
                if ((active[i].position - focus).sqrMagnitude < SpinRadius * SpinRadius)
                    active[i].view.Rotate(0f, 90f * dt, 0f);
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

        int Nearest(Vector3 from, float radius)
        {
            int best = -1;
            float bestSqr = radius * radius;
            for (int i = 0; i < active.Count; i++)
            {
                float sqr = (active[i].position - from).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = i;
            }
            return best;
        }
    }
}
