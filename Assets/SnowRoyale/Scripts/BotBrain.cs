using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Drives one bot. What it wants most comes first: out of the storm, away from a grenade, behind something when it is
    /// badly hurt, then the fight, and guns and boxes last. Bots far from the player make decisions less often.
    /// </summary>
    public sealed class BotBrain
    {
        const float NearThink = 0.2f;
        const float FarThink = 0.5f;
        const float FarDistance = 35f;
        const float MaxSight = 19f;
        const float LootSearch = 45f, BoxSearch = 90f;
        /// <summary>From here a bot shoots at a box, in metres.</summary>
        const float BoxRange = 8f;
        const float TooCloseForGrenades = 5f;
        /// <summary>How often a bot that was just hurt tries to roll out of the way.</summary>
        const float RollChance = 0.12f, JumpChance = 0.06f;

        /// <summary>Metres a second to count on when it works out how long a way takes, with hills and trees in between.</summary>
        const float SurePace = 4f;
        /// <summary>It wants to be inside the next circle this many seconds before the storm gets there.</summary>
        const float StormMargin = 8f;
        /// <summary>Below this share of its health it looks for something to hide behind, and above the second it comes back.</summary>
        const float Hurt = 0.4f, Healed = 0.75f;
        const float CoverSearch = 13f, ReloadCoverSearch = 5f;
        /// <summary>Nobody hides for longer than this at once, or the match would never end. In seconds.</summary>
        const float LongestHide = 9f, HidePause = 8f;
        /// <summary>How long it remembers where somebody was, and how far it hears a fight.</summary>
        const float Memory = 5f, Ears = 32f;
        /// <summary>How often it goes to look when it hears one, and how often it sees a grenade coming.</summary>
        const float Curiosity = 0.3f, GrenadeSense = 0.65f;
        /// <summary>Snow that rises more than this many metres for each metre is walked around.</summary>
        const float Steepest = 1.1f;
        /// <summary>Less free way than this counts as blocked, in metres.</summary>
        const float LeastRoom = 0.9f;

        /// <summary>Shared, because bots think one after another.</summary>
        static readonly Collider[] Around = new Collider[48];

        readonly MatchManager match;
        readonly Combatant self;

        Combatant target;
        Vector3 goal;
        Vector3 heading;
        float nextThink;
        float aimError;
        float throwError;
        float reactAt;
        float strafe = 1f;

        /// <summary>The box it wants to open, or -1.</summary>
        int box = -1;
        float noBoxUntil, noLootUntil;

        /// <summary>Where the last enemy or noise was, and until when it still matters.</summary>
        Vector3 lastSeen;
        float rememberUntil, nextListen;
        /// <summary>It turns to whoever hurt it until then.</summary>
        float alertUntil;

        Vector3 cover;
        bool hiding;
        float hideUntil, noHideUntil;

        bool escaping;
        bool sawGrenade, dodgesGrenade;

        /// <summary>The side on which it walks around things. It is kept for a while, so that it does not turn back and forth.</summary>
        float side = 1f;
        float sideUntil;
        /// <summary>Where it was a moment ago, and how close it has come to its goal, to notice that it is stuck.</summary>
        Vector3 checkedSpot, checkedGoal;
        float checkAt, closest, closerAt;
        Vector3 detour;
        float detourUntil;

        public BotBrain(MatchManager owner, Combatant body)
        {
            match = owner;
            self = body;
            goal = checkedSpot = checkedGoal = body.Position;
            side = strafe = Random.value < 0.5f ? -1f : 1f;
            // Spread the first decisions out so 39 bots never think on the same frame.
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
                if (!escaping && !hiding && time >= alertUntil && OpenBox()) return;
                self.AimInput = time < alertUntil ? Planar(lastSeen - self.Position).normalized : Vector3.zero;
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

        void Think(float time, float interval)
        {
            Notice(time, interval);
            aimError = Random.Range(-7f, 7f);
            throwError = Random.Range(-2f, 2f);
            if (Random.value < 0.15f) strafe = -strafe;
            if (self.Roll != null && target != null && self.SinceHit < interval + 0.1f && Random.value < RollChance)
                self.Roll.Press(Quaternion.Euler(0f, Random.Range(60f, 120f) * strafe, 0f) * Planar(target.Position - self.Position));
            else if (target != null && self.SinceHit < interval + 0.1f && Random.value < JumpChance) self.Jump();

            if (self.Weapon.weaponClass == WeaponClass.Pistol) match.Loot.TryTake(self);
            PickBox(time);

            escaping = MustLeave();
            Vector3 wanted = Choose(time, out float distance);
            heading = Steer(wanted, distance, interval, time);
            Unstick(wanted, distance, time);
        }

        // ---------- What it notices ----------

        void Notice(float time, float interval)
        {
            Combatant seen = FindTarget();
            if (seen != target)
            {
                target = seen;
                reactAt = time + Random.Range(0.35f, 0.8f);
            }
            if (target != null)
            {
                lastSeen = target.Position;
                rememberUntil = time + Memory;
                return;
            }

            // Shot by somebody it does not see: it turns around, and knows about where that was.
            Combatant attacker = self.LastAttacker;
            if (time - self.LastShotAt < interval + 0.1f && attacker != null && attacker.IsAlive && attacker != self)
            {
                Vector2 off = Random.insideUnitCircle * 3f;
                lastSeen = attacker.Position + new Vector3(off.x, 0f, off.y);
                rememberUntil = time + Memory;
                alertUntil = time + 1.2f;
                if (self.Roll != null && Random.value < RollChance * 2f)
                    self.Roll.Press(Quaternion.Euler(0f, 90f * strafe, 0f) * Planar(lastSeen - self.Position));
                return;
            }

            // Somebody with a good gun and enough health goes to look when there is a fight nearby.
            if (match.Rules.Peaceful || time < nextListen || time < rememberUntil) return;
            nextListen = time + Random.Range(1.5f, 3f);
            if (self.Weapon.weaponClass == WeaponClass.Pistol || Strength < 0.6f || Random.value > Curiosity) return;
            if (!HearFight(time, out Vector3 noise)) return;
            lastSeen = noise;
            rememberUntil = time + Memory * 2f;
        }

        bool HearFight(float time, out Vector3 noise)
        {
            noise = default;
            float bestSqr = Ears * Ears;
            bool heard = false;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Combatant other = fighters[i];
                if (other == self || !other.IsAlive || time - other.LastFired > 1.5f) continue;
                float sqr = Planar(other.Position - self.Position).sqrMagnitude;
                if (sqr >= bestSqr || match.Storm.IsOutside(other.Position)) continue;
                bestSqr = sqr;
                noise = other.Position;
                heard = true;
            }
            if (!heard) return false;
            Vector2 off = Random.insideUnitCircle * 4f;
            noise += new Vector3(off.x, 0f, off.y);
            return true;
        }

        float Strength => self.Health / self.MaxHealth;

        /// <summary>True when it is in the storm, or has to go now to be inside the next circle in time.</summary>
        bool MustLeave()
        {
            Storm storm = match.Storm;
            if (storm.IsCalm) return false;
            if (storm.IsOutside(self.Position)) return true;
            float outside = Planar(self.Position - storm.NextCenter).magnitude - storm.NextRadius * 0.9f;
            // The storm is slower than a fighter, but it does not wait at trees.
            return outside > 0f && storm.SecondsToClosed < outside / SurePace + StormMargin;
        }

        /// <summary>Looks for a gun first. Later it only opens boxes that are on its way.</summary>
        void PickBox(float time)
        {
            box = -1;
            if (match.Rules.Peaceful || target != null || time < noBoxUntil || self.Weapon.Explodes) return;
            bool needsGun = self.Weapon.weaponClass == WeaponClass.Pistol;
            if (!needsGun && self.Armor > 0f) return;
            box = match.Breakables.NearestBox(self.Position, needsGun ? BoxSearch : BoxRange * 2f);
            // Nothing is worth going into the storm for.
            if (box >= 0 && !IsSafe(match.Breakables[box].transform.position)) box = -1;
        }

        /// <summary>Inside the circle, and not at its very edge.</summary>
        bool IsSafe(Vector3 spot)
        {
            Storm storm = match.Storm;
            return storm.IsCalm || Planar(spot - storm.Center).magnitude < storm.Radius - Mathf.Min(4f, storm.Radius * 0.2f);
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

        // ---------- Where it wants to go ----------

        /// <param name="distance">How far that is, in metres.</param>
        Vector3 Choose(float time, out float distance)
        {
            distance = float.PositiveInfinity;
            bool falling = match.Grenades.LandsNear(self.Position, self, out Vector3 blast);
            // It decides once for each grenade whether it sees it in time.
            if (falling && !sawGrenade) dodgesGrenade = Random.value < GrenadeSense;
            sawGrenade = falling;
            if (falling && dodgesGrenade)
            {
                Vector3 away = Planar(self.Position - blast);
                away = away.sqrMagnitude > 0.01f ? away.normalized : heading;
                if (self.Roll != null && Random.value < 0.3f) self.Roll.Press(away);
                return away;
            }

            if (escaping)
            {
                hiding = false;
                Vector3 home = Planar(match.Storm.NextCenter - self.Position);
                distance = home.magnitude;
                return home.normalized;
            }

            bool danger = target != null || time < rememberUntil;
            if (Hide(danger, time))
            {
                Vector3 to = Planar(cover - self.Position);
                distance = to.magnitude;
                if (distance > 0.6f) return to.normalized;
                if (target == null && self.Ammo < self.Weapon.magazine) self.Reload();
                distance = 0f;
                return Vector3.zero;
            }

            if (target != null) return Fight();
            if (time < rememberUntil && Strength > Hurt && self.Weapon.weaponClass != WeaponClass.Pistol)
            {
                // It goes to where it last saw or heard somebody.
                Vector3 to = Planar(lastSeen - self.Position);
                distance = to.magnitude;
                if (distance > 2.5f) return to.normalized;
                rememberUntil = 0f;
            }

            if (time >= noLootUntil && match.Loot.TryFindNearest(self, LootSearch, out Vector3 loot) && IsSafe(loot))
            {
                goal = loot;
                box = -1;
            }
            else if (box >= 0)
                goal = match.Breakables[box].transform.position;
            else if (Planar(goal - self.Position).sqrMagnitude < 4f || !IsSafe(goal))
                goal = match.RandomPointInNextZone();

            Vector3 way = Planar(goal - self.Position);
            distance = way.magnitude;
            return way.normalized;
        }

        Vector3 Fight()
        {
            Vector3 to = Planar(target.Position - self.Position);
            float distance = to.magnitude;
            Vector3 forward = to / Mathf.Max(0.01f, distance);
            Vector3 across = new Vector3(forward.z, 0f, -forward.x) * strafe;
            float ideal = self.Weapon.viewSize * 0.6f;
            float push = Mathf.Clamp((distance - ideal) * 0.4f, -1f, 1f);
            return (forward * push + across * 0.8f).normalized;
        }

        // ---------- Hiding ----------

        /// <summary>Decides whether to be behind something now, and looks for the place.</summary>
        bool Hide(bool danger, float time)
        {
            if (hiding)
            {
                bool again = Strength >= Healed || time > hideUntil || !IsSafe(cover) || !danger && !self.IsReloading && self.SinceHit > 5f;
                if (!again)
                {
                    // Whoever walked around the tree is seen again, so it takes another side.
                    if (target != null && Planar(cover - self.Position).magnitude < 1f && !FindCover(lastSeen, CoverSearch)) again = true;
                }
                if (!again) return true;
                hiding = false;
                noHideUntil = time + HidePause;
                return false;
            }

            if (!danger || time < noHideUntil) return false;
            bool hurt = Strength < Hurt;
            if (!hurt && !(self.IsReloading && target != null)) return false;
            if (!FindCover(lastSeen, hurt ? CoverSearch : ReloadCoverSearch))
            {
                noHideUntil = time + 1.5f;
                return false;
            }
            hiding = true;
            hideUntil = time + (hurt ? LongestHide : self.Weapon.reloadTime);
            return true;
        }

        /// <summary>Finds a tree, rock or box and the spot behind it, seen from the danger.</summary>
        bool FindCover(Vector3 danger, float reach)
        {
            int count = Physics.OverlapSphereNonAlloc(self.Position + Vector3.up, reach, Around, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 eye = GroundMap.OnGround(danger, Combatant.MuzzleHeight);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Bounds size = Around[i].bounds;
                float wide = Mathf.Max(size.extents.x, size.extents.z);
                if (wide < 0.35f || wide > 6f || size.max.y < GroundMap.Height(size.center) + 1.3f) continue;
                Vector3 behind = Planar(size.center - danger);
                float fromDanger = behind.magnitude;
                if (fromDanger < 3f) continue;
                Vector3 spot = GroundMap.OnGround(size.center + behind / fromDanger * (wide + 0.9f));
                // Running past the enemy to hide is no good idea.
                float cost = Planar(spot - self.Position).magnitude + Mathf.Max(0f, 8f - fromDanger);
                if (cost >= best || !IsSafe(spot)) continue;
                Vector3 chest = spot + Vector3.up * Combatant.MuzzleHeight;
                if (match.FindByCollider(Around[i]) != null) continue;
                if (!Physics.Linecast(eye, chest, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || match.FindByCollider(hit.collider) != null) continue;
                best = cost;
                cover = spot;
            }
            return best < float.PositiveInfinity;
        }

        // ---------- Finding the way ----------

        /// <summary>
        /// Looks around for the best free way close to the wanted one: past trees, rocks, boxes and cliffs, and never into
        /// the storm. It stays on the side it has chosen until it is past the thing.
        /// </summary>
        Vector3 Steer(Vector3 wanted, float distance, float interval, float time)
        {
            if (time < detourUntil) wanted = detour;
            else if (wanted.sqrMagnitude < 0.01f) return wanted;
            float look = Mathf.Min(3f + interval * 6f, Mathf.Max(1.2f, distance));
            bool careful = !escaping && !match.Storm.IsCalm;
            if (Room(wanted, look, careful) >= look) return wanted;

            if (time > sideUntil)
            {
                // Which side has more room? That one is kept until it is past the thing.
                float right = Room(Turned(wanted, 50f), look, careful) + Room(Turned(wanted, 90f), look, careful) * 0.5f;
                float left = Room(Turned(wanted, -50f), look, careful) + Room(Turned(wanted, -90f), look, careful) * 0.5f;
                if (Mathf.Abs(right - left) > 0.5f) side = right > left ? 1f : -1f;
            }
            sideUntil = time + 1.2f;

            Vector3 best = Vector3.zero;
            float bestScore = float.NegativeInfinity;
            for (int angle = 25; angle <= 150; angle += 25)
            {
                for (int way = 1; way >= -1; way -= 2)
                {
                    Vector3 to = Turned(wanted, angle * side * way);
                    float room = Room(to, look, careful);
                    if (room < LeastRoom) continue;
                    float score = Mathf.Cos(angle * Mathf.Deg2Rad) + room / look * 1.3f + (way > 0 ? 0.45f : 0f);
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = to;
                }
                // Turning further cannot be better than a free way.
                if (bestScore > Mathf.Cos(angle * Mathf.Deg2Rad) + 1.3f) break;
            }
            if (best == Vector3.zero) return -wanted;
            // Going sideways in a fight and something is there: the other side next time.
            if (target != null && !escaping && !hiding && Vector3.Dot(best, wanted) < 0.3f) strafe = -strafe;
            return best;
        }

        static Vector3 Turned(Vector3 way, float angle) => Quaternion.Euler(0f, angle, 0f) * way;

        /// <summary>How many metres are free that way, up to the asked number.</summary>
        float Room(Vector3 way, float look, bool careful)
        {
            const float body = 0.42f, back = 0.35f, step = 1.5f;
            Vector3 from = self.Position;
            float height = GroundMap.Height(from), room = look;
            Storm storm = match.Storm;
            float limit = match.MapHalfSize - 1.5f;
            for (float at = step; at < look + step; at += step)
            {
                float here = Mathf.Min(at, look);
                Vector3 spot = from + way * here;
                float next = GroundMap.Height(spot);
                bool wall = next - height > Steepest * step || Mathf.Abs(spot.x) > limit || Mathf.Abs(spot.z) > limit;
                if (wall || careful && storm.IsOutside(spot)) { room = Mathf.Max(0f, here - step); break; }
                height = next;
            }
            if (room <= 0f) return 0f;

            // The look follows the slope, so that it does not go over or under what stands on a hill.
            Vector3 end = GroundMap.OnGround(from + way * room), line = end - GroundMap.OnGround(from);
            Vector3 along = line.normalized;
            // It starts a little behind the bot, because a thing that it already touches would not be noticed.
            Vector3 origin = GroundMap.OnGround(from, 0.75f) - along * back;
            if (!Physics.SphereCast(origin, body, along, out RaycastHit hit, line.magnitude + back, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || match.FindByCollider(hit.collider) != null) return room;
            return Mathf.Clamp(hit.distance - back, 0f, room);
        }

        /// <summary>Notices when it does not get anywhere, and then tries something else.</summary>
        void Unstick(Vector3 wanted, float distance, float time)
        {
            // Standing in front of a box, or behind a tree, is not being stuck.
            bool shootsBox = !escaping && target == null && self.WantsFire;
            if (wanted == Vector3.zero || shootsBox)
            {
                checkedSpot = self.Position;
                checkAt = time + 1f;
                closerAt = time;
                return;
            }

            if (time >= checkAt)
            {
                bool still = Planar(self.Position - checkedSpot).sqrMagnitude < 1f;
                checkedSpot = self.Position;
                checkAt = time + 1f;
                if (still)
                {
                    side = -side;
                    sideUntil = time + 2f;
                    detour = Turned(wanted, Random.Range(80f, 150f) * side);
                    detourUntil = time + Random.Range(0.6f, 1.1f);
                }
            }

            // Running in circles: it never gets closer to the thing it wants.
            Vector3 aim = escaping ? match.Storm.NextCenter : goal;
            if (target != null || hiding || Planar(aim - checkedGoal).sqrMagnitude > 1f || distance < closest - 1.5f)
            {
                checkedGoal = aim;
                closest = distance;
                closerAt = time;
            }
            else if (time - closerAt > 5f)
            {
                closest = distance;
                closerAt = time;
                side = -side;
                sideUntil = time + 3f;
                if (escaping) return;
                noBoxUntil = noLootUntil = time + 8f;
                rememberUntil = 0f;
                goal = match.RandomPointInNextZone();
            }
        }

        // ---------- Seeing ----------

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
