// Adds the wave director to the MoorTest scene with the four enemy types, safe to rerun
using System.Collections.Generic;
using Hedgewitch.Moors;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hedgewitch.Run.EditorTools
{
    public static class WaveDirectorSetup
    {
        private const string ScenePath = "Assets/Scenes/MoorTest.unity";
        private const string DirectorName = "Wave Director";

        [MenuItem("Tools/Hedgewitch/Add Waves To Moor Test")]
        public static void AddToMoorTest()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            MoorGenerator generator = Object.FindAnyObjectByType<MoorGenerator>();
            if (generator == null)
            {
                Debug.LogError($"[Waves] {ScenePath} has no Moor Generator.");
                return;
            }

            WaveDirector director = Object.FindAnyObjectByType<WaveDirector>();
            if (director == null)
            {
                director = new GameObject(DirectorName).AddComponent<WaveDirector>();
                SceneManager.MoveGameObjectToScene(director.gameObject, scene);
            }

            director.EditorConfigure(generator, null, new List<WaveDirector.EnemyEntry>
            {
                Entry("Basic", "Assets/Prefabs/Enemies/BasicEnemy.prefab", 1, 1, 1, 3f),
                Entry("Clerk", "Assets/Prefabs/Enemies/Clerk.prefab", 2, 1, 1, 1.5f),
                Entry("Wolf Pack", "Assets/Prefabs/Enemies/Wolfman.prefab", 3, 1, 3, 1f),
                Entry("Bruiser", "Assets/Prefabs/Enemies/Bruiser.prefab", 4, 2, 1, 1f)
            });

            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Waves] Wave Director set up in {ScenePath}.");
        }

        private static WaveDirector.EnemyEntry Entry(string name, string path, int cost, int fromMoor, int group, float weight)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Waves] {path} is missing.");
            }

            return new WaveDirector.EnemyEntry { name = name, prefab = prefab, cost = cost, fromMoor = fromMoor, groupSize = group, weight = weight };
        }
    }
}
