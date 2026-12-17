// Builds the Bruiser, Wolfman, Clerk and Basic Enemy prefabs the test arena spawns
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Hedgewitch.Audio;
using Hedgewitch.Combat.Testing;
using Hedgewitch.Audio.EditorTools;
using Hedgewitch.Audio.Hooks;
using Hedgewitch.Vacuum.Enemies;
using AudioStudio;
using AudioStudio.EditorTools;

namespace Hedgewitch.Combat.EditorTools
{
    public static partial class TestArenaSetup
    {
        public const string EnemyPrefabFolder = "Assets/Prefabs/Enemies";
        public const string BruiserPrefabPath = EnemyPrefabFolder + "/Bruiser.prefab";
        public const string BasicEnemyPrefabPath = EnemyPrefabFolder + "/BasicEnemy.prefab";
        public const string WolfmanPrefabPath = EnemyPrefabFolder + "/Wolfman.prefab";
        public const string ClerkPrefabPath = EnemyPrefabFolder + "/Clerk.prefab";
        private const string MaterialFolder = "Assets/Demo/Materials";
        private const string DemoScenePath = "Assets/Scenes/VacuumDemo.unity";

        private const float BruiserHeight = 2.2f;
        private const float BruiserRadius = 0.6f;

        // Seconds the bruiser shrugs off staggers after one wears off so he cannot be stun locked
        public const float BruiserStaggerImmunity = 1.5f;
        private const float WolfmanHeight = 1.1f;
        private const float WolfmanRadius = 0.32f;
        private const float ClerkHeight = 1.9f;
        private const float ClerkRadius = 0.4f;

        public static void EnsureEnemyPrefabs()
        {
            HedgewitchAudioSetup.SetUpAll();
            EnsureBruiserPrefab();
            EnsureBasicEnemyPrefab();
            EnsureWolfmanPrefab();
            EnsureClerkPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[TestArena] Enemy prefabs are built.");
        }

        public static GameObject EnsureBruiserPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(BruiserPrefabPath);
            if (existing != null)
            {
                return existing;
            }

