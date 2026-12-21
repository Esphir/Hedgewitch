// Builds the cottage interior where the run starts, puts the moor lessons into MoorTest and leaves the musket off the belt, safe to rerun
using System.Collections.Generic;
using Hedgewitch.Combat;
using Hedgewitch.Moors;
using Hedgewitch.Rendering;
using Hedgewitch.Vacuum.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Hedgewitch.Run.EditorTools
{
    public static class TutorialSetup
    {
        public const string CottageScenePath = "Assets/Scenes/Cottage.unity";
        public const string MoorScenePath = "Assets/Scenes/MoorTest.unity";
        public const string RoomsScenePath = "Assets/Scenes/MoorRooms.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private const string WolfPath = "Assets/Prefabs/Enemies/Wolfman.prefab";
        private const string ClerkPath = "Assets/Prefabs/Enemies/Clerk.prefab";
        private const string MaterialFolder = "Assets/Prefabs/Cottage/Materials";

        // Inside a cottage at night, lit by the hearth
        private static readonly Color Ambient = new Color(0.2f, 0.17f, 0.15f);
        private static readonly Color VoidColour = new Color(0.02f, 0.02f, 0.03f);
        private static readonly Color FireColour = new Color(1f, 0.55f, 0.25f);

        // Room inside the walls, x across and z deep, with the camera looking in from the low south west walls
        private static readonly Vector2 Room = new Vector2(12f, 9f);
        private const float WallHeight = 3f;
        private const float LowWall = 0.7f;
        private const float Thick = 0.3f;
        private const float DoorZ = -1.5f;
        private const float DoorWidth = 1.8f;

        [MenuItem("Tools/Hedgewitch/Build Tutorial")]
        public static void BuildAll()
        {
            Hedgewitch.Rendering.EditorTools.HighlightSetup.EnsureAll();
            RemoveMusketFromBelt();
            BuildCottage();
            ApplyMoorTutorial();
            UpdateBuildSettings();
            Debug.Log("[Tutorial] Built the cottage, set up the moor lessons and put the cottage first in the build.");
        }

        // The musket is cut for now so the belt is the broom then the gloves, its code stays
        public static void RemoveMusketFromBelt()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                WeaponInventory inventory = root.GetComponent<WeaponInventory>();
                SerializedObject data = new SerializedObject(inventory);
                SerializedProperty weapons = data.FindProperty("weapons");
                for (int i = weapons.arraySize - 1; i >= 0; i--)
                {
                    if (weapons.GetArrayElementAtIndex(i).objectReferenceValue is MusketWeapon)
                    {
                        weapons.DeleteArrayElementAtIndex(i);
                    }
                }

                data.FindProperty("startingSlot").intValue = 0;
                data.ApplyModifiedPropertiesWithoutUndo();
                foreach (MusketWeapon musket in root.GetComponentsInChildren<MusketWeapon>(true))
                {
                    musket.gameObject.SetActive(false);
                }

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // A copy of the moor scene keeps the witch, camera, music and HUD, then the moor itself is swapped for the room
        public static void BuildCottage()
        {
            Scene source = EditorSceneManager.OpenScene(MoorScenePath, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(source, CottageScenePath, true);
            AssetDatabase.ImportAsset(CottageScenePath);
            Scene scene = EditorSceneManager.OpenScene(CottageScenePath, OpenSceneMode.Single);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                bool moorPiece = root.GetComponentInChildren<MoorGenerator>(true) != null
                    || root.GetComponentInChildren<MoorMistBorder>(true) != null
                    || root.GetComponentInChildren<WaveDirector>(true) != null
                    || root.GetComponentInChildren<MoorTutorial>(true) != null
                    || root.GetComponentInChildren<Hedgewitch.Combat.Testing.EnemySpawner>(true) != null
                    || root.name == "Spawn Points" || root.name == "Cottage Interior" || root.name == "Cottage Tutorial";
                if (moorPiece)
                {
                    Object.DestroyImmediate(root);
                }
            }

            SetLighting();
            Transform interior = new GameObject("Cottage Interior").transform;
            SceneManager.MoveGameObjectToScene(interior.gameObject, scene);
            Kit kit = new Kit();

            BuildShell(interior, kit);
            BuildHearth(interior, kit);
            BroomPickup broom = BuildBroom(interior, kit);
            BuildFurniture(interior, kit);
            PracticeSack sack = BuildSack(interior, kit);
            CottageDoor door = BuildDoor(interior, kit, out Light doorGlow);

            // Witch starts in the middle of the room facing the hearth
            Vector3 start = new Vector3(-0.5f, 1.05f, -2.6f);
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                player.transform.SetPositionAndRotation(start, Quaternion.identity);
            }

            GameObject marker = GameObject.Find("Player Start");
            if (marker != null)
            {
                marker.transform.SetPositionAndRotation(start, Quaternion.identity);
            }

            IsometricCameraRig rig = Object.FindAnyObjectByType<IsometricCameraRig>();
            if (rig != null)
            {
                SerializedObject view = new SerializedObject(rig);
                view.FindProperty("orthographicSizeAtBaseDistance").floatValue = 5.5f;
                view.ApplyModifiedPropertiesWithoutUndo();
                rig.transform.position = start;
                Camera camera = rig.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = VoidColour;
            }

            // The cottage has its own track for Lauren to fill in
            global::AudioStudio.EditorTools.AudioStudioSetup.EnsureMusicLibrary();
            foreach (global::AudioStudio.MusicCue cue in Object.FindObjectsByType<global::AudioStudio.MusicCue>(FindObjectsInactive.Include))
            {
                SerializedObject music = new SerializedObject(cue);
                music.FindProperty("music").intValue = (int)global::AudioStudio.MusicState.Home;
                music.ApplyModifiedPropertiesWithoutUndo();
                cue.gameObject.name = "Music Cue (Home)";
            }

            CottageTutorial tutorial = new GameObject("Cottage Tutorial").AddComponent<CottageTutorial>();
            SceneManager.MoveGameObjectToScene(tutorial.gameObject, scene);
            SerializedObject lessons = new SerializedObject(tutorial);
            lessons.FindProperty("broom").objectReferenceValue = broom;
            lessons.FindProperty("sack").objectReferenceValue = sack;
            lessons.FindProperty("door").objectReferenceValue = door;
            lessons.FindProperty("doorGlow").objectReferenceValue = doorGlow;
            lessons.FindProperty("moorScene").stringValue = System.IO.Path.GetFileNameWithoutExtension(MoorScenePath);
            lessons.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // Dark outside with only the hearth, a candle and the moon at the window and door
        private static void SetLighting()
        {
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            foreach (Light light in Object.FindObjectsByType<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    light.intensity = 0.12f;
                }
            }
        }

        private static void BuildShell(Transform parent, Kit kit)
        {
            Transform shell = Group(parent, "Shell");
            float halfX = Room.x * 0.5f + Thick * 0.5f;
            float halfZ = Room.y * 0.5f + Thick * 0.5f;
            float outerX = Room.x + Thick * 2f;
            float outerZ = Room.y + Thick * 2f;

            Solid(Box("Floor", shell, new Vector3(0f, -0.15f, 0f), new Vector3(outerX, 0.3f, outerZ), kit.Floor));
            Box("Rug", shell, new Vector3(0.3f, 0.01f, -1f), new Vector3(3.6f, 0.02f, 2.4f), kit.Rug);

            // Tall walls at the back, low ones at the front so the camera sees in
            Solid(Box("Wall North", shell, new Vector3(0f, WallHeight * 0.5f, halfZ), new Vector3(outerX, WallHeight, Thick), kit.Plaster));
            Solid(Box("Wall West", shell, new Vector3(-halfX, LowWall * 0.5f, 0f), new Vector3(Thick, LowWall, outerZ), kit.Timber));
            Solid(Box("Wall South", shell, new Vector3(0f, LowWall * 0.5f, -halfZ), new Vector3(outerX, LowWall, Thick), kit.Timber));

            float doorLow = DoorZ - DoorWidth * 0.5f;
            float doorHigh = DoorZ + DoorWidth * 0.5f;
            float southEnd = -outerZ * 0.5f;
            float northEnd = outerZ * 0.5f;
            Solid(Box("Wall East South", shell, new Vector3(halfX, WallHeight * 0.5f, (southEnd + doorLow) * 0.5f), new Vector3(Thick, WallHeight, doorLow - southEnd), kit.Plaster));
            Solid(Box("Wall East North", shell, new Vector3(halfX, WallHeight * 0.5f, (doorHigh + northEnd) * 0.5f), new Vector3(Thick, WallHeight, northEnd - doorHigh), kit.Plaster));
            Box("Lintel", shell, new Vector3(halfX, WallHeight - 0.4f, DoorZ), new Vector3(Thick + 0.04f, 0.8f, DoorWidth), kit.Timber);

            // Beams along the back walls and a moonlit window
            Box("Beam North", shell, new Vector3(0f, WallHeight - 0.1f, halfZ - 0.2f), new Vector3(Room.x, 0.2f, 0.2f), kit.Timber);
            Box("Beam East", shell, new Vector3(halfX - 0.2f, WallHeight - 0.1f, 0f), new Vector3(0.2f, 0.2f, Room.y), kit.Timber);
            Box("Window", shell, new Vector3(2.6f, 1.8f, halfZ - Thick * 0.5f - 0.01f), new Vector3(1.2f, 0.9f, 0.02f), kit.Moonlit);
        }

        private static void BuildHearth(Transform parent, Kit kit)
        {
            Transform hearth = Group(parent, "Hearth");
            float back = Room.y * 0.5f;
            Solid(Box("Chimney Breast", hearth, new Vector3(-2.5f, 0.9f, back - 0.4f), new Vector3(2.6f, 1.8f, 0.8f), kit.Stone));
            Box("Chimney", hearth, new Vector3(-2.5f, 2.4f, back - 0.25f), new Vector3(1.6f, 1.2f, 0.5f), kit.Stone);
            Box("Firebox", hearth, new Vector3(-2.5f, 0.5f, back - 0.81f), new Vector3(1.4f, 0.9f, 0.04f), kit.Soot);
            Box("Flame", hearth, new Vector3(-2.5f, 0.32f, back - 0.86f), new Vector3(0.7f, 0.35f, 0.08f), kit.Fire);
            Light fire = PointLight("Fire Light", hearth, new Vector3(-2.5f, 0.9f, back - 1.5f), FireColour, 4f, 10f);
            fire.shadows = LightShadows.Soft;

            Transform cauldron = Group(hearth, "Cauldron");
            cauldron.localPosition = new Vector3(-4.5f, 0f, back - 0.9f);
            Solid(Cylinder("Pot", cauldron, new Vector3(0f, 0.4f, 0f), 0.5f, 0.8f, kit.Iron));
            Cylinder("Brew", cauldron, new Vector3(0f, 0.81f, 0f), 0.42f, 0.02f, kit.Brew);
        }

        private static BroomPickup BuildBroom(Transform parent, Kit kit)
        {
            // Bristles on the floor and the handle tip resting on the back wall
            Transform spot = Group(parent, "Broom Pickup");
            spot.localPosition = new Vector3(-0.6f, 0f, Room.y * 0.5f - 0.45f);
            Transform model = Group(spot, "Broom");
            model.localRotation = Quaternion.Euler(14f, 0f, 0f);
            Cylinder("Handle", model, new Vector3(0f, 1.05f, 0f), 0.04f, 1.5f, kit.BroomHandle, true);
            Box("Bristles", model, new Vector3(0f, 0.22f, 0f), new Vector3(0.32f, 0.45f, 0.14f), kit.BroomStraw);


            // Pulsing edge outline from the highlight renderer feature
            model.gameObject.AddComponent<HighlightOutline>();

            BoxCollider reach = spot.gameObject.AddComponent<BoxCollider>();
            reach.isTrigger = true;
            reach.center = new Vector3(0f, 1f, -0.3f);
            reach.size = new Vector3(1.4f, 2f, 1.4f);
            Light glow = PointLight("Glow", spot, new Vector3(0f, 1.1f, -0.5f), new Color(1f, 0.85f, 0.45f), 1.8f, 3f);

            BroomPickup pickup = spot.gameObject.AddComponent<BroomPickup>();
            SerializedObject data = new SerializedObject(pickup);
            data.FindProperty("model").objectReferenceValue = model.gameObject;
            data.FindProperty("glow").objectReferenceValue = glow;

            data.ApplyModifiedPropertiesWithoutUndo();
            return pickup;
        }

        private static void BuildFurniture(Transform parent, Kit kit)
        {
            Transform furniture = Group(parent, "Furniture");

            Transform table = Group(furniture, "Table");
            table.localPosition = new Vector3(2.6f, 0f, 1.2f);
            Solid(Box("Top", table, new Vector3(0f, 0.78f, 0f), new Vector3(2.2f, 0.08f, 1.1f), kit.Timber));
            foreach (Vector2 leg in new[] { new Vector2(-0.95f, -0.45f), new Vector2(0.95f, -0.45f), new Vector2(-0.95f, 0.45f), new Vector2(0.95f, 0.45f) })
            {
                Box("Leg", table, new Vector3(leg.x, 0.37f, leg.y), new Vector3(0.1f, 0.74f, 0.1f), kit.Timber);
            }

            Cylinder("Candle", table, new Vector3(0.3f, 0.9f, 0.1f), 0.05f, 0.18f, kit.Wax);
            PointLight("Candle Light", table, new Vector3(0.3f, 1.15f, 0.1f), new Color(1f, 0.75f, 0.45f), 1.2f, 4f);
            Solid(Cylinder("Stool A", furniture, new Vector3(2.6f, 0.25f, 0.2f), 0.25f, 0.5f, kit.Timber));
            Solid(Cylinder("Stool B", furniture, new Vector3(1.1f, 0.25f, 1.2f), 0.25f, 0.5f, kit.Timber));

            Transform bed = Group(furniture, "Bed");
            bed.localPosition = new Vector3(4.9f, 0f, 3f);
            Solid(Box("Frame", bed, new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.5f, 2.6f), kit.Timber));
            Box("Blanket", bed, new Vector3(0f, 0.55f, -0.3f), new Vector3(1.5f, 0.1f, 1.9f), kit.Blanket);
            Box("Pillow", bed, new Vector3(0f, 0.58f, 0.95f), new Vector3(1.1f, 0.15f, 0.5f), kit.Linen);

            Transform shelf = Group(furniture, "Shelf");
            shelf.localPosition = new Vector3(Room.x * 0.5f - 0.15f, 1.7f, 0.6f);
            Box("Board", shelf, Vector3.zero, new Vector3(0.3f, 0.06f, 1.8f), kit.Timber);
            Material[] jars = { kit.Brew, kit.Straw, kit.Rug, kit.Moonlit };
            for (int i = 0; i < jars.Length; i++)
            {
                Cylinder("Jar", shelf, new Vector3(0f, 0.15f, -0.6f + i * 0.4f), 0.09f, 0.24f, jars[i]);
            }
        }

        // A sack hung from a frame by the south west wall to practise the broom on
        private static PracticeSack BuildSack(Transform parent, Kit kit)
        {
            Transform frame = Group(parent, "Practice Sack");
            frame.localPosition = new Vector3(-3.2f, 0f, -1.6f);
            Solid(Box("Post Left", frame, new Vector3(-0.95f, 1.1f, 0f), new Vector3(0.12f, 2.2f, 0.12f), kit.Timber));
            Solid(Box("Post Right", frame, new Vector3(0.95f, 1.1f, 0f), new Vector3(0.12f, 2.2f, 0.12f), kit.Timber));
            Box("Crossbar", frame, new Vector3(0f, 2.2f, 0f), new Vector3(2.02f, 0.12f, 0.12f), kit.Timber);

            Transform pivot = Group(frame, "Swing");
            pivot.localPosition = new Vector3(0f, 2.14f, 0f);
            Cylinder("Rope", pivot, new Vector3(0f, -0.3f, 0f), 0.02f, 0.6f, kit.Straw);
            ProBuilderMesh body = Cylinder("Sack", pivot, new Vector3(0f, -1.05f, 0f), 0.35f, 1f, kit.Sacking);
            CapsuleCollider shape = body.gameObject.AddComponent<CapsuleCollider>();
            shape.radius = 0.4f;
            shape.height = 1.1f;
            body.gameObject.AddComponent<Health>();
            body.gameObject.AddComponent<HitReaction>();
            PracticeSack sack = body.gameObject.AddComponent<PracticeSack>();
            SerializedObject data = new SerializedObject(sack);
            data.FindProperty("swing").objectReferenceValue = pivot;
            data.ApplyModifiedPropertiesWithoutUndo();
            return sack;
        }

        private static CottageDoor BuildDoor(Transform parent, Kit kit, out Light glow)
        {
            Transform way = Group(parent, "Door");
            float wall = Room.x * 0.5f + Thick * 0.5f;
            way.localPosition = new Vector3(wall, 0f, DoorZ);
            Solid(Box("Step", way, new Vector3(0.9f, -0.15f, 0f), new Vector3(1.6f, 0.3f, DoorWidth + 0.4f), kit.Stone));
            Box("Open Door", way, new Vector3(0.55f, 1.1f, DoorWidth * 0.5f + 0.05f), new Vector3(0.9f, 2.2f, 0.08f), kit.Timber);

            GameObject trigger = new GameObject("Way Out");
            trigger.transform.SetParent(way, false);
            trigger.transform.localPosition = new Vector3(0.6f, 1f, 0f);
            BoxCollider area = trigger.AddComponent<BoxCollider>();
            area.size = new Vector3(0.8f, 2f, DoorWidth);
            area.isTrigger = true;
            CottageDoor door = trigger.AddComponent<CottageDoor>();
            glow = PointLight("Moonlight", way, new Vector3(1.2f, 1.8f, 0f), new Color(0.6f, 0.72f, 1f), 3f, 6f);

            // Blocks the far side of the step so she cannot walk off into the dark
            Solid(Box("Night", way, new Vector3(1.85f, 1f, 0f), new Vector3(0.3f, 2f, DoorWidth + 0.4f), kit.Void));
            return door;
        }

        public static void ApplyMoorTutorial()
        {
            Scene scene = EditorSceneManager.OpenScene(MoorScenePath, OpenSceneMode.Single);
            MoorTutorial tutorial = Object.FindAnyObjectByType<MoorTutorial>(FindObjectsInactive.Include);
            if (tutorial == null)
            {
                tutorial = new GameObject("Moor Tutorial").AddComponent<MoorTutorial>();
                SceneManager.MoveGameObjectToScene(tutorial.gameObject, scene);
            }

            SerializedObject data = new SerializedObject(tutorial);
            data.FindProperty("wolfPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(WolfPath);
            data.FindProperty("clerkPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ClerkPath);
            data.FindProperty("roomsScene").stringValue = System.IO.Path.GetFileNameWithoutExtension(RoomsScenePath);
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // Cottage first so a build starts there, then the moor and the rooms
        public static void UpdateBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(CottageScenePath, true),
                new EditorBuildSettingsScene(MoorScenePath, true),
                new EditorBuildSettingsScene(RoomsScenePath, true)
            };

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != CottageScenePath && existing.path != MoorScenePath && existing.path != RoomsScenePath)
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private class Kit
        {
            public readonly Material Floor = Mat("CottageFloor", new Color(0.36f, 0.25f, 0.16f));
            public readonly Material Plaster = Mat("CottagePlaster", new Color(0.62f, 0.56f, 0.46f));
            public readonly Material Timber = Mat("CottageTimber", new Color(0.26f, 0.17f, 0.1f));
            public readonly Material Stone = Mat("CottageStone", new Color(0.42f, 0.41f, 0.4f));
            public readonly Material Soot = Mat("CottageSoot", new Color(0.04f, 0.03f, 0.03f));
            public readonly Material Fire = Mat("CottageFire", new Color(1f, 0.5f, 0.15f), new Color(1.6f, 0.6f, 0.1f));
            public readonly Material Iron = Mat("CottageIron", new Color(0.09f, 0.09f, 0.1f));
            public readonly Material Brew = Mat("CottageBrew", new Color(0.3f, 0.75f, 0.35f), new Color(0.15f, 0.5f, 0.2f));
            public readonly Material Straw = Mat("CottageStraw", new Color(0.78f, 0.64f, 0.32f));
            public readonly Material Sacking = Mat("CottageSacking", new Color(0.6f, 0.5f, 0.33f));
            public readonly Material Rug = Mat("CottageRug", new Color(0.48f, 0.15f, 0.12f));
            public readonly Material Blanket = Mat("CottageBlanket", new Color(0.18f, 0.32f, 0.24f));
            public readonly Material Linen = Mat("CottageLinen", new Color(0.85f, 0.82f, 0.74f));
            public readonly Material Wax = Mat("CottageWax", new Color(0.95f, 0.9f, 0.75f), new Color(0.6f, 0.45f, 0.2f));
            public readonly Material Moonlit = Mat("CottageMoonlit", new Color(0.55f, 0.65f, 0.9f), new Color(0.35f, 0.45f, 0.8f));
            public readonly Material Void = Mat("CottageVoid", VoidColour);
            public readonly Material BroomHandle = Mat("CottageBroomHandle", new Color(0.32f, 0.2f, 0.1f));
            public readonly Material BroomStraw = Mat("CottageBroomStraw", new Color(0.5f, 0.38f, 0.2f));
        }

        private static Material Mat(string matName, Color colour, Color? glow = null)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Cottage"))
                {
                    AssetDatabase.CreateFolder("Assets/Prefabs", "Cottage");
                }

                AssetDatabase.CreateFolder("Assets/Prefabs/Cottage", "Materials");
            }

            string path = $"{MaterialFolder}/{matName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", 0.15f);
            if (glow.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", glow.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Light PointLight(string lightName, Transform parent, Vector3 spot, Color colour, float intensity, float range)
        {
            GameObject host = new GameObject(lightName);
            host.transform.SetParent(parent, false);
            host.transform.localPosition = spot;
            Light light = host.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        private static Transform Group(Transform parent, string groupName)
        {
            Transform group = new GameObject(groupName).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static ProBuilderMesh Box(string boxName, Transform parent, Vector3 spot, Vector3 size, Material material)
        {
            ProBuilderMesh box = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            return Finish(box, boxName, parent, spot, material);
        }

        // Smooth sides keep round things from showing a line at every facet in the highlight outline
        private static ProBuilderMesh Cylinder(string cylinderName, Transform parent, Vector3 spot, float radius, float height, Material material, bool smooth = false)
        {
            ProBuilderMesh cylinder = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 12, radius, height, 0, smooth ? 1 : -1);
            return Finish(cylinder, cylinderName, parent, spot, material);
        }

        private static ProBuilderMesh Finish(ProBuilderMesh shape, string shapeName, Transform parent, Vector3 spot, Material material)
        {
            shape.gameObject.name = shapeName;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = spot;
            shape.SetMaterial(shape.faces, material);
            shape.ToMesh();
            shape.Refresh();
            return shape;
        }

        // Walls, floor and furniture the witch bumps into
        private static ProBuilderMesh Solid(ProBuilderMesh shape)
        {
            shape.gameObject.AddComponent<BoxCollider>();
            return shape;
        }
    }
}
