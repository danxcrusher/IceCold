using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Turns the yeti model into a game fighter: gives it the skeleton and the movements of the animated yeti, makes a
    /// run from the walk, and puts it into the Player and Bot prefabs. Safe to run again. Run Build Footprints after it.
    /// </summary>
    public static class YetiBuilder
    {
        const string Folder = "Assets/SnowRoyale/Characters/Yeti";
        const string Made = Folder + "/Made";
        const string Walk = "human_000089", Aim = "human_000108", Faint = "human_000014";
        const float Stride = 1.55f;
        /// <summary>Where the hands are in the aiming pose, so the gun sits in them.</summary>
        static readonly Vector3 Hands = new Vector3(0.22f, 1.36f, 0.72f);

        [MenuItem("SnowRoyale/Dress Fighters As Yetis")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Made)) AssetDatabase.CreateFolder(Folder, "Made");
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/YetiA.fbx");
            GameObject yeti = Rig(source, out Mesh mesh);
            try
            {
                Material skin = Skin();
                AnimatorController controller = Controller(source, yeti);
                foreach (string name in new[] { "Player", "Bot" }) Dress(name, yeti, mesh, controller, skin);
            }
            finally { Object.DestroyImmediate(yeti); }
            AssetDatabase.SaveAssets();
        }

        // ---------- Body ----------

        /// <summary>
        /// The light copy of the yeti model, made by Tools/yeti from the big one. All places are in metres with up +Z and
        /// forward -Y, like in the animation files.
        /// </summary>
        [System.Serializable]
        sealed class Body
        {
            public string[] bones;
            public float[] joints, positions, normals, tangents, uvs, boneWeight;
            public int[] triangles, boneIndex;
        }

        /// <summary>
        /// Gives the new body the skeleton of the animated one. Every bone keeps its name and its axes, but moves to
        /// the joints of the new body, so all the animations and gun poses fit. It comes back standing straight.
        /// </summary>
        static GameObject Rig(GameObject source, out Mesh mesh)
        {
            var body = JsonUtility.FromJson<Body>(AssetDatabase.LoadAssetAtPath<TextAsset>($"{Folder}/YetiNew.json").text);
            GameObject yeti = Object.Instantiate(source);
            yeti.name = "Yeti";
            var skin = yeti.GetComponentInChildren<SkinnedMeshRenderer>();
            // Both yetis are 2 metres tall, but the animated file counts in other units.
            float unit = skin.sharedMesh.bounds.size.z / 2f;
            body.positions = body.positions.Select(v => v * unit).ToArray();
            body.joints = body.joints.Select(v => v * unit).ToArray();
            Matrix4x4 place = skin.transform.localToWorldMatrix;
            Transform[] oldBones = skin.bones;
            Matrix4x4[] oldPoses = skin.sharedMesh.bindposes;
            Transform[] bones = body.bones.Select(n => oldBones.First(o => o.name == n)).ToArray();
            Matrix4x4 OldPlace(string name) => place * oldPoses[System.Array.FindIndex(oldBones, o => o.name == name)].inverse;
            Vector3 Old(string name) => OldPlace(name).GetColumn(3);
            Vector3 New(string name) => place.MultiplyPoint(Triple(body.joints, System.Array.IndexOf(body.bones, name)));

            // The pose in which the new body was made: one thumb up, feet a little outward.
            var turns = new Quaternion[bones.Length];
            var straight = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string name = body.bones[i];
                straight[i] = OldPlace(name).rotation;
                string next = Next(name);
                Quaternion lean = Quaternion.identity;
                if (next != null)
                {
                    Vector3 was = Old(next) - Old(name), now = New(next) - New(name);
                    if (name.EndsWith("Foot")) was.y = now.y = 0f;
                    lean = Quaternion.FromToRotation(was, now);
                }
                turns[i] = lean * straight[i];
            }
            // In the hands Y runs along the fingers and Z comes out of the palm.
            void Hand(string side, Vector3 fingers, Vector3 palm)
            {
                int hand = System.Array.IndexOf(body.bones, side + "Hand"), fore = System.Array.IndexOf(body.bones, side + "ForeArm");
                turns[hand] = Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers), fingers);
                // Turn the forearm about its own length until the wrist is as straight as it was.
                Vector3 along = (New(side + "Hand") - New(side + "ForeArm")).normalized;
                Vector3 natural = turns[fore] * Quaternion.Inverse(straight[fore]) * straight[hand] * Vector3.forward;
                turns[fore] = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(natural, along),
                    Vector3.ProjectOnPlane(turns[hand] * Vector3.forward, along), along), along) * turns[fore];
            }
            Hand("Right", new Vector3(-0.4f, 0.25f, 0.9f), new Vector3(-0.9f, 0f, -0.4f));
            Hand("Left", new Vector3(0f, -1f, 0.1f), Vector3.right);

            for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(New(body.bones[i]), turns[i]);
            mesh = MakeMesh(body, bones.Select(bone => bone.worldToLocalMatrix * place).ToArray());

            // Bones without skin, such as fingers, only cost time.
            foreach (Transform t in bones[0].GetComponentsInChildren<Transform>().Reverse())
                if (!bones.Contains(t)) Object.DestroyImmediate(t.gameObject);
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones[0];

            for (int i = 0; i < bones.Length; i++) bones[i].rotation = straight[i];
            bones[0].position += Vector3.down * Lowest(skin);
            return yeti;
        }

        static string Next(string bone)
        {
            string side = bone.StartsWith("Left") ? "Left" : "Right";
            return bone.Substring(bone.StartsWith("Left") ? 4 : bone.StartsWith("Right") ? 5 : 0) switch
            {
                "Arm" => side + "ForeArm", "ForeArm" => side + "Hand", "UpLeg" => side + "Leg", "Leg" => side + "Foot",
                "Foot" => side + "ToeBase", _ => null
            };
        }

        static Vector3 Triple(float[] list, int i) => new Vector3(list[i * 3], list[i * 3 + 1], list[i * 3 + 2]);

        static Mesh MakeMesh(Body body, Matrix4x4[] poses)
        {
            int count = body.positions.Length / 3;
            var mesh = new Mesh { name = "YetiBody" };
            mesh.vertices = Enumerable.Range(0, count).Select(i => Triple(body.positions, i)).ToArray();
            mesh.normals = Enumerable.Range(0, count).Select(i => Triple(body.normals, i)).ToArray();
            mesh.tangents = Enumerable.Range(0, count).Select(i => new Vector4(body.tangents[i * 4], body.tangents[i * 4 + 1], body.tangents[i * 4 + 2], body.tangents[i * 4 + 3])).ToArray();
            mesh.uv = Enumerable.Range(0, count).Select(i => new Vector2(body.uvs[i * 2], body.uvs[i * 2 + 1])).ToArray();
            mesh.triangles = body.triangles;
            mesh.boneWeights = Enumerable.Range(0, count).Select(i => i * 4).Select(i => new BoneWeight
            {
                boneIndex0 = body.boneIndex[i], boneIndex1 = body.boneIndex[i + 1], boneIndex2 = body.boneIndex[i + 2], boneIndex3 = body.boneIndex[i + 3],
                weight0 = body.boneWeight[i], weight1 = body.boneWeight[i + 1], weight2 = body.boneWeight[i + 2], weight3 = body.boneWeight[i + 3]
            }).ToArray();
            mesh.bindposes = poses;
            mesh.RecalculateBounds();
            return Save(mesh, "YetiBody.asset");
        }

        /// <summary>The height of the lowest point of the body, in the pose it has now.</summary>
        static float Lowest(SkinnedMeshRenderer skin)
        {
            var pose = new Mesh();
            skin.BakeMesh(pose, true);
            float low = pose.vertices.Min(p => skin.transform.TransformPoint(p).y);
            Object.DestroyImmediate(pose);
            return low;
        }

        // ---------- Animations ----------

        static AnimatorController Controller(GameObject source, GameObject yeti)
        {
            GameObject actor = Object.Instantiate(source), copy = Object.Instantiate(yeti);
            copy.name = yeti.name;
            try
            {
                AnimationClip aim = Record(actor, copy, "YetiAim", Clip(Aim), 0f, 1f, true, 1f);
                AnimationClip run = Record(actor, copy, "YetiRun", Clip(Walk), 0f, 1f, true, Stride);
                AnimationClip fall = Record(actor, copy, "YetiFall", Clip(Faint), 0.42f, 0.68f, false, 1f);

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
                mask.AddTransformPath(copy.transform);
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
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(copy); }
        }

        static AnimationClip Clip(string name) => new[] { "YetiA", "YetiB" }
            .SelectMany(file => AssetDatabase.LoadAllAssetsAtPath($"{Folder}/{file}.fbx")).OfType<AnimationClip>()
            .First(clip => clip.name.EndsWith(name) && !clip.name.StartsWith("__"));

        /// <summary>
        /// Copies part of an animation from the animated yeti to the new one, keeping it on the spot because the game
        /// moves it. An exaggeration above 1 makes the leg swings bigger, which turns a walk into a run.
        /// </summary>
        static AnimationClip Record(GameObject actor, GameObject yeti, string name, AnimationClip from, float start, float end, bool loop, float exaggerate)
        {
            Transform hips = actor.GetComponentsInChildren<Transform>().First(t => t.name == "Hips");
            var skin = yeti.GetComponentInChildren<SkinnedMeshRenderer>();
            Transform[] bones = skin.bones;
            Transform[] models = bones.Select(b => hips.GetComponentsInChildren<Transform>().First(t => t.name == b.name)).ToArray();
            float length = from.length * (end - start);
            int frames = Mathf.Max(2, Mathf.RoundToInt(length * 24f));
            var turns = new Quaternion[bones.Length, frames + 1];
            var places = new Vector3[frames + 1];
            for (int f = 0; f <= frames; f++)
            {
                from.SampleAnimation(actor, from.length * Mathf.Lerp(start, end, (float)f / frames));
                places[f] = actor.transform.InverseTransformPoint(hips.position);
                for (int b = 0; b < bones.Length; b++) turns[b, f] = Near(models[b].localRotation, f > 0 ? turns[b, f - 1] : Quaternion.identity);
            }

            // Bigger leg swings.
            for (int b = 0; b < bones.Length && exaggerate > 1f; b++)
            {
                if (!bones[b].name.Contains("Leg")) continue;
                Quaternion middle = Average(turns, b, frames);
                for (int f = 0; f <= frames; f++)
                    turns[b, f] = Near(middle * Quaternion.SlerpUnclamped(Quaternion.identity, Quaternion.Inverse(middle) * turns[b, f], exaggerate), f > 0 ? turns[b, f - 1] : turns[b, 0]);
            }

            // The new legs are not as long as the old ones, so measure where the feet end up and stand on the snow.
            Vector3 drift = places[frames] - places[0], begin = places[0];
            drift.y = 0f;
            var low = new float[frames + 1];
            for (int f = 0; f <= frames; f++)
            {
                places[f] -= drift * ((float)f / frames);
                // Centre the yeti over the spot the game thinks it is at.
                places[f].x -= begin.x;
                places[f].z -= begin.z;
                for (int b = 0; b < bones.Length; b++) bones[b].localRotation = turns[b, f];
                bones[0].position = yeti.transform.TransformPoint(places[f]);
                low[f] = Lowest(skin);
            }
            float lowest = low.Min();

            var clip = new AnimationClip { name = name, frameRate = 24f };
            for (int b = 0; b < bones.Length; b++)
            {
                var curves = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
                for (int f = 0; f <= frames; f++)
                    for (int k = 0; k < 4; k++) curves[k].AddKey((float)f / frames * length, turns[b, f][k]);
                string path = AnimationUtility.CalculateTransformPath(bones[b], yeti.transform);
                for (int k = 0; k < 4; k++) clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[k], curves[k]);
            }

            var spots = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            for (int f = 0; f <= frames; f++)
            {
                // While running one foot may leave the snow. Somebody who falls always touches it.
                Vector3 p = places[f] + Vector3.down * (loop ? lowest : low[f]);
                Vector3 local = bones[0].parent.InverseTransformPoint(yeti.transform.TransformPoint(p));
                for (int k = 0; k < 3; k++) spots[k].AddKey((float)f / frames * length, local[k]);
            }
            string hipsPath = AnimationUtility.CalculateTransformPath(bones[0], yeti.transform);
            for (int k = 0; k < 3; k++) clip.SetCurve(hipsPath, typeof(Transform), "localPosition." + "xyz"[k], spots[k]);

            clip.EnsureQuaternionContinuity();
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return Save(clip, name + ".anim");
        }

        /// <summary>The same turn, written so that it blends the short way from the one before.</summary>
        static Quaternion Near(Quaternion q, Quaternion before) =>
            Quaternion.Dot(q, before) < 0f ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q;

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
            material.SetTexture("_BaseMap", Picture($"{Folder}/YetiNewSkin.png", false));
            material.SetTexture("_BumpMap", Picture($"{Folder}/YetiNewBumps.png", true));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D Picture(string path, bool bumps)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporterType type = bumps ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.maxTextureSize != 1024)
            {
                importer.textureType = type;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            look.updateWhenOffscreen = false;
            // Roomy enough that a yeti never vanishes at the screen edge, whichever way it leans or falls.
            look.localBounds = new Bounds(Vector3.zero, Vector3.one * mesh.bounds.size.z * 1.6f);

            var animator = yeti.GetComponent<Animator>();
            if (animator == null) animator = yeti.AddComponent<Animator>();
            // The bones have moved, so the description that came with the animated yeti no longer fits.
            animator.avatar = null;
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
            to.tangents = from.tangents;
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
