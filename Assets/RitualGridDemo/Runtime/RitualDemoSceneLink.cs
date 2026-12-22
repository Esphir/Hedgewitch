using UnityEngine;
using UnityEngine.SceneManagement;

namespace RitualGridSystem
{
    // Add to a tutorial object. Its final button/trigger calls OpenRitualGrid().
    public sealed class RitualDemoSceneLink : MonoBehaviour
    {
        public RitualDemoSettings settings;
        public string gridSceneOverride;

        public void OpenRitualGrid()
        {
            string path = string.IsNullOrWhiteSpace(gridSceneOverride) ?
                (settings == null ? "RitualDemo_Grid" : settings.gridScenePath) : gridSceneOverride;
            path = CleanScenePath(path);
            if (!Application.CanStreamedLevelBeLoaded(path))
            {
                Debug.LogError("Add the ritual grid scene to the active Build Profile: " + path, this);
                return;
            }
            RitualDemoBuildData.Clear();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(path);
        }

        // Editor asset paths include .unity; the runtime load API expects it omitted.
        public static string CleanScenePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            path = path.Trim().Replace('\\', '/');
            if (path.EndsWith(".unity", System.StringComparison.OrdinalIgnoreCase))
                path = path.Substring(0, path.Length - 6);
            return path;
        }
    }
}
