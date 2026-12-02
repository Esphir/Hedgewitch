// Builds the MoorTest scene where the generator lays out a fresh moor each time play starts
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Hedgewitch.Audio;
using Hedgewitch.Audio.EditorTools;
using Hedgewitch.Combat;
using Hedgewitch.Combat.Demo;
using Hedgewitch.Combat.EditorTools;
using Hedgewitch.Combat.Testing;
using Hedgewitch.Vacuum.Demo;
using AudioStudio;
using AudioStudio.EditorTools;

namespace Hedgewitch.Moors.EditorTools
{
    public static class MoorSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MoorTest.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private const string DemoScenePath = "Assets/Scenes/VacuumDemo.unity";
        private const int ScatterPointCount = 8;
        private static readonly Color FogColour = new Color(0.7f, 0.74f, 0.73f);

        [MenuItem("Tools/Hedgewitch/Moors/Build Moor Test Scene", false, 72)]
        public static void BuildScene()
        {
            ChunkDatabase database = MoorChunkBuilder.Build(false);
            MountainProfile mountains = AssetDatabase.LoadAssetAtPath<MountainProfile>(MoorChunkBuilder.MountainProfilePath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath).GetComponent<Health>() == null)
            {
                TestArenaSetup.EnsurePlayerCanTakeDamage();
            }

            // Camera and light are copied from the demo so the look matches
            Scene demo = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            CopyFromDemo(demo, scene, "Directional Light");
            GameObject cameraObject = CopyFromDemo(demo, scene, "Isometric Camera");

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), scene);
            player.name = "Player";
            player.transform.position = new Vector3(0f, 1.1f, 0f);

            SerializedObject rig = new SerializedObject(cameraObject.GetComponent<IsometricCameraRig>());
            rig.FindProperty("target").objectReferenceValue = player.transform;
            rig.ApplyModifiedPropertiesWithoutUndo();
            cameraObject.transform.position = player.transform.position + new Vector3(-10f, 12f, -10f);
            cameraObject.transform.LookAt(player.transform);
            Camera view = cameraObject.GetComponentInChildren<Camera>();
            if (view != null)
            {
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = FogColour;
            }

            Transform start = new GameObject("Player Start").transform;
            Transform[] scatter = BuildScatterPoints();

            GameObject generatorObject = new GameObject("Moor Generator");
            MoorGenerator generator = generatorObject.AddComponent<MoorGenerator>();
            generator.EditorConfigure(database, mountains, 5, 5, MoorChunkBuilder.Size, true);
            generator.EditorSetMountainPrefab(MoorMountainBaker.Ensure());
            generator.EditorSetMarkers(start, scatter);
            EditorUtility.SetDirty(generator);

            BuildRules(player, start, scatter);

            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AudioStudioSetup.SystemPrefabPath), scene);
            new GameObject("Music Cue (Level)").AddComponent<MusicCue>();
            new GameObject("Combat Debug HUD").AddComponent<CombatDebugHud>();

            // Low moorland mist that hides the far banks
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColour;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 150f;

            EditorSceneManager.CloseScene(demo, true);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Moor] Built {ScenePath}. Press play for a fresh moor or use the generator's Inspector buttons.");
        }

        private static GameObject CopyFromDemo(Scene demo, Scene target, string rootName)
        {
            GameObject source = demo.GetRootGameObjects().First(go => go.name == rootName);
            GameObject copy = Object.Instantiate(source);
            copy.name = rootName;
            SceneManager.MoveGameObjectToScene(copy, target);
            return copy;
        }

        // The generator moves these onto random chunks each time
        private static Transform[] BuildScatterPoints()
        {
            Transform parent = new GameObject("Spawn Points").transform;
            Transform[] points = new Transform[ScatterPointCount];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new GameObject($"Spawn Point {i + 1}").transform;
                points[i].SetParent(parent, false);
            }

            return points;
        }

        private static void BuildRules(GameObject player, Transform start, Transform[] spawnPoints)
        {
            EnemySpawner spawner = new GameObject("Enemy Spawner").AddComponent<EnemySpawner>();
            SerializedObject spawnerData = new SerializedObject(spawner);
            SerializedProperty options = spawnerData.FindProperty("options");
            options.arraySize = 2;
            SetOption(options.GetArrayElementAtIndex(0), "Bruiser", TestArenaSetup.BruiserPrefabPath, Key.B);
            SetOption(options.GetArrayElementAtIndex(1), "Basic Enemy", TestArenaSetup.BasicEnemyPrefabPath, Key.N);
            SerializedProperty points = spawnerData.FindProperty("spawnPoints");
            points.arraySize = spawnPoints.Length;
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                points.GetArrayElementAtIndex(i).objectReferenceValue = spawnPoints[i];
            }

            spawnerData.ApplyModifiedPropertiesWithoutUndo();

            PlayerRespawner respawner = new GameObject("Player Respawner").AddComponent<PlayerRespawner>();
            SerializedObject respawnData = new SerializedObject(respawner);
            respawnData.FindProperty("player").objectReferenceValue = player.GetComponent<Health>();
            respawnData.FindProperty("respawnPoint").objectReferenceValue = start;
            SerializedProperty paused = respawnData.FindProperty("disableWhileDead");
            Behaviour[] behaviours = { player.GetComponent<IsometricPlayerController>(), player.GetComponentInChildren<WeaponInventory>() };
            paused.arraySize = behaviours.Length;
            for (int i = 0; i < behaviours.Length; i++)
            {
                paused.GetArrayElementAtIndex(i).objectReferenceValue = behaviours[i];
            }

            respawnData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetOption(SerializedProperty option, string optionName, string prefabPath, Key hotkey)
        {
            option.FindPropertyRelative("name").stringValue = optionName;
            option.FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            option.FindPropertyRelative("hotkey").intValue = (int)hotkey;
        }

        private static void AddToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.All(s => s.path != ScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }
    }
}
