using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RitualGridSystem
{
    public sealed class RitualDemoSetup : EditorWindow
    {
        private MonoBehaviour paletteTemplate;
        private SceneAsset existingCombatScene;

        [MenuItem("Ritual Grid/Demo/1 - Create Demo From Open Grid Scene")]
        public static void OpenWindow()
        {
            GetWindow<RitualDemoSetup>("Ritual Grid Demo").minSize = new Vector2(480f, 300f);
        }

        [Obsolete]
        private void OnGUI()
        {
            EditorGUILayout.LabelField("Deadline demo setup", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Open your WORKING grid scene on its own, save it, then create the demo. " +
                "This copies the scene; it does not replace your grid code. " +
                "Use the generated combat arena first, or choose your team's combat scene below.",
                MessageType.Info);
            paletteTemplate = (MonoBehaviour)EditorGUILayout.ObjectField(
                "Drag-source template (optional)", paletteTemplate, typeof(MonoBehaviour), true);
            existingCombatScene = (SceneAsset)EditorGUILayout.ObjectField(
                "Team combat scene (optional)", existingCombatScene, typeof(SceneAsset), false);
            EditorGUILayout.HelpBox(
                "The template is an existing palette item with GridItemDragSource, not an item already on the board. " +
                "Leave it blank for automatic detection. Items will use the SAME existing drag code.", MessageType.None);
            if (GUILayout.Button("Create demo scenes and premade items", GUILayout.Height(42f)))
            {
                try
                {
                    CreateDemo(paletteTemplate, existingCombatScene);
                    Close();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    EditorUtility.DisplayDialog("Demo setup needs attention", exception.Message, "OK");
                }
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("For your team's combat scene:");
            EditorGUILayout.LabelField("Open it, select the player, then use menu item 2.");
            EditorGUILayout.LabelField("For a scene-handoff-only setup, use menu item 3.");
        }

        [Obsolete]
        private static void CreateDemo(MonoBehaviour requestedTemplate, SceneAsset combatOverride)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before running setup.");
            Scene source = SceneManager.GetActiveScene();
            if (SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the working grid scene on its own before running setup.");
            if (string.IsNullOrEmpty(source.path) || source.isDirty)
                throw new InvalidOperationException("Save the open working grid scene with Ctrl+S, then run setup again.");
            RitualGridManager manager = InScene<RitualGridManager>(source).FirstOrDefault();
            if (manager == null)
                throw new InvalidOperationException("The open scene needs your working RitualGridManager.");
            MonoBehaviour template = FindPaletteTemplate(source, requestedTemplate);
            if (template == null)
                throw new InvalidOperationException(
                    "No palette drag source was found. Assign your working GridItemDragSource component in the window. " +
                    "You can still use menu item 3 for the scene handoff without generating a palette.");
            if (template.GetComponent<RectTransform>() == null)
                throw new InvalidOperationException("Choose a UI palette source with a RectTransform.");
            Type templateType = template.GetType();

            string root = AssetDatabase.GenerateUniqueAssetPath("Assets/RitualGridDemoGenerated");
            Directory.CreateDirectory(root + "/Scenes");
            Directory.CreateDirectory(root + "/Items");
            Directory.CreateDirectory(root + "/Effects");
            Directory.CreateDirectory(root + "/Projectiles");
            Directory.CreateDirectory(root + "/Equipment");
            Directory.CreateDirectory(root + "/Materials");
            Directory.CreateDirectory(root + "/Icons");
            AssetDatabase.Refresh();

            RitualDemoSettings settings = CreateContent(root);
            string gridPath = root + "/Scenes/RitualDemo_Grid.unity";
            string arenaPath = root + "/Scenes/RitualDemo_Combat.unity";
            settings.gridScenePath = gridPath;
            settings.combatScenePath = combatOverride == null ? arenaPath : AssetDatabase.GetAssetPath(combatOverride);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            // Save a copy and work on the copy. Original scene and original assets stay intact.
            if (!EditorSceneManager.SaveScene(source, gridPath, true))
                throw new InvalidOperationException("Unity could not save the grid scene copy.");
            Scene gridScene = EditorSceneManager.OpenScene(gridPath, OpenSceneMode.Single);
            manager = InScene<RitualGridManager>(gridScene).First();
            SetObjectReference(manager, "investmentSettings", settings.investmentSettings);
            template = FindPaletteTemplate(gridScene, null, templateType);
            if (template == null)
                throw new InvalidOperationException("The drag-source template was not found in the copied scene.");

            MonoBehaviour[] originalSources = InScene<MonoBehaviour>(gridScene)
                .Where(component => component.GetType() == template.GetType()).ToArray();
            AddDemoGridUI(manager, settings, template, originalSources);
            DisableUnneededControllers(gridScene);
            SetBool(manager, "requireFullAbilitySelection", false);
            ClearArray(manager, "carriedEquipment");
            EditorSceneManager.SaveScene(gridScene);

            // Save a small combat scene that creates the visible test arena on Play.
            Scene arena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(arena);
            var bootstrap = new GameObject("Ritual Demo Arena").AddComponent<RitualDemoArena>();
            bootstrap.settings = settings;
            EditorSceneManager.SaveScene(arena, arenaPath);
            EditorSceneManager.CloseScene(arena, true);
            SceneManager.SetActiveScene(gridScene);
            AddBuildScenes(gridPath, arenaPath, settings.combatScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = settings;
            Debug.Log("Demo created. Start Play from " + gridPath +
                ". In a custom combat scene, select the player and run Ritual Grid > Demo > 2. " +
                "The active Build Profile must include the scenes. Generated content: " + root, settings);
            EditorUtility.DisplayDialog("Demo created",
                "The grid copy is open. Press Play, place some spells, then Continue to combat.\n\n" +
                "The original grid scene was not changed.\n" +
                "If you chose your team's combat scene, open it and run menu item 2 on its player first.\n\n" +
                "Check the active Build Profile scene list before building.", "OK");
        }

        private static RitualDemoSettings CreateContent(string root)
        {
            var settings = NewAsset<RitualDemoSettings>(root + "/DemoSettings.asset");
            settings.investmentSettings = NewAsset<GridInvestmentSettings>(root + "/DemoInvestmentSettings.asset");
            settings.movementBonusPerBoots = 0.2f;
            settings.maximumMovementMultiplier = 2.5f;
            settings.floorMaterial = MakeMaterial(root, "Floor", new Color(0.12f, 0.15f, 0.2f));
            settings.wallMaterial = MakeMaterial(root, "Walls and stripes", new Color(0.28f, 0.34f, 0.4f));
            settings.playerMaterial = MakeMaterial(root, "Player", new Color(0.3f, 0.95f, 0.8f));
            settings.targetMaterial = MakeMaterial(root, "Target", new Color(0.85f, 0.28f, 0.35f));
            ProjectileDefinition fire = MakeProjectile(root, "Fire Orb", new Color(1f, 0.25f, 0.04f),
                12f, 18f, 0.65f, 0.18f, false);
            ProjectileDefinition ice = MakeProjectile(root, "Ice Orb", new Color(0.15f, 0.7f, 1f),
                24f, 9f, 0.95f, 0.32f, false);
            ProjectileDefinition lightning = MakeProjectile(root, "Lightning", new Color(1f, 0.9f, 0.12f),
                7f, 32f, 0.25f, 0.12f, true);

            GridItemDefinition fireItem = MakeSpellItem(root, "Fire", fire, new Color(1f, 0.35f, 0.08f));
            GridItemDefinition iceItem = MakeSpellItem(root, "Ice", ice, new Color(0.2f, 0.7f, 1f));
            GridItemDefinition lightningItem = MakeSpellItem(root, "Lightning", lightning, new Color(1f, 0.9f, 0.12f));
            GridItemDefinition damage = MakeModifierItem(root, "Damage", new Color(1f, 0.25f, 0.35f),
                ModifiedStat.Damage, 2f, EffectArea.SourceRows);
            GridItemDefinition haste = MakeModifierItem(root, "Haste", new Color(0.3f, 1f, 0.5f),
                ModifiedStat.CastDelay, 0.5f, EffectArea.WholeGrid);
            GridItemDefinition globalPower = MakeModifierItem(root, "Global Power", new Color(1f, 0.6f, 0.3f),
                ModifiedStat.Damage, 1.25f, EffectArea.WholeGrid);
            GridItemDefinition multicast = MakeItem(root, "Multicast", new Color(0.75f, 0.4f, 1f));
            var multicastEffect = NewAsset<MulticastEffect>(root + "/Effects/Multicast.asset");
            multicastEffect.drawCount = 2;
            multicastEffect.targeting = new EffectTargeting { area = EffectArea.SourceRows };
            multicast.effects.Add(multicastEffect);
            EditorUtility.SetDirty(multicastEffect);
            EditorUtility.SetDirty(multicast);
            GridItemDefinition boots = MakeItem(root, "Boots", new Color(0.5f, 1f, 0.7f));
            settings.bootsItem = boots;
            settings.palette = new[]
            {
                Entry(fireItem, "Orange orb. 12 base damage, medium speed."),
                Entry(iceItem, "Large blue orb. 24 base damage, slower shots."),
                Entry(lightningItem, "Fast yellow bolt. 7 base damage, quick shots."),
                Entry(damage, "2x damage in this weapon row. Copies multiply."),
                Entry(haste, "Half the delay in BOTH weapons. Works in any row."),
                Entry(multicast, "Groups the next TWO spell items in this row. Put it before them."),
                Entry(globalPower, "1.25x damage in BOTH weapons. Works in any row."),
                Entry(boots, "+20% move speed per copy, anywhere. Demo cap: 2.5x.")
            };
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static RitualDemoItemEntry Entry(GridItemDefinition item, string description)
        {
            return new RitualDemoItemEntry { item = item, description = description };
        }

        private static GridItemDefinition MakeItem(string root, string label, Color colour)
        {
            var item = NewAsset<GridItemDefinition>(root + "/Items/" + label + ".asset");
            item.displayName = label;
            item.colour = colour;
            item.shape = new[] { Vector2Int.zero };
            // Use Unity's serializer for the existing embedded contribution data;
            // no assumption about the core AxisContribution constructor is needed.
            JsonUtility.FromJsonOverwrite("{\"contribution\":{\"rowValue\":5,\"columnValue\":0}}", item);
            item.requirement = new ItemRequirement { association = ItemAssociation.Unrestricted };
            item.effects = new List<ItemEffect>();
            item.icon = MakeIcon(root, label, colour);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static GridItemDefinition MakeSpellItem(string root, string label,
            ProjectileDefinition projectile, Color colour)
        {
            var item = MakeItem(root, label, colour);
            var effect = NewAsset<ProjectileEffect>(root + "/Effects/" + label + " Spell.asset");
            effect.projectile = projectile;
            effect.count = 1;
            item.effects.Add(effect);
            EditorUtility.SetDirty(effect);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static GridItemDefinition MakeModifierItem(string root, string label, Color colour,
            ModifiedStat stat, float multiplier, EffectArea area)
        {
            var item = MakeItem(root, label, colour);
            var effect = NewAsset<StatModifierEffect>(root + "/Effects/" + label + ".asset");
            effect.stat = stat;
            effect.operation = ModifierOperation.Multiply;
            effect.amount = multiplier;
            effect.targeting = new EffectTargeting { area = area };
            item.effects.Add(effect);
            EditorUtility.SetDirty(effect);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static ProjectileDefinition MakeProjectile(string root, string label, Color colour,
            float damage, float speed, float delay, float radius, bool bolt)
        {
            Material material = MakeMaterial(root, label, colour);
            var prefabRoot = new GameObject(label + " Projectile");
            var collider = prefabRoot.AddComponent<SphereCollider>();
            collider.radius = radius;
            prefabRoot.AddComponent<Rigidbody>();
            prefabRoot.AddComponent<RitualProjectile>();
            GameObject visual = GameObject.CreatePrimitive(bolt ? PrimitiveType.Capsule : PrimitiveType.Sphere);
            visual.name = "Visible spell";
            visual.transform.SetParent(prefabRoot.transform, false);
            visual.transform.localScale = bolt ? new Vector3(radius * 2f, radius * 4f, radius * 2f) :
                Vector3.one * radius * 2f;
            if (bolt) visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.GetComponent<Renderer>().sharedMaterial = material;
            var trail = prefabRoot.AddComponent<TrailRenderer>();
            trail.time = bolt ? 0.14f : 0.2f;
            trail.startWidth = radius * 1.7f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.sharedMaterial = material;
            trail.startColor = colour;
            trail.endColor = new Color(colour.r, colour.g, colour.b, 0f);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(prefabRoot,
                root + "/Projectiles/" + label + ".prefab");
            Object.DestroyImmediate(prefabRoot);
            var definition = NewAsset<ProjectileDefinition>(root + "/Projectiles/" + label + ".asset");
            definition.displayName = label;
            definition.prefab = prefab;
            definition.damage = damage;
            definition.speed = speed;
            definition.castDelay = delay;
            definition.manaCost = 0f; // The deadline demo showcases build effects without mana downtime.
            EditorUtility.SetDirty(definition);
            return definition;
        }

        private static Material MakeMaterial(string root, string label, Color colour)
        {
            string pipeline = GraphicsSettings.currentRenderPipeline == null ? "" :
                GraphicsSettings.currentRenderPipeline.GetType().Name;
            string shaderName = pipeline.Contains("HDRender") ? "HDRP/Unlit" :
                pipeline.Contains("Universal") ? "Universal Render Pipeline/Unlit" : "Unlit/Color";
            Shader shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new InvalidOperationException("No compatible unlit shader was found.");
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
            if (material.HasProperty("_Color")) material.SetColor("_Color", colour);
            AssetDatabase.CreateAsset(material, root + "/Materials/" + label + ".mat");
            return material;
        }

        private static Sprite MakeIcon(string root, string label, Color colour)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
                    texture.SetPixel(x, y, distance < 28f ? colour : Color.clear);
                }
            texture.Apply();
            string path = root + "/Icons/" + label + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static RitualEquipment[] MakeEquipment(RitualDemoSettings settings)
        {
            string root = Path.GetDirectoryName(AssetDatabase.GetAssetPath(settings)).Replace('\\', '/');
            var items = new RitualEquipment[3];
            for (int row = 0; row < items.Length; row++)
            {
                var kind = row == 0 ? EquipmentKind.Broom : row == 1 ? EquipmentKind.Ranged : EquipmentKind.Gloves;
                var definition = NewAsset<EquipmentDefinition>(root + "/Equipment/Demo " + kind + ".asset");
                definition.displayName = "Demo " + kind;
                definition.kind = kind;
                definition.scaling = new EquipmentScaling { damagePercent = 1f, attackSpeedPercent = 0.5f };
                definition.completionOffenceBonus = 20f;
                definition.completionDescription = "+20 row offence";
                if (kind == EquipmentKind.Gloves)
                    definition.passiveBonuses.Add(new EquipmentBonus
                    {
                        description = "Full gloves row: +25% damage to both weapons",
                        requiresCompletedRow = true,
                        availability = EquipmentAvailability.WhileInLoadout,
                        targetEquipment = EquipmentKind.Any,
                        damagePercent = 25f
                    });
                EditorUtility.SetDirty(definition);
                var equipment = new GameObject("Demo " + kind + " equipment").AddComponent<RitualEquipment>();
                SetObjectReference(equipment, "definition", definition);
                items[row] = equipment;
            }
            return items;
        }

        [Obsolete]
        private static void AddDemoGridUI(RitualGridManager manager, RitualDemoSettings settings,
            MonoBehaviour template, MonoBehaviour[] originals)
        {
            var bridge = new GameObject("Demo Grid To Combat").AddComponent<RitualDemoGridBridge>();
            bridge.manager = manager;
            bridge.settings = settings;
            bridge.demoEquipment = MakeEquipment(settings);
            RitualDemoUI.EnsureEventSystem();
            Canvas canvas = RitualDemoUI.CreateCanvas("Demo Grid Panels - move panels here if needed");
            var left = RitualDemoUI.CreatePanel(canvas.transform, "Unlimited item palette", new Vector2(0f, 0.5f),
                new Vector2(16f, 0f), new Vector2(320f, 920f), new Color(0.035f, 0.055f, 0.085f, 0.96f));
            RitualDemoUI.CreateText(left.transform, "Palette title", "UNLIMITED ITEMS\nDrag an icon into the grid.",
                new Vector2(18f, -16f), new Vector2(284f, 68f), 22);
            for (int i = 0; i < settings.palette.Length; i++)
            {
                RitualDemoItemEntry entry = settings.palette[i];
                var card = RitualDemoUI.CreatePanel(left.transform, entry.item.displayName,
                    new Vector2(0f, 1f), new Vector2(10f, -100f - i * 96f),
                    new Vector2(300f, 88f), new Color(0.1f, 0.13f, 0.18f));
                GameObject clone = Object.Instantiate(template.gameObject, card.transform);
                clone.name = "Drag " + entry.item.displayName;
                clone.SetActive(false);
                if (clone.GetComponent<RectTransform>() == null)
                    throw new InvalidOperationException("The drag source needs a UI RectTransform.");
                RitualDemoUI.Place(clone, card.transform, new Vector2(0f, 0.5f),
                    new Vector2(8f, 0f), new Vector2(58f, 58f));
                foreach (Text oldText in clone.GetComponentsInChildren<Text>(true)) oldText.text = "";
                bool assigned = false;
                foreach (MonoBehaviour component in clone.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null) continue;
                    assigned |= AssignReferenceByType(component, "GridItemDefinition", entry.item);
                    AssignReferenceByType(component, "RitualGridManager", manager);
                    // Clear a copied TMP label without requiring a new TMP dependency.
                    if (component.GetType().Name.Contains("TextMeshPro"))
                    {
                        var so = new SerializedObject(component);
                        var textProperty = so.FindProperty("m_text");
                        if (textProperty != null) { textProperty.stringValue = ""; so.ApplyModifiedPropertiesWithoutUndo(); }
                    }
                }
                if (!assigned) throw new InvalidOperationException("Cannot assign an item definition to the chosen drag-source template.");
                Image icon = clone.GetComponent<Image>();
                if (icon == null) icon = clone.GetComponentInChildren<Image>(true);
                if (icon != null)
                {
                    icon.sprite = entry.item.icon;
                    icon.color = Color.white;
                    icon.preserveAspect = true;
                    icon.raycastTarget = true;
                }
                clone.SetActive(true);
                RitualDemoUI.CreateText(card.transform, "Name", entry.item.displayName,
                    new Vector2(78f, -5f), new Vector2(212f, 25f), 21);
                RitualDemoUI.CreateText(card.transform, "Effect", entry.description,
                    new Vector2(78f, -31f), new Vector2(212f, 54f), 17);
            }
            foreach (MonoBehaviour source in originals)
                if (source != null && !manager.transform.IsChildOf(source.transform)) source.gameObject.SetActive(false);

            var right = RitualDemoUI.CreatePanel(canvas.transform, "Results and Continue", new Vector2(1f, 0.5f),
                new Vector2(-16f, 0f), new Vector2(390f, 920f), new Color(0.035f, 0.055f, 0.085f, 0.96f));
            bridge.resultsText = RitualDemoUI.CreateText(right.transform, "Results", "Waiting for grid...",
                new Vector2(18f, -18f), new Vector2(354f, 660f), 19);
            bridge.messageText = RitualDemoUI.CreateText(right.transform, "Message", "",
                new Vector2(18f, -700f), new Vector2(354f, 110f), 19);
            bridge.continueButton = RitualDemoUI.CreateButton(right.transform, "Continue", "CONTINUE TO COMBAT",
                new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(354f, 64f));
            Text heading = RitualDemoUI.CreateText(canvas.transform, "Grid instructions",
                "BUILD YOUR SPELL SEQUENCE\nWeapon rows read left to right. Reuse any item as often as it fits.",
                Vector2.zero, new Vector2(1060f, 76f), 24);
            RitualDemoUI.Place(heading.gameObject, canvas.transform, new Vector2(0.5f, 1f),
                new Vector2(-30f, -12f), new Vector2(1060f, 76f));
            heading.alignment = TextAnchor.MiddleCenter;
        }

        private static MonoBehaviour FindPaletteTemplate(Scene scene, MonoBehaviour preferred, Type wantedType = null)
        {
            if (preferred != null && preferred.gameObject.scene == scene && HasItemReference(preferred)) return preferred;
            var candidates = InScene<MonoBehaviour>(scene).Where(HasItemReference).ToArray();
            if (wantedType != null) return candidates.FirstOrDefault(c => c.GetType() == wantedType);
            return candidates.FirstOrDefault(c => c.GetType().Name == "GridItemDragSource") ??
                candidates.FirstOrDefault(c => c is IBeginDragHandler &&
                    (c.GetType().Name.Contains("Source") || c.GetType().Name.Contains("Palette")));
        }

        private static bool HasItemReference(MonoBehaviour component)
        {
            var so = new SerializedObject(component);
            SerializedProperty property = so.GetIterator();
            while (property.NextVisible(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference &&
                    property.type.Contains("GridItemDefinition")) return true;
            return false;
        }

        private static bool AssignReferenceByType(MonoBehaviour component, string typeName, Object value)
        {
            bool found = false;
            var so = new SerializedObject(component);
            SerializedProperty property = so.GetIterator();
            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference ||
                    !property.type.Contains(typeName)) continue;
                property.objectReferenceValue = value;
                found = true;
            }
            if (found) so.ApplyModifiedPropertiesWithoutUndo();
            return found;
        }

        private static IEnumerable<T> InScene<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true))
                .Where(component => component != null);
        }

        private static void DisableUnneededControllers(Scene scene)
        {
            foreach (MonoBehaviour component in InScene<MonoBehaviour>(scene))
            {
                string name = component.GetType().Name;
                if (name == "ColumnAbilityController" || name == "EquipmentAbilityController" || name == "WeaponCaster")
                    component.enabled = false;
            }
        }

        private static T NewAsset<T>(string path) where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SetObjectReference(Object target, string name, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(name);
            if (property == null) throw new InvalidOperationException("Missing serialized field: " + name);
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string name, bool value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(name);
            if (property != null) { property.boolValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void ClearArray(Object target, string name)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(name);
            if (property != null && property.isArray)
            { property.ClearArray(); so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void AddBuildScenes(params string[] paths)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            foreach (string path in paths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct())
            {
                int existing = scenes.FindIndex(scene => scene.path == path);
                if (existing < 0) scenes.Add(new EditorBuildSettingsScene(path, true));
                else scenes[existing].enabled = true;
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem("Ritual Grid/Demo/2 - Add Saved Build To Selected Combat Player")]
        public static void AddReceiver()
        {
            GameObject player = Selection.activeGameObject;
            if (player == null || EditorUtility.IsPersistent(player))
            {
                EditorUtility.DisplayDialog("Select a player", "Select the player ROOT in the open combat scene.", "OK");
                return;
            }
            if (string.IsNullOrEmpty(player.scene.path))
            {
                Debug.LogError("Save the combat scene before adding its receiver.");
                return;
            }
            RitualDemoCombatReceiver receiver = player.GetComponent<RitualDemoCombatReceiver>();
            if (receiver == null) receiver = Undo.AddComponent<RitualDemoCombatReceiver>(player);
            receiver.settings = LatestSettings();
            if (receiver.settings != null)
            {
                receiver.settings.combatScenePath = player.scene.path;
                EditorUtility.SetDirty(receiver.settings);
                AddBuildScenes(receiver.settings.gridScenePath, player.scene.path);
            }
            if (player.GetComponent<RitualDemoMovementLink>() == null)
            {
                var movement = Undo.AddComponent<RitualDemoMovementLink>(player);
                string[] names = { "moveSpeed", "movementSpeed", "walkSpeed", "speed", "MoveSpeed", "Speed" };
                foreach (MonoBehaviour component in player.GetComponents<MonoBehaviour>())
                {
                    if (component == null || component.GetType().Name.StartsWith("RitualDemo")) continue;
                    string typeName = component.GetType().Name.ToLowerInvariant();
                    if (!typeName.Contains("move") && !typeName.Contains("locomotion") &&
                        !typeName.Contains("playercontroller")) continue;
                    var so = new SerializedObject(component);
                    string found = names.FirstOrDefault(name =>
                    {
                        var property = so.FindProperty(name);
                        return property != null && property.propertyType == SerializedPropertyType.Float;
                    });
                    if (found == null) continue;
                    movement.movementScript = component;
                    movement.speedMemberName = found;
                    Debug.Log("Movement link: " + component.GetType().Name + "." + found +
                        ". Verify this is the float used for movement.", player);
                    break;
                }
            }
            EditorUtility.SetDirty(receiver);
            EditorSceneManager.MarkSceneDirty(player.scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log("Combat receiver added. Assign your actual muzzle to Fire Point. " +
                "Check the movement link's script/member. Disable the old firing input if it would also shoot. " +
                "Save this scene, then test starting from the grid.", receiver);
        }

        [MenuItem("Ritual Grid/Demo/3 - Add Handoff Only To Open Grid Scene")]
        [Obsolete]
        public static void AddHandoffOnly()
        {
            var manager = Object.FindFirstObjectByType<RitualGridManager>();
            if (manager == null) { Debug.LogError("Open the working grid scene first."); return; }
            var bridge = Object.FindFirstObjectByType<RitualDemoGridBridge>();
            if (bridge != null && bridge.continueButton != null)
            {
                Selection.activeGameObject = bridge.gameObject;
                Debug.Log("A handoff button already exists. Edit this bridge's Combat Scene Override if needed.", bridge);
                return;
            }
            if (bridge == null) bridge = Undo.AddComponent<RitualDemoGridBridge>(manager.gameObject);
            bridge.manager = manager;
            bridge.settings = LatestSettings();
            Canvas canvas = RitualDemoUI.CreateCanvas("Grid scene handoff button");
            Undo.RegisterCreatedObjectUndo(canvas.gameObject, "Add grid handoff button");
            bridge.continueButton = RitualDemoUI.CreateButton(canvas.transform, "Continue to combat", "CONTINUE TO COMBAT",
                new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(360f, 70f));
            bridge.messageText = RitualDemoUI.CreateText(canvas.transform, "Handoff message", "",
                Vector2.zero, new Vector2(720f, 70f), 22);
            RitualDemoUI.Place(bridge.messageText.gameObject, canvas.transform, new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(720f, 70f));
            RitualDemoUI.EnsureEventSystem();
            EditorUtility.SetDirty(bridge);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Selection.activeGameObject = bridge.gameObject;
            Debug.Log("Handoff added. Set Combat Scene Override on the bridge to your combat scene's name/path. " +
                "Add that scene to the Build Profile; use menu item 2 on the combat player.", bridge);
        }

        private static RitualDemoSettings LatestSettings()
        {
            if (Selection.activeObject is RitualDemoSettings selected) return selected;
            return AssetDatabase.FindAssets("t:RitualDemoSettings")
                .Select(AssetDatabase.GUIDToAssetPath).OrderByDescending(File.GetLastWriteTimeUtc)
                .Select(AssetDatabase.LoadAssetAtPath<RitualDemoSettings>).FirstOrDefault();
        }

        [MenuItem("Ritual Grid/Demo/4 - Build Windows x64 From Enabled Scenes")]
        public static void BuildWindows()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) { Debug.LogError("Add and enable the tutorial, grid and combat scenes first."); return; }
            string output = EditorUtility.SaveFilePanel("Build Windows demo", "", "RitualGridDemo", "exe");
            if (string.IsNullOrEmpty(output)) return;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log("Demo build: " + report.summary.result + " (" + report.summary.totalErrors + " errors)");
            if (report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(output);
        }
    }
}
