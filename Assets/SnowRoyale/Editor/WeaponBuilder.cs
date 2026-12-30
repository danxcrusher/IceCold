using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Turns the detailed gun models in Weapons/Models/Source into light ones that stay quick on phones, and tells
    /// each weapon how it is held. Safe to run again. To add a gun, put its model there and add it to Guns below.
    /// </summary>
    public static class WeaponBuilder
    {
        const string Made = "Assets/SnowRoyale/Weapons/Models/Made";
        const string Weapons = "Assets/SnowRoyale/Weapons";

        /// <summary>The places are measured in the model's own metres. Forward is +Z.</summary>
        sealed class Gun
        {
            public string File;
            public float Size;
            /// <summary>Real guns look like thin sticks from the high camera, so they are made wider.</summary>
            public float Wide;
            public Vector3 Grip, Stock, Support;
            /// <summary>
            /// Legs are folded forward along the barrel, because nobody runs with them open. Everything below the hinge
            /// (Z, then Y), from LegsReach.x behind it to LegsReach.y in front of it, turns by FoldBy degrees.
            /// </summary>
            public Vector2 Hinge, LegsReach;
            public float FoldBy;
            /// <summary>Carried in one hand, and held with two only to shoot.</summary>
            public bool Pistol;
            /// <summary>The left hand wraps around a handle at Support instead of lying under the gun.</summary>
            public bool FrontHandle;
            /// <summary>Degrees the barrel points up while shooting.</summary>
            public float AimUp;
        }

        static readonly Dictionary<WeaponClass, Gun> Guns = new()
        {
            [WeaponClass.Sniper] = new Gun
            {
                File = "Sniper1", Size = 0.8f, Wide = 1.2f,
                Hinge = new Vector2(0.24f, 0.34f), LegsReach = new Vector2(0.09f, 0.21f), FoldBy = 68f,
                Grip = new Vector3(0f, 0.25f, -0.52f), Stock = new Vector3(0f, 0.4f, -0.9f), Support = new Vector3(0f, 0.35f, 0.08f),
            },
            [WeaponClass.LightSniper] = new Gun
            {
                File = "Sniper2", Size = 0.74f, Wide = 1.35f,
                Grip = new Vector3(0f, 0.11f, -0.45f), Stock = new Vector3(0f, 0.23f, -0.9f), Support = new Vector3(0f, 0.2f, 0.16f),
            },
            [WeaponClass.RoyalSniper] = new Gun
            {
                File = "Sniper3", Size = 0.84f, Wide = 1.3f,
                Hinge = new Vector2(0.16f, 0.25f), LegsReach = new Vector2(0.08f, 0.12f), FoldBy = 86f,
                Grip = new Vector3(0f, 0.18f, -0.45f), Stock = new Vector3(0f, 0.23f, -0.845f), Support = new Vector3(0f, 0.255f, 0.03f),
            },
            [WeaponClass.GrenadeLauncher] = new Gun
            {
                File = "Grenade1", Size = 0.56f, Wide = 1.15f, FrontHandle = true, AimUp = 10f,
                Grip = new Vector3(0f, 0.27f, -0.4f), Stock = new Vector3(0f, 0.5f, -0.9f), Support = new Vector3(0f, 0.2f, 0.5f),
            },
            [WeaponClass.BigLauncher] = new Gun
            {
                File = "Grenade2", Size = 0.7f, Wide = 1.4f, AimUp = 10f,
                Grip = new Vector3(0f, 0.1f, -0.42f), Stock = new Vector3(0f, 0.13f, -0.78f), Support = new Vector3(0f, 0.06f, 0.14f),
            },
            // The first and the third have their magazine behind the grip, so they are short.
            [WeaponClass.FastRifle] = new Gun
            {
                File = "Rifle1", Size = 0.54f, Wide = 1.3f, FrontHandle = true,
                Grip = new Vector3(0f, 0.2f, -0.22f), Stock = new Vector3(0f, 0.42f, -0.9f), Support = new Vector3(0f, 0.22f, 0.53f),
            },
            [WeaponClass.AssaultRifle] = new Gun
            {
                File = "Rifle2", Size = 0.6f, Wide = 1.4f, FrontHandle = true,
                Grip = new Vector3(0f, 0.24f, -0.41f), Stock = new Vector3(0f, 0.37f, -0.9f), Support = new Vector3(0f, 0.28f, 0.37f),
            },
            [WeaponClass.HeavyRifle] = new Gun
            {
                File = "Rifle3", Size = 0.58f, Wide = 1.25f, FrontHandle = true,
                Grip = new Vector3(0f, 0.32f, -0.23f), Stock = new Vector3(0f, 0.45f, -0.9f), Support = new Vector3(0f, 0.32f, 0.155f),
            },
            // It has no stock, so Stock is only the spot where one would end. That keeps the gun in front of the shoulder.
            [WeaponClass.MachinePistol] = new Gun
            {
                File = "Pistol1", Pistol = true, Size = 0.42f, Wide = 1.1f,
                Grip = new Vector3(0f, 0.5f, -0.53f), Stock = new Vector3(0f, 0.85f, -1.2f), Support = new Vector3(0f, 0.78f, 0.42f),
            },
            // Everybody starts with this one. No stock and no front hand means it is held like a pistol.
            [WeaponClass.Pistol] = new Gun { File = "Pistol2", Pistol = true, Size = 0.3f, Wide = 1.3f, Grip = new Vector3(0f, 0.32f, -0.7f) },
            [WeaponClass.QuickPistol] = new Gun { File = "Pistol3", Pistol = true, Size = 0.29f, Wide = 1.5f, Grip = new Vector3(0f, 0.62f, -0.5f) },
        };

        [MenuItem("SnowRoyale/Give Fighters Their Guns")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Made)) AssetDatabase.CreateFolder(Weapons + "/Models", "Made");
            BuildGuns();
            ShowOnPrefabs();
            AssetDatabase.SaveAssets();
        }

        public static void ShowOnPrefabs()
        {
            // The prefabs show a gun before the match gives them one, so they should show the new ones too.
            foreach (string name in new[] { "Player", "Bot", "Pickup" })
            {
                string path = $"Assets/SnowRoyale/Prefabs/{name}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                MeshFilter shown = root.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Gun");
                WeaponClass first = name == "Pickup" ? WeaponClass.MachinePistol : WeaponClass.Pistol;
                var example = AssetDatabase.LoadAssetAtPath<WeaponData>($"{Weapons}/{first}.asset");
                shown.sharedMesh = example.mesh;
                shown.GetComponent<MeshRenderer>().sharedMaterial = example.material;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>The detailed model of a gun, and how its points move to where the finished gun has them.</summary>
        internal static void Source(WeaponClass weaponClass, out GameObject model, out Matrix4x4 place, out float size)
        {
            Gun gun = Guns[weaponClass];
            size = gun.Size;
            model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Weapons}/Models/Source/{gun.File}.fbx");
            place = Matrix4x4.Scale(new Vector3(gun.Size * gun.Wide, gun.Size, gun.Size)) * Matrix4x4.Translate(-gun.Grip);
        }

        /// <summary>Takes about ten seconds for each gun, so name the ones that changed to do only those.</summary>
        public static void BuildGuns(params WeaponClass[] only)
        {
            foreach ((WeaponClass weaponClass, Gun gun) in Guns)
            {
                if (only.Length > 0 && !only.Contains(weaponClass)) continue;
                string source = $"{Weapons}/Models/Source/{gun.File}";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(source + ".fbx");
                var look = AssetDatabase.LoadAssetAtPath<Texture2D>(source + ".png");
                var stretch = new Vector3(gun.Size * gun.Wide, gun.Size, gun.Size);
                string picture = $"{Made}/{weaponClass}.png";
                Mesh light = ModelSlimmer.Slim(model, look, Matrix4x4.Scale(stretch) * Matrix4x4.Translate(-gun.Grip), 2200, 1024, picture);
                if (gun.FoldBy > 0f) FoldLegs(light, gun);

                Mesh made = Save(weaponClass, light.vertices, light.normals, light.uv, light.triangles);
                Object.DestroyImmediate(light);

                string paint = $"{Made}/{weaponClass}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(paint);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
                    AssetDatabase.CreateAsset(material, paint);
                }
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
                EditorUtility.SetDirty(material);

                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>($"{Weapons}/{weaponClass}.asset");
                weapon.mesh = made;
                weapon.material = material;
                weapon.pistol = gun.Pistol;
                weapon.frontHandle = gun.FrontHandle;
                weapon.aimUp = gun.AimUp;
                weapon.shouldered = gun.Stock != Vector3.zero;
                weapon.stock = weapon.shouldered ? (gun.Stock - gun.Grip) * gun.Size : Vector3.zero;
                weapon.support = weapon.shouldered ? (gun.Support - gun.Grip) * gun.Size : Vector3.zero;
                EditorUtility.SetDirty(weapon);
            }
        }

        static void FoldLegs(Mesh mesh, Gun gun)
        {
            Vector2 hinge = gun.Hinge;
            Quaternion fold = Quaternion.Euler(-gun.FoldBy, 0f, 0f);
            Vector3[] v = mesh.vertices, n = mesh.normals;
            for (int i = 0; i < v.Length; i++)
            {
                float y = v[i].y / gun.Size + gun.Grip.y, z = v[i].z / gun.Size + gun.Grip.z;
                if (y > hinge.y - 0.02f || z < hinge.x - gun.LegsReach.x || z > hinge.x + gun.LegsReach.y) continue;
                Vector3 p = fold * new Vector3(0f, y - hinge.y, z - hinge.x);
                v[i] = new Vector3(v[i].x, (p.y + hinge.y - gun.Grip.y) * gun.Size, (p.z + hinge.x - gun.Grip.z) * gun.Size);
                n[i] = fold * n[i];
            }
            mesh.vertices = v;
            mesh.normals = n;
        }

        /// <summary>The finished gun, or null when it has not been built yet.</summary>
        public static Mesh Find(WeaponClass weaponClass) => AssetDatabase.LoadAssetAtPath<Mesh>($"{Made}/{weaponClass}.asset");

        static Mesh Save(WeaponClass weaponClass, Vector3[] vertices, Vector3[] normals, Vector2[] uvs, int[] triangles)
        {
            Mesh made = Find(weaponClass);
            bool isNew = made == null;
            if (isNew) made = new Mesh { name = weaponClass.ToString() };
            made.Clear();
            made.SetVertices(vertices);
            made.SetNormals(normals);
            made.SetUVs(0, uvs);
            made.SetTriangles(triangles, 0);
            made.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(made, $"{Made}/{weaponClass}.asset");
            EditorUtility.SetDirty(made);
            return made;
        }
    }
}
