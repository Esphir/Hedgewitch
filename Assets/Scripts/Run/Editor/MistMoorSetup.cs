// Keeps a copy of the open moor with mountains, turns MoorTest into a small flat misty moor at night with waves and copies it into a rooms scene, safe to rerun
using System.Collections.Generic;
using Hedgewitch.Moors;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Hedgewitch.Run.EditorTools
{
    public static class MistMoorSetup
    {
        private const string ScenePath = "Assets/Scenes/MoorTest.unity";
        private const string SavedOpenMoorPath = "Assets/Scenes/MoorOpenWorld.unity";
        private const string RoomsScenePath = "Assets/Scenes/MoorRooms.unity";
        private const string DirectorName = "Wave Director";
        private const int Chunks = 2;

        // Night colours, the mist also sets the fog and the sky behind it
        private static readonly Color NightMist = new Color(0.21f, 0.25f, 0.33f);
        private static readonly Color MoonColor = new Color(0.66f, 0.75f, 1f);
        private const float MoonIntensity = 0.7f;
        private static readonly Color NightSky = new Color(0.22f, 0.26f, 0.36f);
        private static readonly Color NightHorizon = new Color(0.14f, 0.16f, 0.22f);
        private static readonly Color NightGround = new Color(0.06f, 0.065f, 0.07f);

        // Width of each stretch of mist a path can open through, so paths sit near each other
        private const float PathSpacing = 16f;

        public static void Apply()
        {
            SaveOpenMoor();
            Configure(ScenePath, 0);
        }

        // Sets up a scene as the misty moor, with rooms from the given level or none when it is zero
        private static void Configure(string scenePath, int roomsFrom)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            MoorGenerator generator = Object.FindAnyObjectByType<MoorGenerator>();
            if (generator == null)
            {
                Debug.LogError($"[Mist Moor] {scenePath} has no Moor Generator.");
                return;
            }

            // Small flat moor with no mountains or exit chunk since the mist is the border and paths are the way out
            SerializedObject settings = new SerializedObject(generator);
            settings.FindProperty("width").intValue = Chunks;
            settings.FindProperty("depth").intValue = Chunks;
            settings.FindProperty("mountainPrefab").objectReferenceValue = null;
            settings.FindProperty("mountains").objectReferenceValue = null;
            settings.FindProperty("placeExitChunk").boolValue = false;
            settings.FindProperty("flatGround").boolValue = true;
            settings.FindProperty("minExitDistance").intValue = 1;
            settings.ApplyModifiedPropertiesWithoutUndo();

            // The moor bakes its own navmesh in play, a saved bake would force the scene into binary
            Unity.AI.Navigation.NavMeshSurface surface = generator.GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            if (surface != null && surface.navMeshData != null)
            {
                surface.RemoveData();
                surface.navMeshData = null;
                EditorUtility.SetDirty(surface);
            }

            MoorMistBorder border = generator.GetComponent<MoorMistBorder>();
            if (border == null)
            {
                border = generator.gameObject.AddComponent<MoorMistBorder>();
            }

            border.EditorConfigure(generator, generator.Size, PathSpacing);
            MakeNight(border);

            WaveDirector director = Object.FindAnyObjectByType<WaveDirector>();
            if (director == null)
            {
                director = new GameObject(DirectorName).AddComponent<WaveDirector>();
                SceneManager.MoveGameObjectToScene(director.gameObject, scene);
            }

            director.EditorConfigure(generator, border, new List<WaveDirector.EnemyEntry>
            {
                Entry("Clerk", "Assets/Prefabs/Enemies/Clerk.prefab", 2, 1, 1, 2f, MoorRoom.SpawnKind.Ranged, 3),
                Entry("Wolf Pack", "Assets/Prefabs/Enemies/Wolfman.prefab", 3, 1, 3, 1f, MoorRoom.SpawnKind.Swarm),
                Entry("Bruiser", "Assets/Prefabs/Enemies/Bruiser.prefab", 4, 2, 1, 1f, MoorRoom.SpawnKind.Heavy)
            });

            if (roomsFrom > 0)
            {
                // The moor lessons belong to MoorTest only, the rooms run its waves
                foreach (MoorTutorial lessons in Object.FindObjectsByType<MoorTutorial>(FindObjectsInactive.Include))
                {
                    Object.DestroyImmediate(lessons.gameObject);
                }

                MoorRoomBuilder.BuildAll();
                director.EditorSetRooms(new List<MoorRoom>
                {
                    AssetDatabase.LoadAssetAtPath<MoorRoom>(MoorRoomBuilder.BogCrossroadsPath),
                    AssetDatabase.LoadAssetAtPath<MoorRoom>(MoorRoomBuilder.GorseRocksPath),
                    AssetDatabase.LoadAssetAtPath<MoorRoom>(MoorRoomBuilder.DeepChannelPath)
                }, roomsFrom);

                // Busier fights like Hades, more enemies trickling in close by soon after she arrives
                director.EditorSetPressure(3f, 2f, 8, 3, 2, 5, 5f, 10f, 12f);
            }

            RemoveBasicFromTestSpawner();
            EditorUtility.SetDirty(generator);
            EditorUtility.SetDirty(border);
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Mist Moor] {scenePath} is now a {Chunks}x{Chunks} misty moor.");
        }

        // A copy of the misty moor whose run starts straight in the designer's rooms, MoorTest itself is left alone
        [MenuItem("Tools/Hedgewitch/Build Moor Rooms Scene", false, 11)]
        public static void ApplyRoomsScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            // Written over in place so the scene keeps its id and build settings entry
            Scene source = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(source, RoomsScenePath, true);
            AssetDatabase.ImportAsset(RoomsScenePath);
            Configure(RoomsScenePath, 1);

            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(entry => entry.path == RoomsScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(RoomsScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            Debug.Log($"[Mist Moor] {RoomsScenePath} starts the run in the designer's rooms.");
        }

        // Dim blue moonlight, dark ambient light and dark mist so lanterns and glows stand out
        private static void MakeNight(MoorMistBorder border)
        {
            SerializedObject mist = new SerializedObject(border);
            mist.FindProperty("mistColor").colorValue = NightMist;
            mist.ApplyModifiedPropertiesWithoutUndo();

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = NightSky;
            RenderSettings.ambientEquatorColor = NightHorizon;
            RenderSettings.ambientGroundColor = NightGround;
            RenderSettings.fogColor = NightMist;
            RenderSettings.skybox = null;

            foreach (Light light in Object.FindObjectsByType<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    light.color = MoonColor;
                    light.intensity = MoonIntensity;
                    light.shadowStrength = 0.6f;
                    EditorUtility.SetDirty(light);
                }
            }
        }

        // A copy of the moor as it was, with mountains and the far exit, left untouched
        private static void SaveOpenMoor()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SavedOpenMoorPath) != null)
            {
                return;
            }

            AssetDatabase.CopyAsset(ScenePath, SavedOpenMoorPath);
            Scene saved = EditorSceneManager.OpenScene(SavedOpenMoorPath, OpenSceneMode.Single);
            WaveDirector director = Object.FindAnyObjectByType<WaveDirector>();
            if (director != null)
            {
                Object.DestroyImmediate(director.gameObject);
            }

            EditorSceneManager.SaveScene(saved);
            Debug.Log($"[Mist Moor] Saved the open moor with its mountains as {SavedOpenMoorPath}.");
        }

        // The hotkey spawner keeps the three moor enemies only
        private static void RemoveBasicFromTestSpawner()
        {
            foreach (Hedgewitch.Combat.Testing.EnemySpawner spawner in Object.FindObjectsByType<Hedgewitch.Combat.Testing.EnemySpawner>())
            {
                SerializedObject data = new SerializedObject(spawner);
                SerializedProperty options = data.FindProperty("options");
                for (int i = options.arraySize - 1; i >= 0; i--)
                {
                    if (options.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "Basic Enemy")
                    {
                        options.DeleteArrayElementAtIndex(i);
                    }
                }

                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(spawner);
            }
        }

        private static WaveDirector.EnemyEntry Entry(string name, string path, int cost, int fromMoor, int group, float weight, MoorRoom.SpawnKind spawnAt, int limit = 0)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Mist Moor] {path} is missing.");
            }

            return new WaveDirector.EnemyEntry { name = name, prefab = prefab, cost = cost, fromMoor = fromMoor, groupSize = group, weight = weight, spawnAt = spawnAt, limit = limit };
        }
    }
}
