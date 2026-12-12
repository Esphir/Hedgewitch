// Puts the pause menu on the Player prefab so every scene with the witch can pause, safe to rerun
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.UI.EditorTools
{
    public static class PauseMenuSetup
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";

        public static void AddToPlayer()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                if (root.GetComponent<PauseMenu>() == null)
                {
                    root.AddComponent<PauseMenu>();
                    PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                    Debug.Log("[PauseMenuSetup] Added the pause menu to the Player prefab");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
