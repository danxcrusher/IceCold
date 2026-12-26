using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Turns the imported yeti into a game fighter: adds the missing feet, makes a run from the walk,
    /// and puts the finished model into the Player and Bot prefabs. Safe to run again.
    /// </summary>
    public static class YetiBuilder
    {
        const string Folder = "Assets/SnowRoyale/Characters/Yeti";
        const string Made = Folder + "/Made";
        const string Walk = "human_000089", Aim = "human_000108", Faint = "human_000014";
        /// <summary>A plain blue spot on the skin picture, taken from the back of a hand.</summary>
        static readonly Vector2 BlueSpot = new Vector2(0.9f, 0.943f);
        const float Stride = 1.55f;
        /// <summary>Where the hands are in the aiming pose, so the gun sits in them.</summary>
        static readonly Vector3 Hands = new Vector3(0.22f, 1.36f, 0.72f);

        [MenuItem("SnowRoyale/Dress Fighters As Yetis")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Made)) AssetDatabase.CreateFolder(Folder, "Made");
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/YetiA.fbx");
            Mesh mesh = MeshWithFeet(source.GetComponentInChildren<SkinnedMeshRenderer>());
            AnimatorController controller = Controller(source);
            Material skin = Skin();
            foreach (string name in new[] { "Player", "Bot" }) Dress(name, source, mesh, controller, skin);
            AssetDatabase.SaveAssets();
        }

        // ---------- Feet ----------

        static Mesh MeshWithFeet(SkinnedMeshRenderer source)
        {
            Mesh original = source.sharedMesh;
            var vertices = new List<Vector3>(original.vertices);
            var normals = new List<Vector3>(original.normals);
            var uvs = new List<Vector2>(original.uv);
            var weights = new List<BoneWeight>(original.boneWeights);
            var triangles = new List<int>(original.triangles);

            // Sizes below are for a yeti 2 metres tall. The file may store it in other units.
            float unit = original.bounds.size.z / 2f;
            foreach (string side in new[] { "Left", "Right" })
            {
                int bone = System.Array.FindIndex(source.bones, b => b.name == side + "Foot");
                // In the model file up is +Z and forward is -Y.
                float x = Mathf.Sign(original.bindposes[bone].inverse.GetColumn(3).x) * 0.22f;
                void Part(Vector3 center, Vector3 size) => Blob(center * unit, size * unit, bone, vertices, normals, uvs, weights, triangles);
                Part(new Vector3(x, 0.02f, 0.085f), new Vector3(0.29f, 0.44f, 0.2f));
                for (int toe = -1; toe <= 1; toe++)
                    Part(new Vector3(x + toe * 0.09f, toe == 0 ? -0.225f : -0.195f, 0.055f), new Vector3(0.105f, 0.14f, 0.12f));
            }

            var mesh = new Mesh { name = "YetiWithFeet" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = original.bindposes;
            mesh.RecalculateBounds();
            return Save(mesh, "YetiWithFeet.asset");
        }

        /// <summary>Adds one flat triangle that faces away from the inside point.</summary>
        static void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, int bone, List<Vector3> vertices,
            List<Vector3> normals, List<Vector2> uvs, List<BoneWeight> weights, List<int> triangles)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            // Compare the exact number: Unity's own "is it zero" check calls triangles this small zero.
            if (normal.sqrMagnitude < 1e-20f) return;
            if (Vector3.Dot(normal, (a + b + c) / 3f - inside) < 0f) { (b, c) = (c, b); normal = -normal; }
            foreach (Vector3 p in new[] { a, b, c })
            {
                triangles.Add(vertices.Count);
                vertices.Add(p);
                normals.Add(normal / normal.magnitude);
                uvs.Add(BlueSpot);
                weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
            }
        }

        /// <summary>A small ball with flat sides, squashed to the given size.</summary>
        static void Blob(Vector3 center, Vector3 size, int bone, List<Vector3> vertices, List<Vector3> normals,
            List<Vector2> uvs, List<BoneWeight> weights, List<int> triangles)
        {
            const int around = 8, rows = 4;
            Vector3 Point(int row, int step)
            {
                float up = Mathf.PI * row / rows, turn = Mathf.PI * 2f * step / around;
                var p = new Vector3(Mathf.Sin(up) * Mathf.Cos(turn), Mathf.Sin(up) * Mathf.Sin(turn), Mathf.Cos(up));
                p = center + Vector3.Scale(p, size * 0.5f);
                // Flat on the ground, and just below the old leg end so that it stays hidden.
                p.z = Mathf.Max(p.z, center.z * -0.3f);
                return p;
            }
            for (int row = 0; row < rows; row++)
                for (int step = 0; step < around; step++)
                {
                    Vector3 a = Point(row, step), b = Point(row, step + 1), c = Point(row + 1, step + 1), d = Point(row + 1, step);
                    Face(a, b, c, center, bone, vertices, normals, uvs, weights, triangles);
                    Face(a, c, d, center, bone, vertices, normals, uvs, weights, triangles);
                }
        }

        // ---------- Animations ----------

        static AnimatorController Controller(GameObject source)
        {
            GameObject actor = Object.Instantiate(source);
            try
            {
                AnimationClip aim = Record(actor, "YetiAim", Clip(Aim), 0f, 1f, true, 1f);
                AnimationClip run = Record(actor, "YetiRun", Clip(Walk), 0f, 1f, true, Stride);
                AnimationClip fall = Record(actor, "YetiFall", Clip(Faint), 0.42f, 0.68f, false, 1f);

                string path = $"{Made}/Yeti.controller";
                AssetDatabase.DeleteAsset(path);
                AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
                controller.AddParameter("Pace", AnimatorControllerParameterType.Float);

                AnimatorStateMachine body = controller.layers[0].stateMachine;
                AnimatorState move = controller.CreateBlendTreeInController("Move", out BlendTree tree, 0);
                tree.blendParameter = "Speed";
                tree.useAutomaticThresholds = false;
                tree.AddChild(aim, 0f);
                tree.AddChild(run, 1f);
                move.speedParameterActive = true;
                move.speedParameter = "Pace";
                body.defaultState = move;
                body.AddState("Fall").motion = fall;

                var mask = new AvatarMask { name = "UpperBody" };
                mask.AddTransformPath(actor.transform);
                for (int i = 0; i < mask.transformCount; i++) mask.SetTransformActive(i, mask.GetTransformPath(i).Contains("/Spine"));
                AssetDatabase.AddObjectToAsset(mask, controller);
                controller.AddLayer("Arms");
                AnimatorControllerLayer[] layers = controller.layers;
                layers[1].defaultWeight = 1f;
                layers[1].avatarMask = mask;
                layers[1].stateMachine.AddState("Aim").motion = aim;
                controller.layers = layers;
                EditorUtility.SetDirty(controller);
                return controller;
            }
            finally { Object.DestroyImmediate(actor); }
        }

        static AnimationClip Clip(string name) => new[] { "YetiA", "YetiB" }
            .SelectMany(file => AssetDatabase.LoadAllAssetsAtPath($"{Folder}/{file}.fbx")).OfType<AnimationClip>()
            .First(clip => clip.name.EndsWith(name) && !clip.name.StartsWith("__"));

        /// <summary>
        /// Copies part of an animation, keeping the yeti on the spot because the game moves it.
        /// An exaggeration above 1 makes the leg swings bigger, which turns a walk into a run.
        /// </summary>
        static AnimationClip Record(GameObject actor, string name, AnimationClip from, float start, float end, bool loop, float exaggerate)
        {
            Transform hips = actor.GetComponentsInChildren<Transform>().First(t => t.name == "Hips");
            Transform[] bones = hips.GetComponentsInChildren<Transform>();
            float length = from.length * (end - start);
            int frames = Mathf.Max(2, Mathf.RoundToInt(length * 24f));
            var turns = new Quaternion[bones.Length, frames + 1];
            var places = new Vector3[frames + 1];
            for (int f = 0; f <= frames; f++)
            {
                from.SampleAnimation(actor, from.length * Mathf.Lerp(start, end, (float)f / frames));
                places[f] = actor.transform.InverseTransformPoint(hips.position);
                for (int b = 0; b < bones.Length; b++)
                {
                    Quaternion q = bones[b].localRotation;
                    if (f > 0 && Quaternion.Dot(q, turns[b, f - 1]) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    turns[b, f] = q;
                }
            }

            Vector3 drift = places[frames] - places[0];
            drift.y = 0f;
            var clip = new AnimationClip { name = name, frameRate = 24f };
            for (int b = 0; b < bones.Length; b++)
            {
                bool leg = exaggerate > 1f && bones[b].name.Contains("Leg");
                Quaternion middle = leg ? Average(turns, b, frames) : Quaternion.identity;
                var curves = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
                Quaternion last = turns[b, 0];
                for (int f = 0; f <= frames; f++)
                {
                    Quaternion q = turns[b, f];
                    if (leg) q = middle * Quaternion.SlerpUnclamped(Quaternion.identity, Quaternion.Inverse(middle) * q, exaggerate);
                    if (Quaternion.Dot(q, last) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    last = q;
                    for (int k = 0; k < 4; k++) curves[k].AddKey((float)f / frames * length, q[k]);
                }
                string path = AnimationUtility.CalculateTransformPath(bones[b], actor.transform);
                for (int k = 0; k < 4; k++) clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[k], curves[k]);
            }

            var spots = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            for (int f = 0; f <= frames; f++)
            {
                Vector3 p = places[f] - drift * ((float)f / frames);
                // Centre the yeti over the spot the game thinks it is at.
                p.x -= places[0].x;
                p.z -= places[0].z;
                Vector3 local = hips.parent.InverseTransformPoint(actor.transform.TransformPoint(p));
                for (int k = 0; k < 3; k++) spots[k].AddKey((float)f / frames * length, local[k]);
            }
            string hipsPath = AnimationUtility.CalculateTransformPath(hips, actor.transform);
            for (int k = 0; k < 3; k++) clip.SetCurve(hipsPath, typeof(Transform), "localPosition." + "xyz"[k], spots[k]);

            clip.EnsureQuaternionContinuity();
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return Save(clip, name + ".anim");
        }

        static Quaternion Average(Quaternion[,] turns, int bone, int frames)
        {
            Vector4 sum = Vector4.zero;
            for (int f = 0; f < frames; f++)
            {
                Quaternion q = turns[bone, f];
                sum += new Vector4(q.x, q.y, q.z, q.w);
            }
            sum.Normalize();
            return new Quaternion(sum.x, sum.y, sum.z, sum.w);
        }

        // ---------- Prefabs ----------

        static Material Skin()
        {
            string path = $"{Made}/YetiSkin.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/YetiSkin.png"));
            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Dress(string prefabName, GameObject source, Mesh mesh, AnimatorController controller, Material skin)
        {
            string path = $"Assets/SnowRoyale/Prefabs/{prefabName}.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            Transform visual = root.transform.Find("Visual");
            Transform old = visual.Find("Yeti");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // The old body's mesh also holds the round shadow, so keep only that part of it.
            var body = visual.GetComponent<MeshFilter>();
            var bodyLook = visual.GetComponent<MeshRenderer>();
            if (body != null && body.sharedMesh.subMeshCount > 1)
            {
                var shadow = new Mesh { name = "FighterShadow" };
                shadow.vertices = body.sharedMesh.vertices;
                shadow.normals = body.sharedMesh.normals;
                shadow.uv = body.sharedMesh.uv;
                shadow.triangles = body.sharedMesh.GetTriangles(1);
                shadow.Optimize();
                body.sharedMesh = Save(shadow, "FighterShadow.asset");
                bodyLook.sharedMaterials = new[] { bodyLook.sharedMaterials[1] };
            }

            GameObject yeti = Object.Instantiate(source, visual);
            yeti.name = "Yeti";
            yeti.transform.localPosition = Vector3.zero;
            var look = yeti.GetComponentInChildren<SkinnedMeshRenderer>();
            look.sharedMesh = mesh;
            look.sharedMaterials = new[] { skin };
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.updateWhenOffscreen = false;
            // Roomy enough that a yeti never vanishes at the screen edge, whichever way it leans or falls.
            look.localBounds = new Bounds(Vector3.zero, Vector3.one * mesh.bounds.size.z * 1.6f);

            var animator = yeti.GetComponent<Animator>();
            if (animator == null) animator = yeti.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;

            var model = yeti.AddComponent<YetiModel>();
            var so = new SerializedObject(model);
            Transform Bone(string name) => yeti.GetComponentsInChildren<Transform>().First(t => t.name == name);
            so.FindProperty("spine").objectReferenceValue = Bone("Spine");
            so.FindProperty("leftHand").objectReferenceValue = Bone("LeftHand");
            so.FindProperty("rightHand").objectReferenceValue = Bone("RightHand");
            so.FindProperty("gun").objectReferenceValue = visual.Find("Gun");
            so.FindProperty("shadow").objectReferenceValue = visual.Find("Shadow");
            so.ApplyModifiedPropertiesWithoutUndo();

            visual.Find("Gun").localPosition = Hands;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Copying a mesh whole leaves the old shape on the graphics card, so empty it and fill it again.</summary>
        static void Refill(Mesh from, Mesh to)
        {
            to.Clear();
            to.vertices = from.vertices;
            to.normals = from.normals;
            to.uv = from.uv;
            to.subMeshCount = from.subMeshCount;
            for (int i = 0; i < from.subMeshCount; i++) to.SetTriangles(from.GetTriangles(i), i);
            to.boneWeights = from.boneWeights;
            to.bindposes = from.bindposes;
            to.RecalculateBounds();
        }

        /// <summary>Updates the saved file in place, so everything that already uses it keeps working.</summary>
        static T Save<T>(T made, string file) where T : Object
        {
            string path = $"{Made}/{file}";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(made, path);
                return made;
            }
            if (made is Mesh from && existing is Mesh to) Refill(from, to);
            else EditorUtility.CopySerialized(made, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