            AudioStudioSetup.EnsureFolder(EnemyPrefabFolder);
            GameObject root = new GameObject("Bruiser");
            try
            {
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.mass = 3f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.Continuous;
                body.constraints = RigidbodyConstraints.FreezeRotation;

                CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
                capsule.height = BruiserHeight;
                capsule.radius = BruiserRadius;

                NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
                agent.radius = BruiserRadius;
                agent.height = BruiserHeight;
                agent.baseOffset = BruiserHeight * 0.5f;
                agent.acceleration = 40f;
                agent.stoppingDistance = 1.2f;

                // Body and a dark brow block so its facing reads from the isometric camera
                Material bodyMaterial = EnsureLitMaterial("BruiserBody", new Color(0.55f, 0.18f, 0.16f), 0.2f);
                Material browMaterial = EnsureLitMaterial("BruiserBrow", new Color(0.15f, 0.1f, 0.1f), 0.1f);
                GameObject model = Part(PrimitiveType.Capsule, "Model", root.transform, Vector3.zero,
                    new Vector3(BruiserRadius * 2f, BruiserHeight * 0.5f, BruiserRadius * 2f), bodyMaterial);
                Part(PrimitiveType.Cube, "Brow", model.transform, new Vector3(0f, 0.45f, 0.42f), new Vector3(0.8f, 0.15f, 0.25f), browMaterial);
                Part(PrimitiveType.Cube, "Fist Left", model.transform, new Vector3(-0.55f, -0.05f, 0.25f), new Vector3(0.35f, 0.3f, 0.35f), browMaterial);
                Part(PrimitiveType.Cube, "Fist Right", model.transform, new Vector3(0.55f, -0.05f, 0.25f), new Vector3(0.35f, 0.3f, 0.35f), browMaterial);

                Health health = root.AddComponent<Health>();
                SerializedObject healthData = new SerializedObject(health);
                healthData.FindProperty("maxHealth").floatValue = 120f;
                healthData.FindProperty("defeatOutcome").enumValueIndex = (int)Health.DefeatOutcome.Destroy;
                healthData.FindProperty("defeatDelay").floatValue = 0.35f;
                healthData.ApplyModifiedPropertiesWithoutUndo();

                BruiserAgent brain = root.AddComponent<BruiserAgent>();
                SerializedObject brainData = new SerializedObject(brain);
                brainData.FindProperty("model").objectReferenceValue = model.transform;
                brainData.ApplyModifiedPropertiesWithoutUndo();

                HitReaction reaction = root.AddComponent<HitReaction>();
                SerializedObject reactionData = new SerializedObject(reaction);
                reactionData.FindProperty("body").objectReferenceValue = body;
                reactionData.FindProperty("knockbackResistance").floatValue = 0.5f;
                reactionData.FindProperty("staggerImmunity").floatValue = BruiserStaggerImmunity;
                SerializedProperty paused = reactionData.FindProperty("disableWhileStaggered");
                paused.arraySize = 1;
                paused.GetArrayElementAtIndex(0).objectReferenceValue = brain;
                reactionData.ApplyModifiedPropertiesWithoutUndo();

                EnemyAudio audio = root.AddComponent<EnemyAudio>();
                SerializedObject audioData = new SerializedObject(audio);
                audioData.FindProperty("profile").objectReferenceValue = AudioStudioSetup.LoadLibrary<EnemySfxProfile>("EnemySfx_Bruiser");
                audioData.FindProperty("strideLength").floatValue = 1.5f;
                audioData.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, BruiserPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Small fast pack hunter that deals far less than the bruiser but comes in numbers
        public static GameObject EnsureWolfmanPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(WolfmanPrefabPath);
            if (existing != null)
            {
                return existing;
            }

            AudioStudioSetup.EnsureFolder(EnemyPrefabFolder);
            GameObject root = GroundEnemyBody("Wolfman", WolfmanHeight, WolfmanRadius, 0.8f, out Rigidbody body);
            try
            {
                // Hunched furry body with a snout and ears so its facing reads from above
                Material fur = EnsureLitMaterial("WolfmanFur", new Color(0.42f, 0.32f, 0.24f), 0.15f);
                Material dark = EnsureLitMaterial("WolfmanDark", new Color(0.16f, 0.12f, 0.1f), 0.1f);
                GameObject model = Part(PrimitiveType.Capsule, "Model", root.transform, new Vector3(0f, -0.05f, 0f),
                    new Vector3(WolfmanRadius * 2f, WolfmanHeight * 0.48f, WolfmanRadius * 2.4f), fur);
                Part(PrimitiveType.Cube, "Snout", model.transform, new Vector3(0f, 0.45f, 0.55f), new Vector3(0.45f, 0.22f, 0.5f), dark);
                Part(PrimitiveType.Cube, "Ear Left", model.transform, new Vector3(-0.28f, 0.95f, 0.15f), new Vector3(0.15f, 0.3f, 0.12f), dark);
                Part(PrimitiveType.Cube, "Ear Right", model.transform, new Vector3(0.28f, 0.95f, 0.15f), new Vector3(0.15f, 0.3f, 0.12f), dark);

                WolfmanAgent brain = root.AddComponent<WolfmanAgent>();
                SerializedObject brainData = new SerializedObject(brain);
                brainData.FindProperty("model").objectReferenceValue = model.transform;
                brainData.FindProperty("aggroRange").floatValue = 13f;
                brainData.FindProperty("runSpeed").floatValue = 7.2f;
                brainData.FindProperty("wanderSpeed").floatValue = 2.2f;
                brainData.FindProperty("acceleration").floatValue = 35f;
                brainData.FindProperty("turnSpeed").floatValue = 720f;
                brainData.FindProperty("wanderRadius").floatValue = 4f;
                brainData.FindProperty("windUpSquash").vector3Value = new Vector3(1.1f, 0.75f, 1.25f);
                brainData.ApplyModifiedPropertiesWithoutUndo();

                FinishGroundEnemy(root, body, brain, 30f, 0f, "EnemySfx_Wolfman", 0.7f);
                return PrefabUtility.SaveAsPrefabAsset(root, WolfmanPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Ranged enemy that keeps its distance and spits acid
        public static GameObject EnsureClerkPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(ClerkPrefabPath);
            if (existing != null)
            {
                return existing;
            }

            AudioStudioSetup.EnsureFolder(EnemyPrefabFolder);
            GameObject root = GroundEnemyBody("Clerk", ClerkHeight, ClerkRadius, 1.5f, out Rigidbody body);
            try
            {
                // Tall pale body with a green eyeshade and a glowing acid sac at the throat
                Material skin = EnsureLitMaterial("ClerkBody", new Color(0.62f, 0.66f, 0.55f), 0.25f);
                Material shade = EnsureLitMaterial("ClerkVisor", new Color(0.12f, 0.35f, 0.18f), 0.4f);
                Material acid = EnsureGlowMaterial("Acid", new Color(0.55f, 1f, 0.15f), 1.6f);
                Material pool = EnsureGlowMaterial("AcidPuddle", new Color(0.35f, 0.8f, 0.1f), 0.8f);
                GameObject model = Part(PrimitiveType.Capsule, "Model", root.transform, Vector3.zero,
                    new Vector3(ClerkRadius * 2f, ClerkHeight * 0.5f, ClerkRadius * 2f), skin);
                Part(PrimitiveType.Cube, "Eyeshade", model.transform, new Vector3(0f, 0.62f, 0.45f), new Vector3(0.9f, 0.08f, 0.5f), shade);
                Part(PrimitiveType.Sphere, "Acid Sac", model.transform, new Vector3(0f, 0.3f, 0.42f), new Vector3(0.45f, 0.3f, 0.3f), acid);
                Transform mouth = new GameObject("Mouth").transform;
                mouth.SetParent(root.transform, false);
                mouth.localPosition = new Vector3(0f, 0.55f, ClerkRadius + 0.15f);

                ClerkAgent brain = root.AddComponent<ClerkAgent>();
                SerializedObject brainData = new SerializedObject(brain);
                brainData.FindProperty("model").objectReferenceValue = model.transform;
                brainData.FindProperty("mouth").objectReferenceValue = mouth;
                brainData.FindProperty("globMaterial").objectReferenceValue = acid;
                brainData.FindProperty("puddleMaterial").objectReferenceValue = pool;
                brainData.FindProperty("aggroRange").floatValue = 16f;
                brainData.FindProperty("loseInterestRange").floatValue = 26f;
                brainData.FindProperty("runSpeed").floatValue = 3.8f;
                brainData.FindProperty("wanderSpeed").floatValue = 1.4f;
                brainData.FindProperty("windUpSquash").vector3Value = new Vector3(0.85f, 1.2f, 0.85f);
                brainData.ApplyModifiedPropertiesWithoutUndo();

                FinishGroundEnemy(root, body, brain, 50f, 0.2f, "EnemySfx_Clerk", 1f);
                return PrefabUtility.SaveAsPrefabAsset(root, ClerkPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Physics body capsule and navmesh agent every ground enemy starts from
        private static GameObject GroundEnemyBody(string enemyName, float height, float radius, float mass, out Rigidbody body)
        {
            GameObject root = new GameObject(enemyName);
            body = root.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            body.constraints = RigidbodyConstraints.FreezeRotation;

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = height;
            capsule.radius = radius;

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = height;
            agent.baseOffset = height * 0.5f;
            agent.acceleration = 40f;
            agent.stoppingDistance = radius;
            return root;
        }

        // Health hit reaction and sounds shared by the new enemy types
        private static void FinishGroundEnemy(GameObject root, Rigidbody body, GroundEnemyAgent brain, float maxHealth, float knockbackResistance, string soundProfile, float stride)
        {
            Health health = root.AddComponent<Health>();
            SerializedObject healthData = new SerializedObject(health);
            healthData.FindProperty("maxHealth").floatValue = maxHealth;
            healthData.FindProperty("defeatOutcome").enumValueIndex = (int)Health.DefeatOutcome.Destroy;
            healthData.FindProperty("defeatDelay").floatValue = 0.3f;
            healthData.ApplyModifiedPropertiesWithoutUndo();

            HitReaction reaction = root.AddComponent<HitReaction>();
            SerializedObject reactionData = new SerializedObject(reaction);
            reactionData.FindProperty("body").objectReferenceValue = body;
            reactionData.FindProperty("knockbackResistance").floatValue = knockbackResistance;
            SerializedProperty paused = reactionData.FindProperty("disableWhileStaggered");
            paused.arraySize = 1;
            paused.GetArrayElementAtIndex(0).objectReferenceValue = brain;
            reactionData.ApplyModifiedPropertiesWithoutUndo();

            EnemyAudio audio = root.AddComponent<EnemyAudio>();
            SerializedObject audioData = new SerializedObject(audio);
            audioData.FindProperty("profile").objectReferenceValue = AudioStudioSetup.LoadLibrary<EnemySfxProfile>(soundProfile);
            audioData.FindProperty("strideLength").floatValue = stride;
            audioData.ApplyModifiedPropertiesWithoutUndo();
        }

        // Copies the demo scene's enemy into a prefab without touching the demo scene
        public static GameObject EnsureBasicEnemyPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(BasicEnemyPrefabPath);
            if (existing != null)
            {
                return existing;
            }

            AudioStudioSetup.EnsureFolder(EnemyPrefabFolder);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            try
            {
                BasicEnemyAgent source = Object.FindObjectsByType<BasicEnemyAgent>(FindObjectsInactive.Include)[0];
                GameObject copy = Object.Instantiate(source.gameObject);
                copy.name = "BasicEnemy";
                copy.transform.position = Vector3.zero;

                Health health = copy.GetComponent<Health>();
                if (health != null)
                {
                    SerializedObject data = new SerializedObject(health);
                    data.FindProperty("defeatOutcome").enumValueIndex = (int)Health.DefeatOutcome.Destroy;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(copy, BasicEnemyPrefabPath);
                Object.DestroyImmediate(copy);
                return prefab;
            }
            finally
            {
                if (setup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                }
            }
        }

        // Every enemy type the spawners offer with its hotkey and how many come at once
        private static readonly (string name, string path, Key hotkey, int group)[] SpawnerEnemies =
        {
            ("Bruiser", BruiserPrefabPath, Key.B, 1),
            ("Basic Enemy", BasicEnemyPrefabPath, Key.N, 1),
            ("Wolfman Pack", WolfmanPrefabPath, Key.V, 5),
            ("Clerk", ClerkPrefabPath, Key.C, 1)
        };

        private static readonly string[] SpawnerScenes = { "Assets/Scenes/AIHazardTest.unity", "Assets/Scenes/MoorTest.unity" };

        // Adds any enemy type the spawner is missing and leaves existing options as they are
        public static void EnsureSpawnerOptions(EnemySpawner spawner)
        {
            SerializedObject data = new SerializedObject(spawner);
            SerializedProperty options = data.FindProperty("options");
            foreach ((string name, string path, Key hotkey, int group) in SpawnerEnemies)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                bool present = false;
                for (int i = 0; i < options.arraySize && !present; i++)
                {
                    present = options.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue == prefab;
                }

                if (present || prefab == null)
                {
                    continue;
                }

                options.arraySize++;
                SerializedProperty option = options.GetArrayElementAtIndex(options.arraySize - 1);
                option.FindPropertyRelative("name").stringValue = name;
                option.FindPropertyRelative("prefab").objectReferenceValue = prefab;
                option.FindPropertyRelative("hotkey").intValue = (int)hotkey;
                option.FindPropertyRelative("groupSize").intValue = group;
                option.FindPropertyRelative("groupSpread").floatValue = 2.5f;
            }

            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // Batch entry that builds the new enemies and adds them to the test scenes' spawners
        public static void AddNewEnemiesToTestScenes()
        {
            EnsureEnemyPrefabs();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in SpawnerScenes)
                {
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                    {
                        continue;
                    }

                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    foreach (EnemySpawner spawner in Object.FindObjectsByType<EnemySpawner>(FindObjectsInactive.Include))
                    {
                        EnsureSpawnerOptions(spawner);
                    }

                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (setup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                }
            }

            Debug.Log("[TestArena] Wolfman and Clerk added to the test scene spawners.");
        }

        private static GameObject Part(PrimitiveType type, string partName, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        private static Material EnsureLitMaterial(string materialName, Color color, float smoothness)
        {
            string path = $"{MaterialFolder}/{materialName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = materialName };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Lit material that also glows so acid stands out in shade
        private static Material EnsureGlowMaterial(string materialName, Color color, float glow)
        {
            string path = $"{MaterialFolder}/{materialName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            material = EnsureLitMaterial(materialName, color, 0.7f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * glow);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
