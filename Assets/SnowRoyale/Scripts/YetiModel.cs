using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Moves the yeti's body. The legs run where the fighter is going while the chest and gun point where it aims.
    /// It only watches the fighter's position, so it works the same for you, bots and other players online.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed partial class YetiModel : MonoBehaviour
    {
        const float FallSeconds = 1.6f;
        const float StayRaised = 1.2f, PistolStaysRaised = 0.6f;
        /// <summary>How far apart the feet are at the widest point of a run, in metres.</summary>
        const float FullStride = 1.1f;
        /// <summary>A sole this far above the snow is taking a step, in metres.</summary>
        const float LiftedHeight = 0.12f;
        /// <summary>How far the feet go down into deep snow, in metres.</summary>
        const float SinkDepth = 0.2f;
        const float PalmFromWrist = 0.11f;
        // How the fingers and palm sit on a gun, for a gun that points forward.
        static readonly Quaternion GripTurn = Quaternion.LookRotation(Vector3.left, new Vector3(0f, -0.35f, 1f));
        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int Pace = Animator.StringToHash("Pace");
        static readonly int Fall = Animator.StringToHash("Fall");

        [SerializeField] Transform spine;
        [SerializeField] Transform leftHand;
        [SerializeField] Transform rightHand;
        [SerializeField] Transform gun;
        [SerializeField] Transform shadow;
        float shadowHeight;
        [Header("Pistols")]
        [Tooltip("Where the grip is, measured from the middle of the shoulders.")]
        [SerializeField] Vector3 pistolReach = new Vector3(0.06f, 0.05f, 0.68f);
        [Header("Running")]
        [Tooltip("How many metres one run cycle covers at normal animation speed, per second.")]
        [SerializeField] float runSpeed = 2.6f;

        [Header("Guns with a stock")]
        [Tooltip("Where the stock rests, measured from the right shoulder joint.")]
        [SerializeField] Vector3 pocket = new Vector3(-0.04f, 0f, 0.1f);
        [Tooltip("The same while carrying the gun lowered.")]
        [SerializeField] Vector3 carryPocket = new Vector3(-0.02f, -0.14f, 0.12f);
        [Tooltip("How the gun is turned while carried: down, then across the body.")]
        [SerializeField] Vector3 carryTurn = new Vector3(16f, -54f, 0f);
        [Tooltip("Leans the cheek onto the stock while aiming.")]
        [SerializeField] Vector3 cheekTurn = new Vector3(6f, 4f, -14f);

        [Header("Footprints (filled in by FootprintBuilder)")]
        [Tooltip("The middle of each sole and the way the toes point, seen from the foot bone.")]
        [SerializeField] Vector3 leftSole;
        [SerializeField] Vector3 leftToes;
        [SerializeField] Vector3 rightSole;
        [SerializeField] Vector3 rightToes;

        Animator animator;
        Transform head, leftFoot, rightFoot;
        WeaponData held;
        float raised;
        float raisedUntil;
        float kick;
        Renderer look;
        Transform facing;
        Vector3 lastPosition;
        Vector3 velocity;
        float legYaw;
        float running;
        float sink;
        float fallLeft;
        bool down;
        Transform chest, upperChest, leftThigh, rightThigh, leftToe, rightToe;
        float nextPuff;
        Step leftStep, rightStep;

        /// <summary>Remembers one foot between frames, to notice when it lands.</summary>
        struct Step
        {
            public bool Lifted;
            public bool Landing;
            public float Height;
            public Vector3 At, Toes;
        }

        public DodgeRoll Roll { get; set; }
        public bool IsDrawn => look.isVisible;
        bool IsRolling => Roll != null && Roll.Active;

        Ragdoll fallen;

        /// <summary>How far the fighter is over the snow, in metres.</summary>
        public float Lift { get; set; }
        /// <summary>True while the body falls or lies in the snow by itself, moved by physics.</summary>
        public bool IsFalling => fallen.Active;
        public Vector3 BodyMiddle => fallen.Middle;

        void Awake()
        {
            fallen = new Ragdoll(transform, transform.Find("Armature"));
            animator = GetComponent<Animator>();
            look = GetComponentInChildren<Renderer>();
            facing = transform.parent;
            head = Chest(rightHand).Find("Neck/Head");
            foreach (Transform bone in GetComponentsInChildren<Transform>())
            {
                if (bone.name == "LeftFoot") leftFoot = bone;
                if (bone.name == "RightFoot") rightFoot = bone;
            }
            leftThigh = leftFoot.parent.parent;
            rightThigh = rightFoot.parent.parent;
            leftToe = leftFoot.GetChild(0);
            rightToe = rightFoot.GetChild(0);
            upperChest = Chest(rightHand);
            chest = upperChest.parent;
            lastPosition = facing.position;
            if (shadow != null) shadowHeight = shadow.localPosition.y;
            // Without this every yeti would step at exactly the same time.
            animator.Play(0, 0, Random.value);
        }

        // Hand, forearm, upper arm, shoulder, chest.
        static Transform Chest(Transform hand) => hand.parent.parent.parent.parent;

        public void Hold(WeaponData weapon)
        {
            // Changing the gun ends a reload. The new gun brings its own bullets.
            EndReload();
            held = weapon;
        }

        /// <summary>Brings the gun up to shoot. It sinks again a moment after the last call.</summary>
        public void RaiseGun() => raisedUntil = Time.time + (held != null && held.pistol ? PistolStaysRaised : StayRaised);

        public void Kick(float strength)
        {
            kick = strength;
            // Never fire from the hip, even when somebody else's shot arrives without a warning.
            raised = Mathf.Max(raised, 0.7f);
            RaiseGun();
        }

        /// <summary>
        /// Lets the body fall, then hides it. Physics does it for the few that you see. The others, and any more than a
        /// small phone can handle, play the old falling animation.
        /// </summary>
        /// <param name="mustSee">The knockout that ends the match always gets a real fall.</param>
        public void KnockOut(Vector3 speed, Vector3 blow, bool mustSee)
        {
            EndReload();
            down = true;
            if ((mustSee || look.isVisible && LooseThings.IsSeen(facing.position)) && LooseThings.TakeBody(mustSee))
            {
                animator.enabled = false;
                // The bones leave the place where the fighter stood, so measure anew what is on the screen.
                if (look is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                fallen.Begin(speed, blow);
                return;
            }
            fallLeft = FallSeconds;
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.zero;
            animator.SetLayerWeight(1, 0f);
            animator.CrossFade(Fall, 0.08f, 0);
        }

        void Update()
        {
            if (down && fallen.Active)
            {
                if (fallen.Tick(Time.deltaTime)) return;
                LooseThings.ReturnBody();
                facing.gameObject.SetActive(false);
                return;
            }
            if (down)
            {
                fallLeft -= Time.deltaTime;
                if (fallLeft <= 0f) facing.gameObject.SetActive(false);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            TickReload(dt);
            Vector3 moved = (facing.position - lastPosition) / dt;
            lastPosition = facing.position;
            moved.y = 0f;
            // Online fighters move in small jumps, so smooth it. A huge jump is a respawn, not running.
            if (moved.sqrMagnitude < 900f) velocity = Vector3.Lerp(velocity, moved, 1f - Mathf.Exp(-14f * dt));

            float speed = velocity.magnitude;
            float yaw = 0f;
            float direction = 1f;
            if (speed > 0.5f)
            {
                Vector3 local = facing.InverseTransformDirection(velocity);
                yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                // Going backward looks better as a backward run than as legs twisted the wrong way round.
                if (Mathf.Abs(yaw) > 100f)
                {
                    yaw -= Mathf.Sign(yaw) * 180f;
                    direction = -1f;
                }
            }
            // In a roll the whole body faces where it aims, only a little turned into the roll.
            if (IsRolling && Roll.Progress < 0.7f) yaw = Roll.Turn;
            legYaw = Mathf.LerpAngle(legYaw, yaw, 1f - Mathf.Exp(-(IsRolling ? 18f : 12f) * dt));
            transform.localRotation = Quaternion.Euler(0f, legYaw, 0f);
            sink = Mathf.MoveTowards(sink, Lift > 0f ? 0f : SinkDepth * GroundMap.Deep(facing.position), dt * 0.8f);
            transform.localPosition = Vector3.down * sink;
            running = Mathf.Clamp01(speed / 3f);
            animator.SetFloat(Speed, running);
            animator.SetFloat(Pace, direction * Mathf.Max(0.6f, speed / runSpeed));
        }

        void LateUpdate()
        {
            // Turn the chest back, so it keeps pointing where the fighter aims.
            // Off screen the animation pauses, so turning it there would add up and spin the chest round.
            if (!look.isVisible) return;
            if (shadow != null)
            {
                if (shadow.gameObject.activeSelf == SnowLight.RealShadows) shadow.gameObject.SetActive(!SnowLight.RealShadows);
                Vector3 under = fallen.Active ? fallen.Middle : facing.position;
                if (fallen.Active || Lift > 0f) shadow.position = GroundMap.OnGround(under, 0.05f);
                else if (shadow.localPosition.y != shadowHeight) shadow.localPosition = new Vector3(shadow.localPosition.x, shadowHeight, shadow.localPosition.z);
                // It has the yeti's own shape, and forward is the way the sunlight goes.
                shadow.rotation = Quaternion.FromToRotation(Vector3.up, GroundMap.Normal(under)) * SnowLight.ShadowTurn;
                // The lower the body, the shorter its shadow.
                float tall = fallen.Active ? Mathf.Clamp((under.y - GroundMap.Height(under)) / 0.95f, 0.45f, 1f) : 1f;
                shadow.localScale = new Vector3(Mathf.Lerp(1.5f, 1f, tall), 1f, tall);
            }
            if (down) return;
            spine.rotation = Quaternion.AngleAxis(-legYaw, Vector3.up) * spine.rotation;

            bool raise = Time.time < raisedUntil;
            raised = Mathf.MoveTowards(raised, raise ? 1f : 0f, Time.deltaTime * (raise ? 8f : 3f));
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 5f);
            float up = Mathf.SmoothStep(0f, 1f, raised);
            if (held != null && held.pistol) HoldPistol(up);
            else if (held != null) HoldAtShoulder(up);
            if (held != null && held.shouldered) LeanOnStock(IsReloading ? up * 0.3f : up);
            WorkOnGun();

            if (IsRolling)
            {
                RollOver();
                leftStep = rightStep = default;
                return;
            }
            float tuck = Mathf.SmoothStep(0f, 1f, Lift / 0.6f);
            if (tuck > 0f)
            {
                // One knee higher than the other, like somebody who jumps while running.
                Fold(leftThigh, transform.rotation, new Vector3(-0.16f, -0.3f, 0.9f), new Vector3(0f, -0.9f, -0.5f), tuck * 0.85f);
                Fold(rightThigh, transform.rotation, new Vector3(0.16f, -0.85f, 0.35f), new Vector3(0f, -0.55f, -0.85f), tuck * 0.85f);
                leftStep = rightStep = default;
                return;
            }
            Tread(leftFoot, leftSole, leftToes, true, ref leftStep);
            Tread(rightFoot, rightSole, rightToes, false, ref rightStep);
        }

        /// <summary>
        /// Curls the body up and turns it over once in the direction of the roll. It starts from whatever the body was
        /// doing and ends in it again, so it fits to running, standing and every gun. The lowest part of the body always
        /// rests on the snow.
        /// </summary>
        void RollOver()
        {
            float ball = Roll.Tuck;
            Quaternion body = transform.rotation;
            Vector3 right = body * Vector3.right;
            Quaternion neck = head.rotation;
            spine.rotation = Quaternion.AngleAxis(26f * ball, right) * spine.rotation;
            chest.rotation = Quaternion.AngleAxis(20f * ball, right) * chest.rotation;
            upperChest.rotation = Quaternion.AngleAxis(16f * ball, right) * upperChest.rotation;
            // Chin to the chest, but a little up again, as if it still looks for the enemy.
            head.rotation = Quaternion.Slerp(neck, Quaternion.AngleAxis(78f, right) * neck, ball);

            Fold(leftThigh, body, new Vector3(-0.22f, 0.2f, 1f), new Vector3(0f, -0.9f, -0.55f), ball);
            Fold(rightThigh, body, new Vector3(0.22f, 0.32f, 1f), new Vector3(0f, -0.9f, -0.55f), ball);
            // The gun is hugged in front of the body, pointing across it.
            Fold(rightHand.parent.parent, body, new Vector3(0.45f, -0.75f, 0.6f), new Vector3(-0.55f, -0.1f, 0.8f), ball);
            Fold(leftHand.parent.parent, body, new Vector3(-0.45f, -0.75f, 0.6f), new Vector3(0.6f, -0.2f, 0.75f), ball);
            rightHand.rotation = Quaternion.Slerp(rightHand.rotation, body * Quaternion.Euler(25f, -50f, 0f) * GripTurn, ball);
            Vector3 heldAt = gun.position;
            Quaternion heldTurn = gun.rotation;
            PutGunInRightHand();
            gun.SetPositionAndRotation(Vector3.Lerp(heldAt, gun.position, ball), Quaternion.Slerp(heldTurn, gun.rotation, ball));

            Vector3 way = Roll.Way;
            Vector3 axis = Quaternion.AngleAxis(Roll.Shoulder, way) * Vector3.Cross(Vector3.up, way);
            Quaternion over = Quaternion.AngleAxis(Roll.Spin, axis);
            Vector3 middle = (spine.position + upperChest.position + leftThigh.GetChild(0).position + rightThigh.GetChild(0).position) * 0.25f;
            transform.SetPositionAndRotation(middle + over * (transform.position - middle), over * body);
            gun.SetPositionAndRotation(middle + over * (gun.position - middle), over * gun.rotation);

            float low = Mathf.Min(Under(head, 0.25f), Under(upperChest, 0.25f), Under(spine, 0.24f), Under(rightHand, 0.1f));
            low = Mathf.Min(low, Under(leftThigh.GetChild(0), 0.13f), Under(rightThigh.GetChild(0), 0.13f), Under(leftFoot, 0.12f));
            low = Mathf.Min(low, Under(rightFoot, 0.12f), Under(leftToe, 0.04f), Under(rightToe, 0.04f));
            Vector3 shift = Vector3.down * ((low + sink) * Mathf.Clamp01(ball * 4f));
            transform.position += shift;
            gun.position += shift;

            // Snow flies up where the back touches the ground.
            if (Roll.Progress > 0.2f && Roll.Progress < 0.75f && Time.time > nextPuff)
            {
                nextPuff = Time.time + 0.05f;
                Vector3 at = GroundMap.OnGround(middle, 0.1f);
                if (GroundMap.Snow(at) > 0.3f) SnowSpray.Kick(at, way, 0.5f + 0.5f * GroundMap.Deep(at));
            }
        }

        /// <summary>How far a part of the body is above the snow. Below zero it is inside.</summary>
        static float Under(Transform part, float thick)
        {
            Vector3 at = part.position;
            return at.y - thick - GroundMap.Height(at);
        }

        /// <summary>Points the two halves of an arm or a leg somewhere, seen from the body.</summary>
        static void Fold(Transform upper, Quaternion body, Vector3 upperWay, Vector3 lowerWay, float amount)
        {
            Transform lower = upper.GetChild(0);
            Quaternion turn = Quaternion.FromToRotation(lower.position - upper.position, body * upperWay);
            upper.rotation = Quaternion.Slerp(Quaternion.identity, turn, amount) * upper.rotation;
            turn = Quaternion.FromToRotation(lower.GetChild(0).position - lower.position, body * lowerWay);
            lower.rotation = Quaternion.Slerp(Quaternion.identity, turn, amount) * lower.rotation;
        }

        void Print(ref Step step, bool left)
        {
            step.Lifted = step.Landing = false;
            if (running > 0.1f) Footprints.Press(step.At, step.Toes, left, facing.position);
        }

        /// <summary>Leaves a print when a foot that was in the air stops going down.</summary>
        void Tread(Transform foot, Vector3 sole, Vector3 toes, bool left, ref Step step)
        {
            Vector3 at = foot.TransformPoint(sole);
            float height = at.y - facing.position.y + sink;
            if (height > LiftedHeight)
            {
                // On a slow phone the whole landing can happen between two pictures, so use where it was last seen.
                if (step.Landing) Print(ref step, left);
                step.Lifted = true;
            }
            else if (step.Lifted)
            {
                step.Landing = true;
                step.At = at;
                step.Toes = foot.TransformDirection(toes);
                if (height >= step.Height - 0.005f) Print(ref step, left);
            }
            step.Height = height;
        }

        /// <summary>Pistols are carried in the right hand while the left arm is free. The left hand joins in to shoot.</summary>
        void HoldPistol(float up)
        {
            Transform rightFore = rightHand.parent, rightUpper = rightFore.parent, leftFore = leftHand.parent, leftUpper = leftFore.parent;
            if (up < 1f) CarryInOneHand(1f - up);
            Quaternion a = rightUpper.rotation, b = rightFore.rotation, c = rightHand.rotation;
            Quaternion d = leftUpper.rotation, e = leftFore.rotation, f = leftHand.rotation;
            if (up > 0f)
            {
                if (held.shouldered) HoldAtShoulder(1f);
                else HoldInFront();
            }
            if (up <= 0f || up >= 1f) return;

            // On the way up or down, turn each part of the arms from one pose to the other. Parents go first.
            Quaternion a2 = rightUpper.rotation, b2 = rightFore.rotation, c2 = rightHand.rotation;
            Quaternion d2 = leftUpper.rotation, e2 = leftFore.rotation, f2 = leftHand.rotation;
            rightUpper.rotation = Quaternion.Slerp(a, a2, up);
            rightFore.rotation = Quaternion.Slerp(b, b2, up);
            rightHand.rotation = Quaternion.Slerp(c, c2, up);
            leftUpper.rotation = Quaternion.Slerp(d, d2, up);
            leftFore.rotation = Quaternion.Slerp(e, e2, up);
            leftHand.rotation = Quaternion.Slerp(f, f2, up);
            PutGunInRightHand();
        }

        /// <summary>
        /// Standing, the arms hang down with the gun low. Running, the elbows bend and each arm swings with the
        /// opposite leg. The gun arm swings less, to keep the gun steady. The swing is read from the feet, so the
        /// arms always keep time with the legs.
        /// </summary>
        void CarryInOneHand(float amount)
        {
            Quaternion body = facing.rotation;
            float stride = Mathf.Clamp(Vector3.Dot(rightFoot.position - leftFoot.position, transform.forward) / FullStride, -1f, 1f) * running;

            // The shoulders turn with the arms while the eyes stay on the target.
            Quaternion look = head.rotation;
            spine.rotation = Quaternion.AngleAxis(-9f * stride * amount, Vector3.up)
                * Quaternion.AngleAxis(5f * running * amount, body * Vector3.right) * spine.rotation;
            head.rotation = look;

            float left = stride, right = -stride;
            SwingArm(leftHand, -1f, Mathf.Lerp(6f, -10f + 36f * left, running), Mathf.Lerp(22f, 80f + 10f * left, running), body);
            Vector3 fingers = SwingArm(rightHand, 1f, Mathf.Lerp(2f, -8f + 24f * right, running), Mathf.Lerp(42f, 74f + 8f * right, running), body);
            // The gun follows the forearm, with the wrist holding it a little steadier than the arm.
            Vector3 steady = body * Quaternion.Euler(Mathf.Lerp(42f, 22f, running), -4f, 0f) * Vector3.forward;
            rightHand.rotation = Quaternion.LookRotation(Vector3.Slerp(fingers, steady, 0.5f), body * Vector3.up) * GripTurn;
            PutGunInRightHand();
        }

        /// <summary>Turns an arm forward at the shoulder and bends it at the elbow, in degrees. Returns where the forearm points.</summary>
        static Vector3 SwingArm(Transform hand, float side, float forward, float bend, Quaternion body)
        {
            Transform fore = hand.parent, upper = fore.parent;
            Vector3 upperWay = body * Quaternion.Euler(0f, 0f, 16f * side) * Quaternion.Euler(-forward, 0f, 0f) * Vector3.down;
            Vector3 foreWay = body * Quaternion.Euler(0f, -10f * side, 0f) * Quaternion.Euler(-forward - bend, 0f, 0f) * Vector3.down;
            upper.rotation = Quaternion.FromToRotation(fore.position - upper.position, upperWay) * upper.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, foreWay) * fore.rotation;
            // A loose hand: the fingers follow the forearm and the palm faces the body.
            hand.rotation = Quaternion.LookRotation(body * Vector3.left * side, foreWay);
            return foreWay;
        }

        void PutGunInRightHand()
        {
            gun.rotation = rightHand.rotation * Quaternion.Inverse(GripTurn);
            gun.position = rightHand.position + rightHand.rotation * new Vector3(0f, PalmFromWrist, 0.03f);
        }

        /// <summary>
        /// The way pistols are really held: in front of the face with nearly straight arms, the right hand on the grip
        /// and the left hand wrapped around it.
        /// </summary>
        void HoldInFront()
        {
            Quaternion body = facing.rotation;
            Vector3 chest = (leftHand.parent.parent.position + rightHand.parent.parent.position) * 0.5f;
            Quaternion turn = body * Quaternion.Euler(-14f * kick, 0f, 0f) * WorkTurn;
            gun.rotation = turn;
            // Closer to the body while the hands work on it.
            float close = IsReloading ? Mathf.SmoothStep(0f, 1f, reload / 0.14f) * (1f - Mathf.SmoothStep(0f, 1f, (reload - 0.86f) / 0.14f)) : 0f;
            gun.position = chest + body * (pistolReach + Vector3.back * (0.08f * kick) + new Vector3(0f, -0.1f, -0.2f) * close);

            Vector3 right = turn * Vector3.right, front = turn * Vector3.forward - turn * Vector3.up * 0.35f;
            Reach(rightHand, gun.position, turn * GripTurn, body * new Vector3(0.7f, -1f, 0f));
            // A little lower and to the side, so the fingers of both hands do not share the same space.
            Reach(leftHand, gun.position + turn * new Vector3(-0.04f, -0.04f, 0.02f), Quaternion.LookRotation(right, front), body * new Vector3(-0.7f, -1f, 0f));
        }

        /// <summary>
        /// The way long guns are really held: the stock in the shoulder, the right hand on the grip, the left hand
        /// under the front with its elbow below the gun, and the cheek on the stock. While only running, the gun
        /// points down and across the body.
        /// </summary>
        void HoldAtShoulder(float up)
        {
            Quaternion body = facing.rotation;
            Quaternion turn = body * Quaternion.Slerp(Quaternion.Euler(carryTurn), Quaternion.identity, up) * Quaternion.Euler(-6f * kick - held.aimUp * up, 0f, 0f) * WorkTurn;
            Vector3 shoulder = rightHand.parent.parent.position + body * Vector3.Lerp(carryPocket, pocket, up);
            gun.rotation = turn;
            gun.position = shoulder - turn * (held.stock + Vector3.forward * (0.1f * kick));

            Vector3 right = turn * Vector3.right, top = turn * Vector3.up, front = turn * Vector3.forward;
            // In the yeti's hands Y runs along the fingers and Z comes out of the palm.
            Reach(rightHand, gun.position, Quaternion.LookRotation(-right, front - top * 0.35f), body * new Vector3(0.75f, -1f, -0.25f));
            Quaternion cup = held.frontHandle ? Quaternion.LookRotation(right, front - top * 0.35f)
                : Quaternion.LookRotation(top, front + right * 0.7f);
            // When the chest swings away, slide the left hand back along the gun instead of letting go.
            Vector3 along = held.support;
            for (int i = 0; i < 8 && !CanReach(leftHand, gun.position + turn * along, cup); i++) along.z -= held.support.z * 0.08f;
            Reach(leftHand, gun.position + turn * along, cup, body * new Vector3(-0.35f, -1f, 0f));
        }

        void LeanOnStock(float up)
        {
            Quaternion body = facing.rotation;
            head.rotation = body * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(cheekTurn), up) * Quaternion.Inverse(body) * head.rotation;
        }

        static Vector3 WristFor(Vector3 palm, Quaternion turn) => palm - turn * new Vector3(0f, PalmFromWrist, 0.03f);

        static bool CanReach(Transform hand, Vector3 palm, Quaternion turn)
        {
            Transform fore = hand.parent, upper = fore.parent;
            float arm = Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);
            return Vector3.Distance(upper.position, WristFor(palm, turn)) < arm * 0.99f;
        }

        /// <summary>Bends an arm so the palm lands on a point, with the elbow toward the given side.</summary>
        static void Reach(Transform hand, Vector3 palm, Quaternion turn, Vector3 elbowSide)
        {
            Transform fore = hand.parent, upper = fore.parent;
            Vector3 from = upper.position;
            Vector3 wrist = WristFor(palm, turn);
            float a = Vector3.Distance(from, fore.position), b = Vector3.Distance(fore.position, hand.position);
            Vector3 line = wrist - from;
            float far = Mathf.Clamp(line.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.01f);
            line.Normalize();
            float along = (a * a - b * b + far * far) / (2f * far);
            Vector3 side = Vector3.ProjectOnPlane(elbowSide, line).normalized;
            Vector3 elbow = from + line * along + side * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(fore.position - from, elbow - from) * upper.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, from + line * far - fore.position) * fore.rotation;
            hand.rotation = turn;
        }
    }
}
