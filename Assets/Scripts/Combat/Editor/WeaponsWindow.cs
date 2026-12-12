// One window where the designer tunes the broom musket gloves and dash and keeps changes made while playing
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Combat.EditorTools
{
    public class WeaponsWindow : EditorWindow
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";

        private enum Tab
        {
            Broom,
            Musket,
            Gloves,
            Dash
        }

        private static readonly string[] TabNames = { "Broom", "Musket", "Gloves", "Dash" };

        // Live objects changed this play session and the saved object each one copies back to
        private static readonly Dictionary<Object, Object> LiveEdits = new Dictionary<Object, Object>();

        private readonly Dictionary<Object, UnityEditor.Editor> editors = new Dictionary<Object, UnityEditor.Editor>();
        private Tab tab;
        private Vector2 scroll;
        private bool showBroomSettings;

        [MenuItem("Tools/Hedgewitch/Weapons", false, 0)]
        public static void Open()
        {
            WeaponsWindow window = GetWindow<WeaponsWindow>();
            window.titleContent = new GUIContent("Weapons");
            window.minSize = new Vector2(420f, 360f);
            window.Show();
        }

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged -= OfferToKeep;
            EditorApplication.playModeStateChanged += OfferToKeep;
        }

        private void OnDisable()
        {
            foreach (UnityEditor.Editor editor in editors.Values)
            {
                if (editor != null)
                {
                    DestroyImmediate(editor);
                }
            }

            editors.Clear();
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(4f);
            tab = (Tab)GUILayout.Toolbar((int)tab, TabNames, GUILayout.Height(26f));
            EditorGUILayout.HelpBox(Application.isPlaying
                ? "Playing: changes apply straight away. When you stop you are asked whether to keep them."
                : "Changes here are saved to the weapon prefabs and assets.", MessageType.None);

            WeaponInventory belt = FindBelt();
            if (belt == null)
            {
                EditorGUILayout.HelpBox($"No player with a weapon belt found. Open a scene with the player or check {PlayerPrefabPath}.", MessageType.Warning);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            switch (tab)
            {
                case Tab.Broom:
                    DrawBroom(belt.GetComponentInChildren<BroomWeapon>(true));
                    break;
                case Tab.Musket:
                    DrawMusket(belt.GetComponentInChildren<MusketWeapon>(true));
                    break;
                case Tab.Gloves:
                    DrawGloves(belt.GetComponentInChildren<GlovesItem>(true));
                    break;
                case Tab.Dash:
                    DrawTarget(belt.GetComponentInChildren<PlayerDash>(true), "Dash", "The regular dash, the broom ride and the broom sweep.");
                    break;
            }

            EditorGUILayout.EndScrollView();

            if (Application.isPlaying && LiveEdits.Count > 0)
            {
                EditorGUILayout.Space();
                if (GUILayout.Button($"Keep {LiveEdits.Count} changed {(LiveEdits.Count == 1 ? "part" : "parts")} now", GUILayout.Height(26f)))
                {
                    KeepLiveEdits();
                }
            }
        }

        private void DrawBroom(BroomWeapon broom)
        {
            if (broom == null)
            {
                EditorGUILayout.HelpBox("The player has no broom.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Attacks", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Left click sweeps, right click stabs, and holding left click spins once the Spin Charge Time is up. Each attack is a list of swings that chain when pressed again.", MessageType.None);
            DrawEditor(broom.Moveset, null);

            EditorGUILayout.Space();
            showBroomSettings = EditorGUILayout.Foldout(showBroomSettings, "Hit area and look", true);
            if (showBroomSettings)
            {
                DrawTarget(broom, null, null);
            }
        }

        private void DrawMusket(MusketWeapon musket)
        {
            if (musket == null)
            {
                EditorGUILayout.HelpBox("The player has no musket.", MessageType.Warning);
                return;
            }

            DrawTarget(musket, null, "Long Shot, Lob, Spray and Charged each have their own damage, range and reload. Charged is held to stretch a line and let go to hit every enemy on it.");
        }

        private void DrawGloves(GlovesItem gloves)
        {
            if (gloves == null)
            {
                EditorGUILayout.HelpBox("The player has no gloves on the belt yet.", MessageType.Warning);
                return;
            }

            EditorGUILayout.HelpBox("The gloves are a utility item with no attack. Upgrades from the Ritual Grid will give them abilities such as a shield, deflect or grip.", MessageType.Info);
            DrawTarget(gloves, null, null);
        }

        // Draws the Inspector of whatever the change should go to
        private void DrawTarget(Object component, string heading, string help)
        {
            if (component == null)
            {
                EditorGUILayout.HelpBox($"The player has no {heading ?? "part"} to tune.", MessageType.Warning);
                return;
            }

            if (!string.IsNullOrEmpty(heading))
            {
                EditorGUILayout.LabelField(heading, EditorStyles.boldLabel);
            }

            if (!string.IsNullOrEmpty(help))
            {
                EditorGUILayout.HelpBox(help, MessageType.None);
            }

            Object target = EditTarget(component);
            DrawEditor(target, target);
        }

        private void DrawEditor(Object target, Object saveTarget)
        {
            if (target == null)
            {
                return;
            }

            if (!editors.TryGetValue(target, out UnityEditor.Editor editor) || editor == null)
            {
                editor = UnityEditor.Editor.CreateEditor(target);
                editors[target] = editor;
            }

            EditorGUI.BeginChangeCheck();
            editor.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck())
            {
                NoteEdit(saveTarget ?? target);
                Save(saveTarget ?? target);
            }
        }

        // Live object while playing or the weapon prefab it came from when not
        private static T EditTarget<T>(T component) where T : Object
        {
            if (Application.isPlaying)
            {
                return component;
            }

            T source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(component);
            return source != null ? source : component;
        }

        private static WeaponInventory FindBelt()
        {
            if (Application.isPlaying)
            {
                WeaponInventory live = FindAnyObjectByType<WeaponInventory>();
                if (live != null)
                {
                    return live;
                }
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            return prefab != null ? prefab.GetComponent<WeaponInventory>() : null;
        }

        private static void NoteEdit(Object target)
        {
            if (!Application.isPlaying || target == null || EditorUtility.IsPersistent(target))
            {
                return;
            }

            Object source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(target);
            LiveEdits[target] = source;
        }

        private static void Save(Object target)
        {
            if (target == null || !EditorUtility.IsPersistent(target))
            {
                return;
            }

            EditorUtility.SetDirty(target);
            if (target is Component part && PrefabUtility.IsPartOfPrefabAsset(part))
            {
                PrefabUtility.SavePrefabAsset(part.transform.root.gameObject);
            }
            else
            {
                AssetDatabase.SaveAssetIfDirty(target);
            }
        }

        private static void OfferToKeep(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingPlayMode || LiveEdits.Count == 0)
            {
                return;
            }

            bool keep = EditorUtility.DisplayDialog(
                "Keep weapon changes?",
                $"You changed {LiveEdits.Count} weapon {(LiveEdits.Count == 1 ? "part" : "parts")} while playing. Keep the new numbers?",
                "Keep",
                "Throw away");

            if (keep)
            {
                KeepLiveEdits();
            }

            LiveEdits.Clear();
        }

        private static void KeepLiveEdits()
        {
            int kept = 0;
            foreach (KeyValuePair<Object, Object> edit in LiveEdits)
            {
                if (edit.Key != null && edit.Value != null)
                {
                    CopyValues(edit.Key, edit.Value);
                    kept++;
                }
            }

            LiveEdits.Clear();
            Debug.Log($"[Weapons] Kept changes to {kept} weapon {(kept == 1 ? "part" : "parts")}.");
        }

        // Copies numbers and switches but never object links which would point at scene objects
        public static void CopyValues(Object from, Object to)
        {
            SerializedObject source = new SerializedObject(from);
            SerializedObject destination = new SerializedObject(to);
            SerializedProperty property = source.GetIterator();
            bool enter = true;
            while (property.Next(enter))
            {
                enter = property.propertyType == SerializedPropertyType.Generic;

                // Unity's own fields such as the name and enabled tick stay as they are
                if (property.depth == 0 && property.name.StartsWith("m_"))
                {
                    enter = false;
                    continue;
                }

                if (property.propertyType == SerializedPropertyType.ObjectReference
                    || property.propertyType == SerializedPropertyType.ExposedReference || property.propertyType == SerializedPropertyType.ManagedReference)
                {
                    continue;
                }

                if (!enter)
                {
                    destination.CopyFromSerializedProperty(property);
                }
            }

            destination.ApplyModifiedProperties();
            Save(to);
        }
    }
}
