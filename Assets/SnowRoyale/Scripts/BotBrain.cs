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
        const float LootSearch = 60f;
        const float TooCloseForGrenades = 5f;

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
                self.AimInput = Vector3.zero;
                self.WantsFire = false;
                return;
            }

            Vector3 toTarget = Planar(target.Position - self.Position);
            self.AimInput = Quaternion.Euler(0f, aimError, 0f) * toTarget.normalized;
            float distance = toTarget.magnitude;
            self.AimDistance = distance + throwError;
            self.WantsFire = time >= reactAt && distance < Sight(toTarget)
                && (!self.Weapon.Explodes || distance > TooCloseForGrenades);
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

            if (self.Weapon.weaponClass == WeaponClass.Pistol) match.Loot.TryTake(self);

            heading = Steer(ChooseDirection());

            stuckTime = Planar(self.Position - lastPosition).sqrMagnitude < 0.01f ? stuckTime + interval : 0f;
            lastPosition = self.Position;
            if (stuckTime > 1f)
            {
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

            if (self.Weapon.weaponClass == WeaponClass.Pistol &&
                match.Loot.TryFindNearest(self.Position, LootSearch, out Vector3 loot))
                goal = loot;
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
                if (sqr >= sight * sight || !CanSee(other)) continue;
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

        bool CanSee(Combatant other)
        {
            Vector3 eye = self.Position + Vector3.up;
            Vector3 to = other.Position + Vector3.up - eye;
            if (GroundMap.RidgeBetween(eye, eye + to)) return false;
            return !Physics.Raycast(eye, to.normalized, out RaycastHit hit, to.magnitude,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   || match.FindByCollider(hit.collider) != null;
        }

        static Vector3 Planar(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
