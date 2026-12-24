using System.Collections.Generic;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Guns lying on the snow.</summary>
    public sealed class LootSystem : MonoBehaviour
    {
        sealed class Pickup
        {
            public Transform view;
            public MeshFilter filter;
            public WeaponData weapon;
            public Vector3 position;
        }

        const float PickupRadius = 1.6f;
        const float SpinRadius = 25f;

        [SerializeField] GameObject pickupPrefab;

        readonly List<Pickup> active = new List<Pickup>(96);
        readonly Stack<Pickup> spare = new Stack<Pickup>(32);

        public void Drop(WeaponData weapon, Vector3 position)
        {
            Pickup p;
            if (spare.Count > 0)
            {
                p = spare.Pop();
            }
            else
            {
                GameObject view = Instantiate(pickupPrefab, transform);
                p = new Pickup { view = view.transform, filter = view.GetComponentInChildren<MeshFilter>() };
            }
            position.y = 0f;
            p.weapon = weapon;
            p.position = position;
            p.filter.sharedMesh = weapon.mesh;
            p.view.position = position;
            p.view.gameObject.SetActive(true);
            active.Add(p);
        }

        /// <summary>The gun this fighter is standing on, or null.</summary>
        public WeaponData Peek(Combatant who)
        {
            int i = Nearest(who.Position, PickupRadius);
            return i < 0 ? null : active[i].weapon;
        }

        /// <summary>Takes the gun underfoot and leaves the old one behind, unless it was the starting pistol.</summary>
        public bool TryTake(Combatant who)
        {
            int i = Nearest(who.Position, PickupRadius);
            if (i < 0) return false;

            Pickup p = active[i];
            WeaponData old = who.Weapon;
            who.Equip(p.weapon);

            p.view.gameObject.SetActive(false);
            active[i] = active[active.Count - 1];
            active.RemoveAt(active.Count - 1);
            spare.Push(p);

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
