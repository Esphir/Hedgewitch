using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RitualGridSystem
{
    public static class RitualDemoChecks
    {
        [MenuItem("Ritual Grid/Demo/5 - Check Generated Content And Snapshot Copy")]
        public static void Check()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Run the content check outside Play Mode.");
                return;
            }
            try
            {
                string[] ids = AssetDatabase.FindAssets("t:RitualDemoSettings");
                Require(ids.Length > 0, "Run demo setup first.");
                foreach (string id in ids)
                {
                    var settings = AssetDatabase.LoadAssetAtPath<RitualDemoSettings>(AssetDatabase.GUIDToAssetPath(id));
                    Require(settings.palette != null && settings.palette.Length == 8,
                        "The generated palette should contain eight choices.");
                    foreach (var entry in settings.palette)
                    {
                        Require(entry != null && entry.item != null, "Missing item definition.");
                        Require(entry.item.shape != null && entry.item.shape.Length > 0, "An item has no shape.");
                        foreach (var effect in entry.item.effects)
                        {
                            if (!(effect is ProjectileEffect projectile)) continue;
                            Require(projectile.projectile != null && projectile.projectile.prefab != null,
                                "A spell has no prefab.");
                            GameObject prefab = projectile.projectile.prefab;
                            Require(!prefab.scene.IsValid(), "Use a prefab asset, not a scene object.");
                            Require(prefab.activeSelf && prefab.GetComponent<RitualProjectile>() != null &&
                                prefab.GetComponent<RitualProjectile>().enabled, "A projectile is disabled or incomplete.");
                            Require(prefab.GetComponent<Rigidbody>() != null && prefab.GetComponent<SphereCollider>() != null,
                                "A projectile needs its physics components on the root.");
                        }
                    }
                    Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(settings.gridScenePath) != null,
                        "The generated grid scene is missing.");
                    Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(settings.combatScenePath) != null,
                        "The target combat scene is missing.");
                    Require(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == settings.gridScenePath),
                        "Enable the grid scene in the global scene list.");
                    Require(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == settings.combatScenePath),
                        "Enable the combat scene in the global scene list.");
                }

                // A later grid change must not mutate the already captured shot arrays.
                var original = new RowCompilation
                {
                    manaRegeneration = 3f,
                    casts = new[]
                    {
                        new CompiledCast
                        {
                            castDelay = 0.5f,
                            manaCost = 2f,
                            projectiles = new[] { new CompiledProjectile { damage = 12f, speed = 18f } }
                        }
                    }
                };
                RowCompilation copy = RitualDemoBuildData.CopyRow(original);
                original.casts[0].projectiles[0].damage = 999f;
                original.casts[0].castDelay = 999f;
                Require(copy.casts[0].projectiles[0].damage == 12f, "Projectile snapshot shares the source array.");
                Require(copy.casts[0].castDelay == 0.5f, "Cast snapshot shares the source array.");
                Require(copy.manaRegeneration == 3f, "Mana regeneration was not copied.");
                Require(RitualDemoSceneLink.CleanScenePath(" Assets/Scenes/Combat.unity ") ==
                    "Assets/Scenes/Combat", "Runtime scene path was not normalized.");
                Debug.Log("Demo content and independent snapshot-copy checks passed. " +
                    "Still test the grid-to-combat scene change and actual damage in Play Mode.");
                EditorUtility.DisplayDialog("Checks passed",
                    "Generated content and snapshot copies passed.\n" +
                    "Now test the scene transition, firing, damage and the built executable.", "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Check failed", exception.Message, "OK");
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
