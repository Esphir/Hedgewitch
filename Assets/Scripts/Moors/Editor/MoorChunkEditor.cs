// Chunk inspector that explains each setting and flags anything that would break the moor
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    [CustomEditor(typeof(MoorChunk))]
    public class MoorChunkEditor : Editor
    {
        private static readonly GUIContent[] RoleNames =
        {
            new GUIContent("Ordinary moor", "Fills the open moor. Most chunks are this."),
            new GUIContent("Start", "Where the player arrives. Needs a PlayerSpawn."),
            new GUIContent("End", "The way out. Needs an Exit.")
        };

        public override void OnInspectorGUI()
        {
            MoorChunk chunk = (MoorChunk)target;
            serializedObject.Update();

            EditorGUILayout.HelpBox("One square piece of moor. The generator lays these side by side to make a level.", MessageType.None);

            SerializedProperty role = serializedObject.FindProperty("role");
            role.enumValueIndex = EditorGUILayout.Popup(new GUIContent("Chunk Type", "What this chunk is used for."), role.enumValueIndex, RoleNames);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("allowRotation"), new GUIContent("Can Be Turned", "Lets the generator turn this chunk in quarter turns for variety. Turn it off if the chunk only makes sense one way round."));

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("size"), new GUIContent("Size (m)", "Every chunk must be the same size, so this is fixed."));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("seamWidth"), new GUIContent("Flat Edge Strip (m)", "How wide the flat strip round the edge is."));
            }

            serializedObject.ApplyModifiedProperties();

            DrawChunkListEntry(chunk);
            DrawChecks(chunk);
        }

        // How often this chunk turns up, edited straight on the chunk list
        private static void DrawChunkListEntry(MoorChunk chunk)
        {
            MoorChunk prefab = MoorChunkTools.PrefabAssetOf(chunk);
            ChunkDatabase database = MoorChunkTools.Database;
            if (prefab == null || database == null)
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("In The Level", EditorStyles.boldLabel);
            ChunkDatabase.Entry entry = MoorChunkTools.EntryFor(database, prefab);
            if (entry == null)
            {
                EditorGUILayout.HelpBox("This chunk is not in the chunk list, so the generator never uses it.", MessageType.Warning);
                if (GUILayout.Button("Add To Chunk List"))
                {
                    MoorChunkTools.AddToDatabase(database, prefab, 1f, 0);
                }

                return;
            }

            EditorGUI.BeginChangeCheck();
            float weight = EditorGUILayout.Slider(new GUIContent("How Often", "Compared with the other chunks of the same type. 2 turns up twice as often as 1. 0 means never."), entry.weight, 0f, 5f);
            int limit = EditorGUILayout.IntField(new GUIContent("Most Per Level", "The most copies in one moor. 0 means no limit."), entry.maxPerLevel);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(database, "Change Chunk Frequency");
                entry.weight = weight;
                entry.maxPerLevel = Mathf.Max(0, limit);
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }

            if (entry.weight <= 0f)
            {
                EditorGUILayout.HelpBox("How Often is 0, so this chunk never appears.", MessageType.Info);
            }
        }

        private static void DrawChecks(MoorChunk chunk)
        {
            List<(string message, MessageType type, GameObject select)> problems = new List<(string, MessageType, GameObject)>();
            bool open = PrefabStageUtility.GetPrefabStage(chunk.gameObject) != null;

            if (chunk.Role == ChunkRole.Start && chunk.PlayerSpawn == null)
            {
                problems.Add(("Start chunks need a PlayerSpawn so the player knows where to appear.", MessageType.Error, null));
            }

            if (chunk.Role == ChunkRole.End && chunk.Exit == null)
            {
                problems.Add(("End chunks need an Exit so the player can leave.", MessageType.Error, null));
            }

            if (chunk.Role != ChunkRole.Start && chunk.PlayerSpawn != null)
            {
                problems.Add(("Only Start chunks use a PlayerSpawn. This one is ignored.", MessageType.Warning, chunk.PlayerSpawn.gameObject));
            }

            if (chunk.Role != ChunkRole.End && chunk.Exit != null)
            {
                problems.Add(("Only End chunks should have an Exit. Players could leave early here.", MessageType.Warning, chunk.Exit.gameObject));
            }

            if (chunk.GetComponent<MoorGround>() == null)
            {
                problems.Add(("This chunk has no Moor Ground, so its hills cannot be edited.", MessageType.Warning, null));
            }

            // Bounds are only real when the chunk is open or placed in a scene
            if (open || chunk.gameObject.scene.IsValid())
            {
                foreach (GameObject thing in MoorChunkTools.ThingsInEdgeStrip(chunk))
                {
                    problems.Add(($"{thing.name} sticks into the flat edge strip and may poke into the next chunk.", MessageType.Warning, thing));
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Checks", EditorStyles.boldLabel);
            if (problems.Count == 0)
            {
                EditorGUILayout.HelpBox("Everything looks good.", MessageType.Info);
            }

            foreach ((string message, MessageType type, GameObject select) in problems)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(message, type);
                    if (select != null && GUILayout.Button("Select", GUILayout.Width(60f), GUILayout.Height(38f)))
                    {
                        Selection.activeGameObject = select;
                        EditorGUIUtility.PingObject(select);
                    }
                }
            }

            if (!open)
            {
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (chunk.Role == ChunkRole.Start && chunk.PlayerSpawn == null && GUILayout.Button("Add Player Spawn"))
                {
                    Selection.activeTransform = MoorChunkTools.AddPlayerSpawn(chunk);
                }

                if (chunk.Role == ChunkRole.End && chunk.Exit == null && GUILayout.Button("Add Exit"))
                {
                    Selection.activeGameObject = MoorChunkTools.AddExit(chunk).gameObject;
                }
            }
        }
    }
}
