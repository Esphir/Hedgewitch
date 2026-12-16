// Carries a run from one moor to the next by counting moors and remembering the reward picked at the gate
using System;
using Hedgewitch.Moors;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hedgewitch.Run
{
    public static class MoorRun
    {
        // 1 on the first moor of a run
        public static int MoorNumber { get; private set; } = 1;

        // Reward kind picked at the last gate or -1 on the first moor
        public static int PendingReward { get; private set; } = -1;

        // Swapped out by tests so taking a gate does not load a scene
        public static Action LoadNextMoor = ReloadScene;

        public static event Action<int> Advanced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Reset();
            LoadNextMoor = ReloadScene;
            Advanced = null;
        }

        public static void Reset()
        {
            MoorNumber = 1;
            PendingReward = -1;
            MoorGenerator.LaterMoor = false;
        }

        // Goes through a gate to a freshly generated moor
        public static void Advance(int reward)
        {
            MoorNumber++;
            PendingReward = reward;
            MoorGenerator.LaterMoor = true;
            Advanced?.Invoke(MoorNumber);
            LoadNextMoor?.Invoke();
        }

        // Loading the same scene again makes the generator build a new layout
        private static void ReloadScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }

#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError($"[Run] {scene.name} is not in the build settings so the next moor cannot load.");
#endif
        }
    }
}
