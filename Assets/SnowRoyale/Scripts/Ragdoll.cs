using System.Collections.Generic;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Lets a knocked out body really fall. The parts are only made at that moment, out of the bones the animation
    /// moved a moment ago, so the body goes on from exactly the pose and the speed it had.
    /// </summary>
    sealed class Ragdoll
    {
        /// <summary>Seconds until it lies still at the latest, how long it stays, and how long it takes to sink into the snow.</summary>
        const float LongestFall = 4f, Stay = 2.5f, Sink = 1.2f;
        const float FastestSpeed = 9f;

        readonly Transform root;
        readonly Transform[] bones;
        /// <summary>How the model stands when nothing moves it. Joints measure how far they are bent from here.</summary>
        readonly Quaternion[] rest;
        readonly List<Rigidbody> bodies = new List<Rigidbody>(11);
        /// <summary>The far end of each part, seen from its bone.</summary>
        readonly List<Vector3> ends = new List<Vector3>(11);
        readonly List<Collider> shapes = new List<Collider>(11);
        readonly List<Joint> joints = new List<Joint>(10);
        Rigidbody hips;
        float time, still;
        bool lying;

        public bool Active { get; private set; }
        public Vector3 Middle => hips.transform.position;

        /// <summary>Call this before the animation has moved anything.</summary>
        public Ragdoll(Transform root, Transform armature)
        {
            this.root = root;
            bones = armature.GetComponentsInChildren<Transform>();
            rest = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) rest[i] = bones[i].localRotation;
        }

        Transform Bone(string name)
        {
            foreach (Transform bone in bones) if (bone.name == name) return bone;
            return null;
        }

        /// <param name="speed">How fast the fighter ran.</param>
        /// <param name="blow">Speed that the last hit adds.</param>
        public void Begin(Vector3 speed, Vector3 blow)
        {
            Active = true;
            LooseThings.Ground(root.position);
            var pose = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                pose[i] = bones[i].localRotation;
                bones[i].localRotation = rest[i];
            }
            Build();
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = pose[i];
            Physics.SyncTransforms();
            // Shoulders and neck are no parts of their own, so fix each joint to where the pose has put it.
            foreach (Joint joint in joints)
                joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(joint.transform.position);

            for (int i = 0; i < bodies.Count; i++)
            {
                // The chest takes the hit and the rest follows, so the body folds around it.
                float share = i == 1 ? 1.5f : i == 2 ? 1.2f : i == 0 ? 0.9f : 0.65f;
                bodies[i].linearVelocity = Vector3.ClampMagnitude(speed + blow * share, FastestSpeed);
            }
            hips.angularVelocity = Random.insideUnitSphere * 1.5f;
        }

        void Build()
        {
            Vector3 right = root.right, front = root.forward;
            hips = Part("Hips", null, null, 0.17f, 13f, default, 0f, 0f, 0f);
            Rigidbody chest = Part("Spine1", hips, "Neck", 0.23f, 14f, right, -30f, 30f, 15f);
            Part("Head", chest, null, 0.21f, 5f, right, -35f, 30f, 25f);
            foreach (string side in new[] { "Left", "Right" })
            {
                Transform arm = Bone(side + "Arm"), fore = Bone(side + "ForeArm"), hand = Bone(side + "Hand");
                Rigidbody upper = Part(side + "Arm", chest, side + "ForeArm", 0.08f, 2.5f, (fore.position - arm.position).normalized, -40f, 40f, 65f);
                // An elbow only bends one way: the hand comes forward and up.
                Part(side + "ForeArm", upper, side + "Hand", 0.08f, 2f, Vector3.Cross((hand.position - fore.position).normalized, front).normalized, -120f, 5f, 6f, 0.12f);
                Rigidbody thigh = Part(side + "UpLeg", hips, side + "Leg", 0.11f, 6f, right, -25f, 75f, 28f);
                Part(side + "Leg", thigh, side + "Foot", 0.09f, 4f, right, -110f, 3f, 5f, 0.04f);
            }
            // Fur is soft, so arms and legs may lie against the body. The joints keep them in place.
            for (int i = 0; i < shapes.Count; i++)
                for (int k = i + 1; k < shapes.Count; k++) Physics.IgnoreCollision(shapes[i], shapes[k]);
        }

        Rigidbody Part(string name, Rigidbody parent, string end, float radius, float mass, Vector3 axis, float low, float high, float swing, float longer = 0f)
        {
            Transform bone = Bone(name);
            bone.gameObject.layer = LooseThings.Layer;
            float scale = bone.lossyScale.x;
            Collider shape;
            if (end == null)
            {
                var ball = bone.gameObject.AddComponent<SphereCollider>();
                ball.radius = radius / scale;
                if (name == "Head") ball.center = bone.InverseTransformVector(Vector3.up * 0.1f);
                shape = ball;
                ends.Add(ball.center);
            }
            else
            {
                var pill = bone.gameObject.AddComponent<CapsuleCollider>();
                Vector3 to = bone.InverseTransformPoint(Bone(end).position);
                to += to.normalized * (longer / scale);
                int along = Mathf.Abs(to.x) > Mathf.Abs(to.y) ? Mathf.Abs(to.x) > Mathf.Abs(to.z) ? 0 : 2 : Mathf.Abs(to.y) > Mathf.Abs(to.z) ? 1 : 2;
                pill.direction = along;
                pill.radius = radius / scale;
                pill.height = Mathf.Max(to.magnitude, radius * 2f / scale);
                pill.center = to * 0.5f;
                shape = pill;
                ends.Add(to);
            }
            shapes.Add(shape);
            var body = bone.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.linearDamping = 0.15f;
            body.angularDamping = 0.9f;
            body.solverIterations = 12;
            body.solverVelocityIterations = 4;
            body.maxDepenetrationVelocity = 1.5f;
            body.maxAngularVelocity = 14f;
            // Fast arms and legs would otherwise go right through the thin ground between two steps.
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            bodies.Add(body);
            if (parent == null) return body;

            var joint = bone.gameObject.AddComponent<CharacterJoint>();
            joint.axis = bone.InverseTransformDirection(axis);
            Vector3 other = Mathf.Abs(Vector3.Dot(axis, root.forward)) < 0.8f ? root.forward : root.up;
            joint.swingAxis = bone.InverseTransformDirection(Vector3.ProjectOnPlane(other, axis).normalized);
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = parent;
            joint.lowTwistLimit = new SoftJointLimit { limit = low };
            joint.highTwistLimit = new SoftJointLimit { limit = high };
            joint.swing1Limit = joint.swing2Limit = new SoftJointLimit { limit = swing };
            // Pulls a joint back together before anybody sees it stretched.
            joint.enableProjection = true;
            joint.projectionDistance = 0.02f;
            joint.projectionAngle = 8f;
            joints.Add(joint);
            return body;
        }

        /// <returns>False when the body has sunk into the snow and can go.</returns>
        public bool Tick(float dt)
        {
            time += dt;
            if (!lying)
            {
                for (int i = 0; i < bodies.Count; i++)
                {
                    LooseThings.LiftEnd(bodies[i], bodies[i].position);
                    LooseThings.LiftEnd(bodies[i], bodies[i].position + bodies[i].rotation * (ends[i] * bones[0].lossyScale.x));
                }
                bool slow = hips.linearVelocity.sqrMagnitude < 0.02f && bodies[1].linearVelocity.sqrMagnitude < 0.02f;
                still = slow ? still + dt : 0f;
                if (still > 0.5f || time > LongestFall) LieStill();
                return true;
            }
            if (time < Stay) return true;
            root.position += Vector3.down * (dt * 0.75f / Sink);
            return time < Stay + Sink;
        }

        void LieStill()
        {
            lying = true;
            time = 0f;
            foreach (Joint joint in joints) Object.Destroy(joint);
            foreach (Collider shape in shapes) shape.enabled = false;
            foreach (Rigidbody body in bodies)
            {
                body.interpolation = RigidbodyInterpolation.None;
                body.isKinematic = true;
            }
        }
    }
}
