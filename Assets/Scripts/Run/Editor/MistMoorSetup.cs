// Keeps a copy of the open moor with mountains then turns MoorTest into a small flat misty moor at night with waves, safe to rerun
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

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            MoorGenerator generator = Object.FindAnyObjectByType<MoorGenerator>();
            if (generator == null)
            {
                Debug.LogError($"[Mist Moor] {ScenePath} has no Moor Generator.");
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
                Entry("Clerk", "Assets/Prefabs/Enemies/Clerk.prefab", 2, 1, 1, 2f),
                Entry("Wolf Pack", "Assets/Prefabs/Enemies/Wolfman.prefab", 3, 1, 3, 1f),
                Entry("Bruiser", "Assets/Prefabs/Enemies/Bruiser.prefab", 4, 2, 1, 1f)
            });

            RemoveBasicFromTestSpawner();
            EditorUtility.SetDirty(generator);
            EditorUtility.SetDirty(border);
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Mist Moor] {ScenePath} is now a {Chunks}x{Chunks} misty moor.");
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

        private static WaveDirector.EnemyEntry Entry(string name, string path, int cost, int fromMoor, int group, float weight)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Mist Moor] {path} is missing.");
            }

            return new WaveDirector.EnemyEntry { name = name, prefab = prefab, cost = cost, fromMoor = fromMoor, groupSize = group, weight = weight };
        }
    }
}
