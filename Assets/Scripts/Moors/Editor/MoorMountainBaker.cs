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
            float side = GridSize * MoorChunkBuilder.Size;
            return Bake(side, side, PrefabPath, TerrainDataPath);
        }

        // Mountains for another moor size go in their own files so the sculpted 5 by 5 ring is never replaced
        public static MoorMountainRing EnsureForSize(float width, float depth)
        {
            float side = GridSize * MoorChunkBuilder.Size;
            if (Mathf.Approximately(width, side) && Mathf.Approximately(depth, side))
            {
                return Ensure();
            }

            string label = $"{width:F0}x{depth:F0}";
            string prefabPath = $"{MoorChunkBuilder.Folder}/MoorMountains{label}.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            return existing != null
                ? existing.GetComponent<MoorMountainRing>()
                : Bake(width, depth, prefabPath, $"{MoorChunkBuilder.Folder}/Terrain/MoorMountains{label}Terrain.asset");
        }

        private static MoorMountainRing Bake(float width, float depth, string prefabPath, string terrainDataPath)
        {
            MountainProfile profile = AssetDatabase.LoadAssetAtPath<MountainProfile>(MoorChunkBuilder.MountainProfilePath);
            if (profile == null)
            {
                MoorChunkBuilder.Build(false);
                profile = AssetDatabase.LoadAssetAtPath<MountainProfile>(MoorChunkBuilder.MountainProfilePath);
            }

            GameObject root = new GameObject("MoorMountains");
            try
            {
                Terrain terrain = MoorMountains.Build(root.transform, Vector3.zero, width * 0.5f, depth * 0.5f, profile, BakeSeed);
                terrain.gameObject.name = "Terrain";
                root.AddComponent<MoorMountainRing>().EditorSetMoorSize(new Vector2(width, depth));

                // Terrain data lives in its own asset so the terrain tools can edit it
                AssetDatabase.DeleteAsset(terrainDataPath);
                AssetDatabase.CreateAsset(terrain.terrainData, terrainDataPath);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Moor] Baked mountains around a {width}x{depth} m moor into {prefabPath}.");
                return saved.GetComponent<MoorMountainRing>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
