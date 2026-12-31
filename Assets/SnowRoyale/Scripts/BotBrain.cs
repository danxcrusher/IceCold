using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Drives one bot. Bots far from the player make decisions less often.</summary>
    public sealed class BotBrain
    {
        const float NearThink = 0.2f;
        const float FarThink = 0.7f;
        const float FarDistance = 35f;
        const float MaxSight = 19f;
        const float LootSearch = 45f, BoxSearch = 90f;
        /// <summary>From here a bot shoots at a box, in metres.</summary>
        const float BoxRange = 8f;
        const float TooCloseForGrenades = 5f;
        /// <summary>How often a bot that was just hurt tries to roll out of the way.</summary>
        const float RollChance = 0.12f;

        readonly MatchManager match;
        readonly Combatant self;

        Combatant target;
        Vector3 goal;
        Vector3 heading;
        Vector3 lastPosition;
        float nextThink;
        float aimError;
        float throwError;
        float reactAt;
        float strafe = 1f;
        float stuckTime;
        /// <summary>The box it wants to open, or -1.</summary>
        int box = -1;
        float noBoxUntil;

        public BotBrain(MatchManager owner, Combatant body)
        {
            match = owner;
            self = body;
            goal = lastPosition = body.Position;
            // Spread the first decisions out so 29 bots never think on the same frame.
            nextThink = Random.Range(0f, FarThink);
        }

        public void Tick(float dt, float time, Vector3 playerPosition)
        {
            if (time >= nextThink)
            {
                bool far = (self.Position - playerPosition).sqrMagnitude > FarDistance * FarDistance;
                float interval = far ? FarThink : NearThink;
                nextThink = time + interval;
                Think(time, interval);
            }

            self.MoveInput = heading;
            if (target == null || !target.IsAlive)
            {
                if (OpenBox()) return;
                self.AimInput = Vector3.zero;
                self.WantsFire = false;
                return;
            }

            Vector3 toTarget = Planar(target.Position - self.Position);
            self.AimInput = Quaternion.Euler(0f, aimError, 0f) * toTarget.normalized;
            float distance = toTarget.magnitude;
            self.AimDistance = distance + throwError;
            self.WantsFire = !match.Rules.Peaceful && time >= reactAt && distance < Sight(toTarget)
                && (!self.Weapon.Explodes || distance > TooCloseForGrenades);
        }

        /// <summary>Shoots at the box it stands in front of.</summary>
        bool OpenBox()
        {
            if (box < 0 || match.Breakables[box].IsBroken) return false;
            Vector3 to = Planar(match.Breakables[box].transform.position - self.Position);
            if (to.magnitude > BoxRange) return false;
            self.MoveInput = Vector3.zero;
            self.AimInput = to.normalized;
            self.AimDistance = to.magnitude;
            self.WantsFire = true;
            return true;
        }

        /// <summary>Looks for a gun first. Later it only opens boxes that are on its way.</summary>
        void PickBox(float time)
        {
            box = -1;
            if (match.Rules.Peaceful || target != null || time < noBoxUntil || self.Weapon.Explodes) return;
            bool needsGun = self.Weapon.weaponClass == WeaponClass.Pistol;
            if (!needsGun && self.Armor > 0f) return;
            box = match.Breakables.NearestBox(self.Position, needsGun ? BoxSearch : BoxRange * 2f);
        }

        void Think(float time, float interval)
        {
            Combatant seen = FindTarget();
            if (seen != target)
            {
                target = seen;
                reactAt = time + Random.Range(0.35f, 0.8f);
            }
            aimError = Random.Range(-7f, 7f);
            throwError = Random.Range(-2f, 2f);
            if (Random.value < 0.15f) strafe = -strafe;
            if (self.Roll != null && target != null && self.SinceHit < interval + 0.1f && Random.value < RollChance)
                self.Roll.Press(Quaternion.Euler(0f, Random.Range(60f, 120f) * strafe, 0f) * Planar(target.Position - self.Position));

            if (self.Weapon.weaponClass == WeaponClass.Pistol) match.Loot.TryTake(self);

            PickBox(time);
            heading = Steer(ChooseDirection());

            stuckTime = Planar(self.Position - lastPosition).sqrMagnitude < 0.01f ? stuckTime + interval : 0f;
            lastPosition = self.Position;
            // Standing in front of a box is not being stuck, unless something is in the way.
            if (stuckTime > (self.WantsFire && target == null ? 8f : 1f))
            {
                noBoxUntil = time + 8f;
                stuckTime = 0f;
                goal = match.RandomPointInNextZone();
            }
        }

        Vector3 ChooseDirection()
        {
            Storm storm = match.Storm;
            bool mustMove = storm.IsOutside(self.Position) ||
                (storm.IsShrinking && Planar(self.Position - storm.NextCenter).magnitude > storm.NextRadius);
            if (mustMove) return Planar(storm.NextCenter - self.Position).normalized;

            if (target != null)
            {
                Vector3 to = Planar(target.Position - self.Position);
                float distance = to.magnitude;
                Vector3 forward = to / Mathf.Max(0.01f, distance);
                Vector3 side = new Vector3(forward.z, 0f, -forward.x) * strafe;
                float ideal = self.Weapon.viewSize * 0.6f;
                float push = Mathf.Clamp((distance - ideal) * 0.4f, -1f, 1f);
                return (forward * push + side * 0.8f).normalized;
            }

            if (match.Loot.TryFindNearest(self, LootSearch, out Vector3 loot))
            {
                goal = loot;
                box = -1;
            }
            else if (box >= 0)
                goal = match.Breakables[box].transform.position;
            else if (Planar(goal - self.Position).sqrMagnitude < 4f)
                goal = match.RandomPointInNextZone();

            return Planar(goal - self.Position).normalized;
        }

        /// <summary>Turns away from trees, rocks and crates.</summary>
        Vector3 Steer(Vector3 wanted)
        {
            if (wanted.sqrMagnitude < 0.01f || IsClear(wanted)) return wanted;
            for (int angle = 40; angle <= 120; angle += 40)
            {
                Vector3 a = Quaternion.Euler(0f, angle * strafe, 0f) * wanted;
                if (IsClear(a)) return a;
                Vector3 b = Quaternion.Euler(0f, -angle * strafe, 0f) * wanted;
                if (IsClear(b)) return b;
            }
            return -wanted;
        }

        bool IsClear(Vector3 direction)
        {
            Vector3 origin = self.Position + Vector3.up * 0.7f;
            return !Physics.SphereCast(origin, 0.45f, direction, out RaycastHit hit, 2.2f,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   || match.FindByCollider(hit.collider) != null;
        }

        Combatant FindTarget()
        {
            Combatant best = null;
            float bestSqr = MaxSight * MaxSight;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Combatant other = fighters[i];
                if (other == self || !other.IsAlive) continue;
                float sqr = (other.Position - self.Position).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                float sight = Sight(Planar(other.Position - self.Position));
                if (sqr >= sight * sight || !match.CanSee(self, other)) continue;
                bestSqr = sqr;
                best = other;
            }
            return best;
        }

        /// <summary>
        /// Bots see no further than a person with the same gun would on their screen. The screen shows less below
        /// than above, so the shorter side counts. Otherwise a bot could shoot somebody who cannot see it.
        /// </summary>
        float Sight(Vector3 to)
        {
            Vector3 way = to.normalized;
            CameraRig rig = match.CameraRig;
            return Mathf.Min(MaxSight, rig.EdgeDistance(self.Weapon, way), rig.EdgeDistance(self.Weapon, -way));
        }

        static Vector3 Planar(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
