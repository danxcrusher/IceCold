using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Generates the placeholder art, prefabs and Arena scene. Running it again replaces those,
    /// but keeps the weapon assets so balance changes survive.
    /// </summary>
    public static class ArenaBuilder
    {
        const string Root = "Assets/SnowRoyale";
        const string Art = Root + "/Art";
        const string Prefabs = Root + "/Prefabs";
        const string Weapons = Root + "/Weapons";
        const string ScenePath = Root + "/Scenes/Arena.unity";
        const float MapHalf = 100f;

        const int Snow = 0, Ice = 1, Pine = 2, Trunk = 3, Rock = 4, Wood = 5, Orange = 6, Purple = 7,
            Skin = 8, Gun = 9, GunMetal = 10, BarBack = 11, Green = 12, Red = 13, Tracer = 14, PineLight = 15;

        static readonly Color32[] Palette =
        {
            new Color32(240, 247, 255, 255), new Color32(140, 200, 240, 255), new Color32(38, 92, 84, 255),
            new Color32(104, 72, 54, 255), new Color32(120, 134, 154, 255), new Color32(176, 124, 74, 255),
            new Color32(255, 138, 48, 255), new Color32(120, 92, 200, 255), new Color32(94, 160, 214, 255),
            new Color32(44, 50, 66, 255), new Color32(150, 162, 182, 255), new Color32(26, 32, 46, 255),
            new Color32(92, 214, 110, 255), new Color32(232, 74, 74, 255), new Color32(255, 214, 90, 255),
            new Color32(62, 126, 108, 255),
        };

        [MenuItem("SnowRoyale/Build Step 1 Arena")]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild the arena?",
                    "This replaces the Arena scene, prefabs and placeholder art. Weapon numbers are kept.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
        }

        /// <summary>The simple arena first, then the yetis, their guns and the big map on top.</summary>
        public static void BuildAll()
        {
            Build();
            YetiBuilder.Build();
            WeaponBuilder.Build();
            MapBuilder.PlaceInScene();
        }

        public static void Build()
        {
            foreach (string folder in new[] { Art, Prefabs, Weapons, Root + "/Scenes" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            Texture2D palette = SaveTexture("Palette", PaletteTexture(), false);
            Texture2D snow = SaveTexture("SnowGround", SnowTexture(), true);
            Material lit = Mat("Lit", "Universal Render Pipeline/Simple Lit", palette, Color.white);
            Material unlit = Mat("Unlit", "Universal Render Pipeline/Unlit", palette, Color.white);
            Material shadow = Transparent(Mat("Shadow", "Universal Render Pipeline/Unlit", null, new Color(0.15f, 0.25f, 0.45f, 0.35f)));
            Material stormMat = Transparent(Mat("Storm", "Universal Render Pipeline/Unlit", null, new Color(0.45f, 0.4f, 0.95f, 0.35f)));
            stormMat.SetFloat("_Cull", (float)CullMode.Off);
            Material ring = Mat("ZoneRing", "Universal Render Pipeline/Unlit", null, new Color(0.2f, 0.55f, 1f));
            Material ground = Mat("Ground", "Universal Render Pipeline/Simple Lit", snow, Color.white);
            ground.SetTextureScale("_BaseMap", new Vector2(20f, 20f));

            WeaponData pistol = Weapon("Revolver", WeaponClass.Pistol, 20f, 1, 2.5f, 0.42f, 6, 1.4f, 40f, 2.5f, 16f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.2f), new Vector3(0.14f, 0.18f, 0.5f), Gun));
            WeaponData sniper = Weapon("Heavy Sniper", WeaponClass.Sniper, 80f, 1, 0.3f, 1.5f, 5, 2.6f, 80f, 6.2f, 18.6f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.55f), new Vector3(0.12f, 0.14f, 1.4f), Pine)
                    .Box(new Vector3(0f, 0.16f, 0.35f), new Vector3(0.12f, 0.12f, 0.36f), Ice));
            WeaponData lightSniper = Weapon("Quick Sniper", WeaponClass.LightSniper, 40f, 1, 0.8f, 0.8f, 8, 2f, 65f, 5f, 18.6f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.5f), new Vector3(0.12f, 0.14f, 1.2f), Orange));
            WeaponData royalSniper = Weapon("Royal Sniper", WeaponClass.RoyalSniper, 60f, 1, 0.5f, 1.1f, 10, 2.8f, 70f, 5.8f, 18.6f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.5f), new Vector3(0.12f, 0.14f, 1.3f), Red));
            WeaponData machinePistol = Weapon("Machine Pistol", WeaponClass.MachinePistol, 7f, 1, 8f, 0.07f, 40, 1.8f, 38f, 2.5f, 16f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.2f), new Vector3(0.16f, 0.2f, 0.6f), GunMetal));
            WeaponData quickPistol = Weapon("Quick Pistol", WeaponClass.QuickPistol, 16f, 1, 4f, 0.22f, 15, 1.5f, 42f, 3f, 16f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.2f), new Vector3(0.14f, 0.18f, 0.5f), Red));

            (WeaponData launcher, WeaponData bigLauncher) = Launchers();

            Mesh barBack = SaveMesh("BarBack", new LowPolyMesh().Quad(
                new Vector3(-0.64f, -0.11f, 0f), new Vector3(-0.64f, 0.11f, 0f), new Vector3(0.64f, 0.11f, 0f), new Vector3(0.64f, -0.11f, 0f), BarBack));
            GameObject player = FighterPrefab("Player", Orange, Green, barBack, pistol, lit, unlit, shadow);
            GameObject bot = FighterPrefab("Bot", Purple, Red, barBack, pistol, lit, unlit, shadow);
            GameObject bullet = BulletPrefab(unlit);
            GameObject pickup = PickupPrefab(machinePistol, lit, unlit);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Lighting();
            Ground(ground, lit);
            Scenery(lit, shadow);
            Storm storm = StormObject(stormMat, ring);
            CameraRig rig = CameraObject();

            var systems = new GameObject("Match");
            var match = systems.AddComponent<MatchManager>();
            var bullets = Child("Bullets", systems.transform).AddComponent<BulletSystem>();
            Set(bullets, "bulletPrefab", bullet);
            var loot = Child("Loot", systems.transform).AddComponent<LootSystem>();
            Set(loot, "pickupPrefab", pickup);
            var controls = systems.AddComponent<PlayerControls>();
            Hud hud = BuildHud(controls);

            // Opening the new scene unloads prefab components fetched before it, so get them here.
            Set(match, "playerPrefab", player.GetComponent<Combatant>());
            Set(match, "botPrefab", bot.GetComponent<Combatant>());
            Set(match, "startingWeapon", pistol);
            SetArray(match, "lootWeapons", quickPistol, sniper, machinePistol, launcher, lightSniper, quickPistol, royalSniper, machinePistol, bigLauncher);
            Set(match, "mapHalfSize", MapHalf);
            Set(match, "bullets", bullets);
            AddGrenades(match);
            Set(match, "loot", loot);
            Set(match, "storm", storm);
            Set(match, "cameraRig", rig);
            Set(match, "controls", controls);
            Set(match, "hud", hud);
            AddOnline(match);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)
                    .Select(s => new EditorBuildSettingsScene(s.path, false))).ToArray();
            MobileSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("SnowRoyale: Arena scene is ready. Press Play.");
        }

        // ---------- Project settings ----------

        static void MobileSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            int mobile = System.Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile >= 0) QualitySettings.SetQualityLevel(mobile, true);

            // Characters and trees carry painted blob shadows, so real-time shadows would only cost frame time.
            var pipeline = AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Mobile_RPAsset.asset");
            if (pipeline == null) return;
            var so = new SerializedObject(pipeline);
            SetNumber(so, "m_MainLightShadowsSupported", 0);
            SetNumber(so, "m_AdditionalLightsRenderingMode", 0);
            SetNumber(so, "m_SupportsHDR", 0);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetNumber(SerializedObject so, string name, int value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning($"SnowRoyale: render setting {name} not found, skipped."); return; }
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value != 0;
            else p.intValue = value;
        }

        // ---------- World ----------

        static void Lighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.7f, 0.84f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 0.9f;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;
        }

        static void Ground(Material ground, Material lit)
        {
            // One quad, a little larger than the play area so the edge stays off screen.
            float half = MapHalf + 40f;
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-half, 0f, -half), new Vector3(-half, 0f, half), new Vector3(half, 0f, half), new Vector3(half, 0f, -half) };
            mesh.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            Visual("Ground", null, SaveMesh("Ground", mesh), ground);

            Mesh bank = SaveMesh("SnowBank", new LowPolyMesh().Box(new Vector3(0f, 1f, 0f), new Vector3(MapHalf * 2f + 6f, 2f, 3f), Ice)
                .Box(new Vector3(0f, 2.1f, 0f), new Vector3(MapHalf * 2f + 6f, 0.4f, 3.4f), Snow));
            var walls = new GameObject("Map Edge").transform;
            for (int i = 0; i < 4; i++)
            {
                GameObject wall = Visual("Snow Bank", walls, bank, lit);
                wall.transform.rotation = Quaternion.Euler(0f, i * 90f, 0f);
                wall.transform.position = wall.transform.forward * (MapHalf + 1.5f);
                var box = wall.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 2f, 0f);
                box.size = new Vector3(MapHalf * 2f + 6f, 4f, 3f);
            }
        }

        static void Scenery(Material lit, Material shadow)
        {
            Mesh tree = SaveMesh("Tree", new LowPolyMesh()
                .Cylinder(Vector3.zero, 0.24f, 0.2f, 0.9f, 6, Trunk)
                .Cylinder(new Vector3(0f, 0.7f, 0f), 1.35f, 0f, 1.7f, 7, Pine)
                .Cylinder(new Vector3(0f, 1.6f, 0f), 1.05f, 0f, 1.5f, 7, PineLight)
                .Cylinder(new Vector3(0f, 2.45f, 0f), 0.7f, 0f, 1.2f, 7, Snow)
                .NextSubmesh().Disc(new Vector3(0.25f, 0.03f, -0.2f), 1.45f, 12, Snow));
            Mesh rock = SaveMesh("Rock", new LowPolyMesh()
                .Cylinder(Vector3.zero, 1.25f, 0.8f, 1.3f, 6, Rock)
                .Cylinder(new Vector3(0f, 1.3f, 0f), 0.84f, 0.45f, 0.3f, 6, Snow)
                .NextSubmesh().Disc(new Vector3(0.2f, 0.03f, -0.15f), 1.6f, 12, Snow));
            Mesh crate = SaveMesh("Crate", new LowPolyMesh()
                .Box(new Vector3(0f, 0.75f, 0f), new Vector3(1.5f, 1.5f, 1.5f), Wood)
                .Box(new Vector3(0f, 1.56f, 0f), new Vector3(1.56f, 0.14f, 1.56f), Snow)
                .NextSubmesh().Disc(new Vector3(0.15f, 0.03f, -0.15f), 1.25f, 12, Snow));

            GameObject treePrefab = SceneryPrefab("Tree", tree, lit, shadow, go =>
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = 0.4f; c.height = 3f; c.center = new Vector3(0f, 1.5f, 0f);
            });
            GameObject rockPrefab = SceneryPrefab("Rock", rock, lit, shadow, go =>
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = 1.1f; c.height = 4f; c.center = new Vector3(0f, 1f, 0f);
            });
            GameObject cratePrefab = SceneryPrefab("Crate", crate, lit, shadow, go =>
            {
                var c = go.AddComponent<BoxCollider>();
                c.size = new Vector3(1.5f, 3f, 1.5f); c.center = new Vector3(0f, 1.5f, 0f);
            });

            // A fixed seed gives everyone the same map.
            var random = new System.Random(2026);
            var taken = new List<Vector3>();
            var parent = new GameObject("Scenery").transform;
            Scatter(treePrefab, 230, 3.4f, 0.85f, 1.3f, random, taken, parent);
            Scatter(rockPrefab, 80, 4f, 0.8f, 1.25f, random, taken, parent);
            Scatter(cratePrefab, 70, 3.2f, 1f, 1f, random, taken, parent);
        }

        static void Scatter(GameObject prefab, int count, float spacing, float minScale, float maxScale,
            System.Random random, List<Vector3> taken, Transform parent)
        {
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            int placed = 0;
            for (int attempt = 0; attempt < count * 20 && placed < count; attempt++)
            {
                var at = new Vector3(Range(-MapHalf + 3f, MapHalf - 3f), 0f, Range(-MapHalf + 3f, MapHalf - 3f));
                if (taken.Any(t => (t - at).sqrMagnitude < spacing * spacing)) continue;
                taken.Add(at);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Range(0f, 360f), 0f));
                go.transform.localScale = Vector3.one * Range(minScale, maxScale);
                placed++;
            }
        }

        static Storm StormObject(Material wallMaterial, Material ringMaterial)
        {
            var root = new GameObject("Storm");
            var storm = root.AddComponent<Storm>();

            var wall = new LowPolyMesh();
            const int sides = 48;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                wall.Quad(p, p + Vector3.up * 5f, q + Vector3.up * 5f, q, Ice);
            }
            GameObject wallObject = Visual("Wall", root.transform, SaveMesh("StormWall", wall), wallMaterial);

            GameObject ringObject = Child("Next Zone", root.transform);
            ringObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var line = ringObject.AddComponent<LineRenderer>();
            line.sharedMaterial = ringMaterial;
            line.alignment = LineAlignment.TransformZ;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.35f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;

            Set(storm, "wall", wallObject.transform);
            Set(storm, "nextRing", line);
            return storm;
        }

        static CameraRig CameraObject()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            // CameraRig sets the lens, distance and tilt to suit the screen.
            camera.fieldOfView = 30f;
            camera.nearClipPlane = 1f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.8f, 0.88f, 0.96f);
            camera.allowHDR = false;
            go.transform.SetPositionAndRotation(new Vector3(0f, 35.3f, -27.6f), Quaternion.Euler(52f, 0f, 0f));
            go.AddComponent<AudioListener>();
            return go.AddComponent<CameraRig>();
        }

        // ---------- Online play ----------

        /// <summary>Adds online play to an Arena that was built before it existed, keeping everything else.</summary>
        public static void UpgradeOpenArena()
        {
            foreach (string name in new[] { "Player", "Bot" })
            {
                string path = $"{Prefabs}/{name}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                MakeOnline(root, name == "Bot");
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }

            var match = Object.FindAnyObjectByType<MatchManager>();
            var hud = Object.FindAnyObjectByType<Hud>();
            Transform start = hud.transform.Find("Safe Area/Start Panel");
            AddOnlineMenu(hud, start, start.Find("Start").GetComponent<Button>());
            AddOnline(match);
            EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
            EditorSceneManager.SaveScene(match.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Lets a fighter be shared between players. Playing alone ignores these parts.</summary>
        static void MakeOnline(GameObject root, bool isBot)
        {
            var identity = root.GetComponent<NetworkObject>();
            if (identity == null) identity = root.AddComponent<NetworkObject>();
            // A bot moves to another player's game when the one running it leaves. A player's fighter leaves with them.
            SetFlags(identity, "Ownership", isBot ? NetworkObject.OwnershipStatus.Distributable : NetworkObject.OwnershipStatus.None);
            identity.DontDestroyWithOwner = isBot;

            var mover = root.GetComponent<NetworkTransform>();
            if (mover == null) mover = root.AddComponent<NetworkTransform>();
            mover.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            mover.SyncPositionY = false;
            mover.SyncRotAngleX = mover.SyncRotAngleY = mover.SyncRotAngleZ = false;
            mover.SyncScaleX = mover.SyncScaleY = mover.SyncScaleZ = false;
            mover.PositionThreshold = 0.03f;
            mover.UseHalfFloatPrecision = true;

            var net = root.GetComponent<NetFighter>();
            if (net == null) net = root.AddComponent<NetFighter>();
            Edit(net, "isBot", p => p.boolValue = isBot);
        }

        static void AddOnline(MatchManager match)
        {
            var refereeObject = new GameObject("NetMatch", typeof(NetworkObject), typeof(NetMatch));
            var identity = refereeObject.GetComponent<NetworkObject>();
            SetFlags(identity, "Ownership", NetworkObject.OwnershipStatus.SessionOwner);
            identity.DontDestroyWithOwner = true;
            GameObject referee = SavePrefab(refereeObject);

            // Unity keeps this transport's type private, so it has to be found by name.
            System.Type transport = typeof(IMultiplayerService).Assembly.GetType("Unity.Services.DistributedAuthority.DistributedAuthorityTransport", true);
            var netObject = new GameObject("Network", typeof(NetworkManager), transport);
            var net = netObject.GetComponent<NetworkManager>();
            net.NetworkConfig ??= new NetworkConfig();
            net.NetworkConfig.NetworkTransport = netObject.GetComponent<UnityTransport>();
            net.NetworkConfig.NetworkTopology = NetworkTopologyTypes.DistributedAuthority;
            net.NetworkConfig.EnableSceneManagement = false;
            net.NetworkConfig.TickRate = 20;
            net.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            net.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(NetworkPrefabs(referee));
            EditorUtility.SetDirty(net);

            var online = match.gameObject.AddComponent<OnlineSession>();
            Set(online, "matchPrefab", referee.GetComponent<NetMatch>());
            Set(match, "online", online);
        }

        /// <summary>The list of everything that may appear online. All players need the same list.</summary>
        static NetworkPrefabsList NetworkPrefabs(GameObject referee)
        {
            const string path = "Assets/DefaultNetworkPrefabs.asset";
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(path);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, path);
            }
            foreach (GameObject prefab in new[] { AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Player.prefab"),
                         AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Bot.prefab"), referee })
                if (!list.Contains(prefab)) list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            return list;
        }

        static void AddOnlineMenu(Hud hud, Transform panel, Button alone)
        {
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Button online = MakeButton("Online", panel, middle, new Vector2(0f, -50f), new Vector2(460f, 100f), "PLAY ONLINE", out _);
            var aloneRect = (RectTransform)alone.transform;
            aloneRect.anchoredPosition = new Vector2(0f, -170f);
            aloneRect.sizeDelta = new Vector2(460f, 90f);
            alone.GetComponentInChildren<Text>().text = "PLAY ALONE";
            Text status = Label("Online Status", panel, middle, new Vector2(0f, -270f), new Vector2(1100f, 90f), 32, TextAnchor.MiddleCenter);
            Set(hud, "onlineButton", online);
            Set(hud, "onlineStatus", status);
        }

        static void SetFlags(Object target, string field, NetworkObject.OwnershipStatus value) =>
            Edit(target, field, p => p.intValue = (int)value);

        // ---------- Prefabs ----------

        static GameObject FighterPrefab(string name, int coat, int bar, Mesh barBack, WeaponData weapon,
            Material lit, Material unlit, Material shadow)
        {
            Mesh body = SaveMesh(name + "Body", new LowPolyMesh()
                .Box(new Vector3(-0.2f, 0.2f, 0f), new Vector3(0.28f, 0.4f, 0.36f), Gun)
                .Box(new Vector3(0.2f, 0.2f, 0f), new Vector3(0.28f, 0.4f, 0.36f), Gun)
                .Cylinder(new Vector3(0f, 0.38f, 0f), 0.52f, 0.4f, 0.75f, 8, coat)
                .Cylinder(new Vector3(0f, 1.1f, 0f), 0.42f, 0.42f, 0.16f, 8, Snow)
                .Cylinder(new Vector3(0f, 1.24f, 0f), 0.38f, 0.34f, 0.46f, 8, coat)
                .Box(new Vector3(0f, 1.46f, 0.3f), new Vector3(0.46f, 0.28f, 0.16f), Skin)
                .Box(new Vector3(0f, 0.8f, -0.45f), new Vector3(0.5f, 0.5f, 0.24f), Wood)
                .NextSubmesh().Disc(new Vector3(0f, 0.04f, 0f), 0.7f, 12, Snow));

            var root = new GameObject(name);
            var controller = root.AddComponent<CharacterController>();
            controller.radius = 0.5f;
            controller.height = 1.8f;
            controller.center = new Vector3(0f, 0.95f, 0f);
            controller.stepOffset = 0f;
            controller.slopeLimit = 0f;
            controller.minMoveDistance = 0f;

            GameObject visual = Visual("Visual", root.transform, body, lit, shadow);
            GameObject gun = Visual("Gun", visual.transform, weapon.mesh, lit);
            gun.transform.localPosition = new Vector3(0.34f, 0.9f, 0.35f);

            GameObject bars = Child("Health Bar", root.transform);
            bars.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            bars.transform.localRotation = Quaternion.Euler(52f, 0f, 0f);
            Visual("Back", bars.transform, barBack, unlit);
            // The fill grows from its left edge, so its mesh starts at zero.
            Mesh fill = SaveMesh(name + "BarFill", new LowPolyMesh().Quad(
                new Vector3(0f, -0.07f, 0f), new Vector3(0f, 0.07f, 0f), new Vector3(1.2f, 0.07f, 0f), new Vector3(1.2f, -0.07f, 0f), bar));
            GameObject fillObject = Visual("Fill", bars.transform, fill, unlit);
            fillObject.transform.localPosition = new Vector3(-0.6f, 0f, -0.03f);

            var fighter = root.AddComponent<Combatant>();
            Set(fighter, "visual", visual.transform);
            Set(fighter, "gun", gun.GetComponent<MeshFilter>());
            Set(fighter, "healthFill", fillObject.transform);
            MakeOnline(root, name == "Bot");
            return SavePrefab(root);
        }

        static GameObject BulletPrefab(Material unlit)
        {
            Mesh mesh = SaveMesh("Bullet", new LowPolyMesh().Box(Vector3.zero, new Vector3(0.13f, 0.13f, 0.7f), Tracer));
            return SavePrefab(Visual("Bullet", null, mesh, unlit));
        }

        static GameObject PickupPrefab(WeaponData sample, Material lit, Material unlit)
        {
            var root = new GameObject("Pickup");
            // The gun comes first because LootSystem swaps the first mesh it finds.
            GameObject gun = Visual("Gun", root.transform, sample.mesh, lit);
            gun.transform.localPosition = new Vector3(0f, 0.7f, -0.4f);
            gun.transform.localScale = Vector3.one * 1.5f;
            Visual("Glow", root.transform, SaveMesh("PickupGlow", new LowPolyMesh().Disc(new Vector3(0f, 0.05f, 0f), 0.85f, 14, Ice)), unlit);
            return SavePrefab(root);
        }

        static GameObject SceneryPrefab(string name, Mesh mesh, Material lit, Material shadow, System.Action<GameObject> addCollider)
        {
            GameObject go = Visual(name, null, mesh, lit, shadow);
            addCollider(go);
            return SavePrefab(go);
        }

        static GameObject SavePrefab(GameObject go)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Prefabs}/{go.name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        public static (WeaponData, WeaponData) Launchers() => (
            Weapon("Grenade Launcher", WeaponClass.GrenadeLauncher, 45f, 1, 0f, 0.8f, 6, 3.5f, 17f, 4f, 18f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.4f), new Vector3(0.24f, 0.24f, 0.9f), Wood), 3.2f),
            Weapon("Big Launcher", WeaponClass.BigLauncher, 80f, 1, 0f, 0.6f, 1, 2.2f, 19f, 4f, 18f,
                new LowPolyMesh().Box(new Vector3(0f, 0f, 0.5f), new Vector3(0.2f, 0.2f, 1.1f), GunMetal), 4.5f));

        /// <summary>Puts the grenades, their explosions and the landing circle into the match. Safe to run again.</summary>
        public static void AddGrenades(MatchManager match)
        {
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>($"{Art}/Unlit.mat");
            Material blast = Mat("Blast", "Universal Render Pipeline/Particles/Unlit", null, Color.white);
            Mesh chunk = SaveMesh("BlastChunk", new LowPolyMesh().Ball(Vector3.zero, 0.5f, Snow));

            GameObject grenade = Visual("Grenade", null, SaveMesh("Grenade", new LowPolyMesh().Ball(Vector3.zero, 0.2f, Red)), unlit);
            var trail = grenade.AddComponent<TrailRenderer>();
            trail.sharedMaterial = blast;
            trail.time = 0.35f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.22f, 1f, 0f);
            trail.startColor = trail.endColor = new Color(1f, 0.55f, 0.2f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            grenade = SavePrefab(grenade);

            Transform old = match.transform.Find("Grenades");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var system = Child("Grenades", match.transform).AddComponent<GrenadeSystem>();
            GameObject circle = Visual("Landing Circle", system.transform, SaveMesh("LandingCircle", new LowPolyMesh().Ring(1f, 0.07f, 40, Orange)), unlit);
            circle.SetActive(false);
            Set(system, "grenadePrefab", grenade);
            Set(system, "circle", circle.transform);
            Set(system, "chunk", chunk);
            Set(system, "paint", blast);
            Set(match, "grenades", system);
        }

        static WeaponData Weapon(string displayName, WeaponClass weaponClass, float damage, int pellets, float spread,
            float fireInterval, int magazine, float reload, float speed, float lead, float view, LowPolyMesh shape, float blast = 0f)
        {
            Mesh mesh = SaveMesh("Gun" + weaponClass, shape);
            string path = $"{Weapons}/{weaponClass}.asset";
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponData>();
                weapon.displayName = displayName;
                weapon.weaponClass = weaponClass;
                weapon.damage = damage;
                weapon.pellets = pellets;
                weapon.spread = spread;
                weapon.fireInterval = fireInterval;
                weapon.magazine = magazine;
                weapon.reloadTime = reload;
                weapon.bulletSpeed = speed;
                weapon.cameraLead = lead;
                weapon.viewSize = view;
                weapon.blastRadius = blast;
                AssetDatabase.CreateAsset(weapon, path);
            }
            // Real models win over the plain blocks.
            Mesh model = WeaponBuilder.Find(weaponClass);
            weapon.mesh = model != null ? model : mesh;
            EditorUtility.SetDirty(weapon);
            return weapon;
        }

        // ---------- HUD ----------

        static Hud BuildHud(PlayerControls controls)
        {
            var canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 1f;
            var hud = canvasObject.AddComponent<Hud>();

            RectTransform safe = Rect("Safe Area", canvasObject.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RectTransform touch = Rect("Touch Controls", safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            VirtualStick move = Stick("Move Stick", touch, 0f, 0.5f, new Vector2(230f, 210f), Vector2.zero);
            VirtualStick aim = Stick("Aim Stick", touch, 0.5f, 1f, new Vector2(-230f, 210f), Vector2.right);
            Set(controls, "moveStick", move);
            Set(controls, "aimStick", aim);
            Set(controls, "touchRoot", touch.gameObject);

            Vector2 topLeft = Vector2.up, topRight = Vector2.one, top = new Vector2(0.5f, 1f), bottom = new Vector2(0.5f, 0f);
            Text alive = Label("Alive", safe, topLeft, new Vector2(30f, -24f), new Vector2(360f, 50f), 36, TextAnchor.UpperLeft);
            Text kills = Label("Eliminations", safe, topLeft, new Vector2(30f, -72f), new Vector2(360f, 40f), 26, TextAnchor.UpperLeft);
            Text stormText = Label("Storm", safe, top, new Vector2(0f, -24f), new Vector2(700f, 50f), 34, TextAnchor.UpperCenter);
            Text feed = Label("Feed", safe, topRight, new Vector2(-30f, -24f), new Vector2(560f, 40f), 24, TextAnchor.UpperRight);

            RectTransform arrow = Rect("Zone Arrow", safe, top, top, new Vector2(0f, -120f), new Vector2(60f, 60f));
            Label("Glyph", arrow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f), 46, TextAnchor.MiddleCenter).text = "^";

            RectTransform bar = Rect("Health", safe, bottom, bottom, new Vector2(0f, 40f), new Vector2(420f, 30f));
            Panel(bar, new Color(0.1f, 0.13f, 0.18f, 0.85f));
            RectTransform fill = Rect("Fill", bar, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8f, -8f));
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(4f, 0f);
            Panel(fill, new Color(0.36f, 0.84f, 0.43f));
            Text weapon = Label("Weapon", safe, bottom, new Vector2(0f, 80f), new Vector2(420f, 80f), 28, TextAnchor.LowerCenter);

            Button swap = MakeButton("Swap", safe, bottom, new Vector2(0f, 185f), new Vector2(380f, 70f), "Take", out Text swapText);

            RectTransform start = Rect("Start Panel", safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Panel(start, new Color(0.05f, 0.1f, 0.2f, 0.6f)).raycastTarget = true;
            Label("Title", start, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1100f, 110f), 84, TextAnchor.MiddleCenter).text = "SNOW ROYALE";
            Label("Goal", start, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1100f, 50f), 32, TextAnchor.MiddleCenter).text =
                "Grab a gun, beat the storm, be the last one standing";
            Button startButton = MakeButton("Start", start, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(360f, 100f), "PLAY", out _);
            AddOnlineMenu(hud, start, startButton);

            RectTransform end = Rect("End Panel", safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Panel(end, new Color(0.05f, 0.1f, 0.2f, 0.7f)).raycastTarget = true;
            Text endTitle = Label("Title", end, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(1100f, 110f), 76, TextAnchor.MiddleCenter);
            Text endDetail = Label("Detail", end, new Vector2(0.5f, 0.5f), new Vector2(0f, 45f), new Vector2(1100f, 50f), 34, TextAnchor.MiddleCenter);
            Button again = MakeButton("Play Again", end, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(400f, 100f), "PLAY AGAIN", out _);

            Set(hud, "safeArea", safe);
            Set(hud, "aliveText", alive);
            Set(hud, "killsText", kills);
            Set(hud, "stormText", stormText);
            Set(hud, "weaponText", weapon);
            Set(hud, "feedText", feed);
            Set(hud, "healthFill", fill);
            Set(hud, "zoneArrow", arrow);
            Set(hud, "swapButton", swap);
            Set(hud, "swapText", swapText);
            Set(hud, "startPanel", start.gameObject);
            Set(hud, "startButton", startButton);
            Set(hud, "endPanel", end.gameObject);
            Set(hud, "endTitle", endTitle);
            Set(hud, "endDetail", endDetail);
            Set(hud, "againButton", again);

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            return hud;
        }

        static VirtualStick Stick(string name, Transform parent, float left, float right, Vector2 home, Vector2 corner)
        {
            RectTransform area = Rect(name, parent, new Vector2(left, 0f), new Vector2(right, 0.85f), Vector2.zero, Vector2.zero);
            Panel(area, Color.clear).raycastTarget = true;
            area.GetComponent<CanvasRenderer>().cullTransparentMesh = true;
            Sprite circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            RectTransform ring = Rect("Ring", area, corner, corner, home, new Vector2(240f, 240f));
            ring.pivot = new Vector2(0.5f, 0.5f);
            ring.anchoredPosition = home;
            Panel(ring, new Color(0.1f, 0.2f, 0.35f, 0.35f)).sprite = circle;
            RectTransform knob = Rect("Knob", ring, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));
            Panel(knob, new Color(1f, 1f, 1f, 0.75f)).sprite = circle;

            var stick = area.gameObject.AddComponent<VirtualStick>();
            Set(stick, "ring", ring);
            Set(stick, "knob", knob);
            return stick;
        }

        /// <summary>For a single-point anchor the pivot matches it, so positions read as insets from that edge.</summary>
        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            if (min == max) rect.pivot = min;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        static Image Panel(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor align)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, position, size);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = align;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.1f, 0.2f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        static Button MakeButton(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string label, out Text text)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, position, size);
            Image image = Panel(rect, new Color(1f, 0.54f, 0.19f));
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            text = Label("Label", rect, new Vector2(0.5f, 0.5f), Vector2.zero, size, Mathf.RoundToInt(size.y * 0.42f), TextAnchor.MiddleCenter);
            text.text = label;
            return button;
        }

        // ---------- Assets ----------

        static Texture2D PaletteTexture()
        {
            var texture = new Texture2D(LowPolyMesh.PaletteSize, 1, TextureFormat.RGBA32, false);
            texture.SetPixels32(Palette);
            return texture;
        }

        /// <summary>Soft repeating drifts, so movement reads against the white ground.</summary>
        static Texture2D SnowTexture()
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var low = new Color(0.8f, 0.87f, 0.96f);
            var high = new Color(0.95f, 0.98f, 1f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x * Mathf.PI * 2f / size, v = y * Mathf.PI * 2f / size;
                float n = 0.5f + 0.25f * Mathf.Sin(u + 1.7f * Mathf.Sin(v)) + 0.17f * Mathf.Sin(2f * v + 1.3f * Mathf.Sin(2f * u))
                    + 0.08f * Mathf.Sin(5f * u + 3f * v);
                texture.SetPixel(x, y, Color.Lerp(low, high, n));
            }
            return texture;
        }

        static Texture2D SaveTexture(string name, Texture2D texture, bool tiled)
        {
            string path = $"{Art}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = tiled;
            importer.filterMode = tiled ? FilterMode.Bilinear : FilterMode.Point;
            importer.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = tiled ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Mat(string name, string shaderName, Texture2D texture, Color color)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new System.InvalidOperationException($"Shader not found: {shaderName}");
            string path = $"{Art}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_SpecColor")) material.SetColor("_SpecColor", Color.black);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Transparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        static Mesh SaveMesh(string name, LowPolyMesh source)
        {
            var mesh = new Mesh();
            source.WriteTo(mesh);
            return SaveMesh(name, mesh);
        }

        /// <summary>Updates an existing asset in place so anything pointing at it keeps working.</summary>
        static Mesh SaveMesh(string name, Mesh mesh)
        {
            mesh.name = name;
            string path = $"{Art}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // ---------- Helpers ----------

        static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        static GameObject Visual(string name, Transform parent, Mesh mesh, params Material[] materials)
        {
            GameObject go = Child(name, parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        static void Set(Object target, string field, Object value)
        {
            if (value == null) throw new System.ArgumentNullException(field, $"{target.GetType().Name}.{field} would be left empty");
            Edit(target, field, p => p.objectReferenceValue = value);
        }

        static void Set(Object target, string field, float value) =>
            Edit(target, field, p => p.floatValue = value);

        static void SetArray(Object target, string field, params Object[] values) => Edit(target, field, p =>
        {
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        });

        static void Edit(Object target, string field, System.Action<SerializedProperty> change)
        {
            var so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(field);
            if (property == null) throw new System.ArgumentException($"{target.GetType().Name} has no field '{field}'");
            change(property);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
