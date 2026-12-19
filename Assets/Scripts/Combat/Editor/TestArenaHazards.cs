// Builds the thorn patch and thorn hedge prefabs and their hit sound
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using Hedgewitch.Audio;
using Hedgewitch.Audio.EditorTools;
using AudioStudio;
using AudioStudio.EditorTools;

namespace Hedgewitch.Combat.EditorTools
{
    public static partial class TestArenaSetup
    {
        public const string HazardPrefabFolder = "Assets/Prefabs/Hazards";
        public const string ThornsPrefabPath = HazardPrefabFolder + "/Thorns.prefab";
        public const string ThornHedgePrefabPath = HazardPrefabFolder + "/ThornHedge.prefab";
        public const float ThornTileSize = 2f;
        private static string HazardLibraryPath => AudioStudioSetup.LibrariesRoot + "/HazardSfx.asset";
        private static string ThornsHitEventPath => AudioStudioSetup.EventsRoot + "/Hazard/Hazard_Thorns_Hit.asset";
        private const int NotWalkableArea = 1;

        public static void EnsureHazardPrefabs()
        {
            SoundEvent hit = EnsureThornsSound();
            EnsureThornsPrefab(ThornsPrefabPath, "Thorns", 0.6f, true, hit);
            EnsureThornsPrefab(ThornHedgePrefabPath, "ThornHedge", 1.3f, false, hit);
            AssetDatabase.SaveAssets();
            Debug.Log("[TestArena] Hazard prefabs are built.");
        }

        private static SoundEvent EnsureThornsSound()
        {
            SoundEvent sound = AssetDatabase.LoadAssetAtPath<SoundEvent>(ThornsHitEventPath);
            if (sound == null)
            {
                AudioStudioSetup.EnsureFolder(System.IO.Path.GetDirectoryName(ThornsHitEventPath).Replace('\\', '/'));
                sound = ScriptableObject.CreateInstance<SoundEvent>();
                AssetDatabase.CreateAsset(sound, ThornsHitEventPath);
                SerializedObject data = new SerializedObject(sound);
                data.FindProperty("output").objectReferenceValue = AudioStudioSetup.FindGroup(AudioStudioSetup.EnsureMixer(), "SFX");
                data.FindProperty("maxInstances").intValue = 3;
                data.FindProperty("minRetriggerInterval").floatValue = 0.1f;
                data.FindProperty("pitchVariation").floatValue = 1f;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(HazardLibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(library, HazardLibraryPath);
            }

            if (!library.HasSlot("Thorns_Hit"))
            {
                library.AddExtraSound("Thorns_Hit", sound);
                EditorUtility.SetDirty(library);
            }

            return sound;
        }

        // One 2 by 2 tile so patches of any size are laid out by tiling instead of stretching
        private static void EnsureThornsPrefab(string path, string prefabName, float height, bool trigger, SoundEvent hit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                return;
            }

            AudioStudioSetup.EnsureFolder(HazardPrefabFolder);

            GameObject root = new GameObject(prefabName);
            try
            {
                BoxCollider hitbox = root.AddComponent<BoxCollider>();
                hitbox.isTrigger = trigger;
                hitbox.size = new Vector3(ThornTileSize, height, ThornTileSize);
                hitbox.center = new Vector3(0f, height * 0.5f, 0f);

                ThornsHazard hazard = root.AddComponent<ThornsHazard>();
                SerializedObject hazardData = new SerializedObject(hazard);
                hazardData.FindProperty("hitSound").objectReferenceValue = hit;
                hazardData.ApplyModifiedPropertiesWithoutUndo();

                // Bruisers path around thorns instead of through them
                NavMeshModifierVolume avoid = root.AddComponent<NavMeshModifierVolume>();
                avoid.size = new Vector3(ThornTileSize, height + 1f, ThornTileSize);
                avoid.center = new Vector3(0f, height * 0.5f, 0f);
                avoid.area = NotWalkableArea;

                AddBrambleLook(root.transform, prefabName, height, trigger);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
