using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = System.Random;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the light: a bright winter sky out of noise (HDR, so its sun is far brighter than white), the soft light
    /// that sky gives, sunbeams, calm snowfall and the colour grading. Everything is made here, nothing is downloaded.
    /// </summary>
    public static class LightBuilder
    {
        const string Folder = "Assets/SnowRoyale/Light/";
        const int SkySide = 128, Flakes = 420, Beams = 48;
        internal static readonly Quaternion SunTurn = Quaternion.Euler(43f, -66f, 0f);

        [MenuItem("SnowRoyale/Build Light")]
        public static void Build()
        {
            PlaceInScene();
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void PlaceInScene()
        {
            var match = Object.FindAnyObjectByType<MatchManager>();
            Light sun = Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional);
            sun.transform.rotation = SunTurn;
            sun.color = new Color(1f, 0.93f, 0.81f);
            sun.intensity = 0.95f;
            sun.shadowStrength = 0.9f;
            Cubemap sky = Sky(-(SunTurn * Vector3.forward), out float[] light);
            var clouds = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SnowRoyale/Storm/Drifts.png");

            Transform map = Object.FindAnyObjectByType<GroundMap>().transform;
            Material ground = map.Find("Ground").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            ground.SetTexture("_Clouds", clouds);
            ground.SetTexture("_Sky", sky);
            EditorUtility.SetDirty(ground);

            ground.SetFloat("_IceShine", 0.95f);
            Quality();
            foreach (string name in new[] { "Player", "Bot" }) Shadows($"Assets/SnowRoyale/Prefabs/{name}.prefab");

            GameObject old = GameObject.Find("/Light");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Light");
            Material rays = Paint("Beams");
            rays.SetTexture("_Clouds", clouds);
            rays.SetFloat("_Power", 0.75f);
            rays.SetColor("_Color", new Color(1f, 0.975f, 0.9f));
            Renderer beams = Show("Sunbeams", root.transform, Cloud("BeamStrips", Beams, 3, 0.4f, 1.9f, true), rays);
            Show("Snowfall", root.transform, Cloud("CalmFlakes", Flakes, 8, 0.045f, 0.1f, false), Paint("Snowfall"));

            var volume = new GameObject("Colours").AddComponent<Volume>();
            volume.transform.SetParent(root.transform, false);
            volume.sharedProfile = Colours();
            var drama = new GameObject("Last Knockout").AddComponent<Volume>();
            drama.transform.SetParent(root.transform, false);
            drama.sharedProfile = Drama();
            drama.priority = 10f;
            drama.weight = 0f;
            drama.enabled = false;
            Material haze = Paint("Mist");
            haze.SetTexture("_Noise", clouds);
            haze.SetTexture("_Clouds", clouds);
            Renderer mist = Show("Mist", root.transform, Layers("MistLayers", 0.45f, 1.5f), haze);
            Renderer moreMist = Show("More Mist", root.transform, Layers("MistMore", 0.95f, 2.2f), haze);
            Glow(match);
            // What shiny metal and ice mirror.
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = sky;
            RenderSettings.reflectionIntensity = 0.8f;

            Camera view = Object.FindAnyObjectByType<CameraRig>().GetComponent<Camera>();
            var mirror = root.AddComponent<IceMirror>();
            Set(mirror, so =>
            {
                so.FindProperty("view").objectReferenceValue = view;
                so.FindProperty("lake").vector2Value = new Vector2(-14f, 6f);
                so.FindProperty("seen").intValue = 1;
            });
            Set(root.AddComponent<SnowLight>(), so =>
            {
                so.FindProperty("view").objectReferenceValue = view;
                so.FindProperty("sun").objectReferenceValue = sun;
                so.FindProperty("mirror").objectReferenceValue = mirror;
                so.FindProperty("beams").objectReferenceValue = beams;
                so.FindProperty("mist").objectReferenceValue = mist;
                so.FindProperty("moreMist").objectReferenceValue = moreMist;
                so.FindProperty("drama").objectReferenceValue = drama;
                so.FindProperty("paintedShadows").objectReferenceValue = map.Find("Shadows").gameObject;
                SerializedProperty numbers = so.FindProperty("skyLight");
                numbers.arraySize = light.Length;
                for (int i = 0; i < light.Length; i++) numbers.GetArrayElementAtIndex(i).floatValue = light[i];
            });
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.7f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.64f, 0.76f);
            RenderSettings.ambientGroundColor = new Color(0.5f, 0.52f, 0.58f);
        }

        // ---------- Sky ----------

        /// <summary>Paints the sky on the six sides of a box, and works out how much light comes from every side.</summary>
        static Cubemap Sky(Vector3 toSun, out float[] light)
        {
            var sky = new Cubemap(SkySide, TextureFormat.RGB9e5Float, true) { name = "WinterSky", wrapMode = TextureWrapMode.Clamp };
            var probe = new SphericalHarmonicsL2();
            var pixels = new Color[SkySide * SkySide];
            for (int side = 0; side < 6; side++)
            {
                for (int y = 0; y < SkySide; y++)
                    for (int x = 0; x < SkySide; x++)
                    {
                        float u = (x + 0.5f) / SkySide * 2f - 1f, v = 1f - (y + 0.5f) / SkySide * 2f;
                        Vector3 way = side switch
                        {
                            0 => new Vector3(1f, v, -u), 1 => new Vector3(-1f, v, u), 2 => new Vector3(u, 1f, -v),
                            3 => new Vector3(u, -1f, v), 4 => new Vector3(u, v, 1f), _ => new Vector3(-u, v, -1f)
                        };
                        // The corners of a box are further away than its middle, so they count for less.
                        float size = 1f / Mathf.Pow(way.sqrMagnitude, 1.5f);
                        way.Normalize();
                        Color c = SkyColour(way, toSun);
                        pixels[y * SkySide + x] = c;
                        // The sun itself is the scene's light already.
                        probe.AddDirectionalLight(way, new Color(Mathf.Min(c.r, 1.6f), Mathf.Min(c.g, 1.6f), Mathf.Min(c.b, 1.6f)), size);
                    }
                sky.SetPixels(pixels, (CubemapFace)side);
            }
            sky.Apply(true, true);
            string path = Folder + "WinterSky.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(sky, path);

            // Flat snow gets as much light from above as the game had before, now with real directions in it.
            var result = new Color[1];
            probe.Evaluate(new[] { Vector3.up }, result);
            probe *= 0.6f / result[0].g;
            light = new float[27];
            for (int i = 0; i < 27; i++) light[i] = probe[i / 9, i % 9];
            return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        static Color SkyColour(Vector3 way, Vector3 toSun)
        {
            // Below the horizon is snow, which throws a lot of light back up.
            if (way.y < 0f) return Color.Lerp(new Color(0.95f, 0.98f, 1.05f), new Color(0.6f, 0.66f, 0.78f), -way.y);
            float high = Mathf.Pow(way.y, 0.55f);
            Color blue = Color.Lerp(new Color(1.05f, 1.08f, 1.12f), new Color(0.2f, 0.42f, 0.85f), high);
            Vector2 at = new Vector2(way.x, way.z) / (way.y + 0.18f);
            float cloud = 0f, part = 0.5f, scale = 1.3f;
            for (int i = 0; i < 5; i++, part *= 0.5f, scale *= 2.1f) cloud += Mathf.PerlinNoise(at.x * scale + 50f + i * 9f, at.y * scale + 50f) * part;
            float cover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.66f, cloud)) * 0.85f;
            Color puff = Color.Lerp(new Color(1.25f, 1.25f, 1.28f), new Color(0.62f, 0.68f, 0.8f), Mathf.InverseLerp(0.5f, 0.78f, cloud));
            float near = Mathf.Max(0f, Vector3.Dot(way, toSun));
            Color warm = new Color(1f, 0.86f, 0.62f);
            return Color.Lerp(blue, puff, cover) + warm * (Mathf.Pow(near, 6f) * 0.35f + Mathf.Pow(near, 90f) * 1.5f + (near > 0.9985f ? 60f : 0f));
        }

        // ---------- Sunbeams and snowfall ----------

        /// <summary>Many little squares in one mesh. The shader gives each its place, so only random numbers are stored.</summary>
        static Mesh Cloud(string name, int count, int seed, float small, float big, bool strips)
        {
            var random = new Random(seed);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var places = new Vector3[count * 4];
            var about = new Vector4[count * 4];
            var triangles = new List<int>(count * 6);
            for (int i = 0; i < count; i++)
            {
                // Beams stand on a loose grid, or some would lie on top of each other and be much too bright.
                var place = strips ? new Vector3((i % 8 + Next(0.1f, 0.9f)) / 8f, 0f, (i / 8 + Next(0.1f, 0.9f)) / 6f) : new Vector3(Next(0f, 1f), Next(0f, 1f), Next(0f, 1f));
                float size = Next(small, big), bright = Next(0.5f, 1f);
                for (int k = 0; k < 4; k++)
                {
                    places[i * 4 + k] = place;
                    about[i * 4 + k] = new Vector4((k & 1) * 2 - 1, strips ? k >> 1 : (k >> 1) * 2 - 1, size, bright);
                }
                int v = i * 4;
                triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(places);
            mesh.SetUVs(0, about);
            mesh.SetTriangles(triangles, 0);
            // The shaders move the points, so Unity must never think the mesh is out of sight.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            string path = $"{Folder}{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material Paint(string name)
        {
            string path = $"{Folder}{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>($"{Folder}{name}.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Renderer Show(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name) { layer = MapBuilder.OnGround };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            return look;
        }

        // ---------- Mist and glowing things ----------

        /// <summary>Flat sheets above each other. The shader lays them on the hills around the camera.</summary>
        static Mesh Layers(string name, params float[] heights)
        {
            const int wide = 27, deep = 21;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            foreach (float height in heights)
            {
                int first = points.Count;
                for (int z = 0; z <= deep; z++)
                    for (int x = 0; x <= wide; x++) points.Add(new Vector3(x - wide / 2, height, z - deep / 2));
                for (int z = 0; z < deep; z++)
                    for (int x = 0; x < wide; x++)
                    {
                        int a = first + z * (wide + 1) + x, c = a + wide + 1;
                        triangles.AddRange(new[] { a, c, c + 1, a, c + 1, a + 1 });
                    }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            string path = $"{Folder}{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Bullets, grenades and the rings under guns shine brighter than white, and shots flash.</summary>
        static void Glow(MatchManager match)
        {
            const string prefabs = "Assets/SnowRoyale/Prefabs/";
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SnowRoyale/Art/Palette.png");
            Shining(prefabs + "Bullet.prefab", "Bullet", Shine("BulletGlow", palette, new Color(3.2f, 2.6f, 2.2f)));
            Shining(prefabs + "Grenade.prefab", "Grenade", Shine("GrenadeGlow", palette, new Color(2.4f, 1.8f, 1.8f)));
            Shining(prefabs + "Pickup.prefab", "Glow", Shine("RingGlow", palette, new Color(0.45f, 0.95f, 1.5f)));

            Transform old = match.transform.Find("Flashes");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var flashes = new GameObject("Flashes");
            flashes.transform.SetParent(match.transform, false);
            Material flame = Paint("Glow");
            Set(flashes.AddComponent<Flashes>(), so => so.FindProperty("glow").objectReferenceValue = flame);
        }

        static Material Shine(string name, Texture2D picture, Color bright)
        {
            string path = $"{Folder}{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", picture);
            material.SetColor("_BaseColor", bright);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Shining(string path, string part, Material material)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == part).sharedMaterial = material;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // ---------- Colours ----------

        /// <summary>For the slow motion of the last knockout: dark corners, colours that part at the rim, and a stronger glow.</summary>
        static VolumeProfile Drama()
        {
            VolumeProfile profile = NewProfile("LastKnockout");
            var corners = Add<Vignette>(profile);
            corners.color.Override(new Color(0.02f, 0.05f, 0.14f));
            corners.intensity.Override(0.42f);
            corners.smoothness.Override(0.45f);
            Add<ChromaticAberration>(profile).intensity.Override(0.3f);
            var colour = Add<ColorAdjustments>(profile);
            colour.postExposure.Override(0.45f);
            colour.contrast.Override(20f);
            colour.saturation.Override(-4f);
            Add<Bloom>(profile).intensity.Override(0.65f);
            return Finish(profile);
        }

        static VolumeProfile NewProfile(string name)
        {
            string path = $"{Folder}{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T part = profile.Add<T>();
            part.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(part, profile);
            return part;
        }

        static VolumeProfile Finish(VolumeProfile profile)
        {
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>
        /// The film look: ACES keeps colour in very bright things instead of cutting them off at white, and the glow
        /// (bloom) only begins above white. On top blue shadows, warm sunlight, and a little more colour and contrast.
        /// </summary>
        static VolumeProfile Colours()
        {
            VolumeProfile profile = NewProfile("Colours");
            Add<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.25f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.6f);
            bloom.clamp.Override(8f);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(4);
            bloom.highQualityFiltering.Override(false);
            var colour = Add<ColorAdjustments>(profile);
            // ACES makes the middle darker, so give that light back.
            colour.postExposure.Override(0.75f);
            colour.contrast.Override(8f);
            colour.saturation.Override(12f);
            var split = Add<SplitToning>(profile);
            split.shadows.Override(new Color(0.36f, 0.47f, 0.66f));
            split.highlights.Override(new Color(0.58f, 0.52f, 0.42f));
            split.balance.Override(-10f);
            var corners = Add<Vignette>(profile);
            corners.color.Override(new Color(0.08f, 0.14f, 0.28f));
            corners.intensity.Override(0.2f);
            corners.smoothness.Override(0.5f);
            return Finish(profile);
        }

        // ---------- Strong devices ----------

        /// <summary>The quality called PC gets the heavy effects, for strong phones as well.</summary>
        static void Quality()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            Set(asset, so =>
            {
                so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.FindProperty("m_SoftShadowQuality").intValue = 2;
                so.FindProperty("m_ShadowDistance").floatValue = 62f;
                so.FindProperty("m_ShadowCascadeCount").intValue = 1;
                so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 0;
                so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
                so.FindProperty("m_SupportsHDR").boolValue = true;
                so.FindProperty("m_RequireOpaqueTexture").boolValue = false;
                so.FindProperty("m_RequireDepthTexture").boolValue = false;
                so.FindProperty("m_MSAA").intValue = 1;
                so.FindProperty("m_RenderScale").floatValue = 1f;
                SerializedProperty list = so.FindProperty("m_RendererDataList");
                list.arraySize = 2;
                list.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Mobile_Renderer.asset");
            });
            // SnowLight decides for each device whether the camera really uses it.
            Set(AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Mobile_RPAsset.asset"), so => so.FindProperty("m_SupportsHDR").boolValue = true);
            Set(AssetDatabase.LoadMainAssetAtPath("Assets/Settings/PC_Renderer.asset"), so => so.FindProperty("m_RenderingMode").intValue = 0);
            foreach (ScreenSpaceAmbientOcclusion corners in AssetDatabase.LoadAllAssetsAtPath("Assets/Settings/PC_Renderer.asset").OfType<ScreenSpaceAmbientOcclusion>())
                Set(corners, so =>
                {
                    so.FindProperty("m_Active").boolValue = true;
                    SerializedProperty all = so.FindProperty("m_Settings");
                    all.FindPropertyRelative("AfterOpaque").boolValue = true;
                    all.FindPropertyRelative("Downsample").boolValue = true;
                    all.FindPropertyRelative("Source").intValue = 0;
                    all.FindPropertyRelative("Radius").floatValue = 0.55f;
                    all.FindPropertyRelative("Intensity").floatValue = 1.1f;
                    all.FindPropertyRelative("Falloff").floatValue = 120f;
                });
            // Phones may use both qualities, and start with the light one.
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = settings.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++) levels.GetArrayElementAtIndex(i).FindPropertyRelative("excludedTargetPlatforms").arraySize = 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Lets the body and the gun of a fighter throw a shadow when shadows are on.</summary>
        static void Shadows(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            foreach (Renderer look in root.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r.name == "Gun"))
            {
                look.shadowCastingMode = ShadowCastingMode.On;
                look.receiveShadows = true;
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void Set(Object target, System.Action<SerializedObject> change)
        {
            var so = new SerializedObject(target);
            change(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
