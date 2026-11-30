// Bakes the code built mountains once into a terrain data asset and a prefab that can then be sculpted by hand
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    public static class MoorMountainBaker
    {
        public const string PrefabPath = MoorChunkBuilder.Folder + "/MoorMountains.prefab";
        public const string TerrainDataPath = MoorChunkBuilder.Folder + "/Terrain/MoorMountainsTerrain.asset";

        // The moor the ring is baked around is the scene's 5 by 5 grid of chunks
        private const int GridSize = 5;
        private const int BakeSeed = 7;

        [MenuItem("Tools/Hedgewitch/Moors/Bake Mountain Prefab", false, 73)]
        public static void BakeFromMenu()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null && !Application.isBatchMode && !EditorUtility.DisplayDialog(
                    "Rebake mountains",
                    "This replaces MoorMountains.prefab and its terrain data with freshly generated mountains. Any sculpting or painting done on it will be lost.",
                    "Rebake", "Cancel"))
            {
                return;
            }

            Selection.activeObject = Bake();
        }

        // Returns the existing prefab when there is one so sculpting is never lost by accident
        public static MoorMountainRing Ensure()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            return existing != null ? existing.GetComponent<MoorMountainRing>() : Bake();
        }

        public static MoorMountainRing Bake()
        {
            MountainProfile profile = AssetDatabase.LoadAssetAtPath<MountainProfile>(MoorChunkBuilder.MountainProfilePath);
            if (profile == null)
            {
                MoorChunkBuilder.Build(false);
                profile = AssetDatabase.LoadAssetAtPath<MountainProfile>(MoorChunkBuilder.MountainProfilePath);
            }

            float side = GridSize * MoorChunkBuilder.Size;
            GameObject root = new GameObject("MoorMountains");
            try
            {
                Terrain terrain = MoorMountains.Build(root.transform, Vector3.zero, side * 0.5f, side * 0.5f, profile, BakeSeed);
                terrain.gameObject.name = "Terrain";
                root.AddComponent<MoorMountainRing>().EditorSetMoorSize(new Vector2(side, side));

                // Terrain data lives in its own asset so the terrain tools can edit it
                AssetDatabase.DeleteAsset(TerrainDataPath);
                AssetDatabase.CreateAsset(terrain.terrainData, TerrainDataPath);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Moor] Baked mountains around a {side}x{side} m moor into {PrefabPath}.");
                return saved.GetComponent<MoorMountainRing>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
