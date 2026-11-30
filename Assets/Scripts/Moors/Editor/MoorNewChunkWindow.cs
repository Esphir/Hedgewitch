// A small window that makes a new moor chunk ready to decorate and adds it to the chunk list
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    public class MoorNewChunkWindow : EditorWindow
    {
        private static readonly string[] RoleNames = { "Ordinary moor", "Start (where the player arrives)", "End (the way out)" };
        private static readonly string[] GroundNames = { "Flat ground", "Gentle hills", "Copy of another chunk" };

        private string chunkName = "MoorNewChunk";
        private ChunkRole role = ChunkRole.Moor;
        private MoorChunkTools.StartingGround start = MoorChunkTools.StartingGround.GentleHills;
        private int copyIndex;
        private float weight = 1f;
        private int maxPerLevel;

        [MenuItem("Tools/Hedgewitch/Moors/New Moor Chunk...", false, 60)]
        public static void Open()
        {
            MoorNewChunkWindow window = GetWindow<MoorNewChunkWindow>(true, "New Moor Chunk");
            window.minSize = new Vector2(380f, 300f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Makes a new 40 m chunk with the flat edges already done, adds it to the chunk list and opens it so you can shape and decorate it.", MessageType.Info);
            EditorGUILayout.Space();

            chunkName = EditorGUILayout.TextField(new GUIContent("Name", "The file name of the new chunk, such as MoorFoxDen."), chunkName);
            role = (ChunkRole)EditorGUILayout.Popup(new GUIContent("Chunk Type", "Most chunks are ordinary moor."), (int)role, RoleNames);
            start = (MoorChunkTools.StartingGround)EditorGUILayout.Popup(new GUIContent("Start From", "What the new chunk begins as."), (int)start, GroundNames);

            MoorChunk[] chunks = MoorChunkTools.AllChunkPrefabs().OrderBy(c => c.name).ToArray();
            MoorChunk copyFrom = null;
            if (start == MoorChunkTools.StartingGround.CopyOfAnotherChunk)
            {
                if (chunks.Length == 0)
                {
                    EditorGUILayout.HelpBox("There are no chunks to copy yet.", MessageType.Warning);
                }
                else
                {
                    copyIndex = Mathf.Clamp(copyIndex, 0, chunks.Length - 1);
                    copyIndex = EditorGUILayout.Popup(new GUIContent("Copy Of", "Starts as an exact copy, including all its rocks and buildings."), copyIndex, chunks.Select(c => c.name).ToArray());
                    copyFrom = chunks[copyIndex];
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("In The Level", EditorStyles.boldLabel);
            weight = EditorGUILayout.Slider(new GUIContent("How Often", "Compared with other chunks of the same type. 2 turns up twice as often as 1."), weight, 0.1f, 5f);
            maxPerLevel = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Most Per Level", "The most copies in one moor. 0 means no limit."), maxPerLevel));

            string path = MoorChunkTools.PathFor(chunkName);
            bool taken = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            if (taken)
            {
                EditorGUILayout.HelpBox($"There is already a chunk called {MoorChunkTools.SafeName(chunkName)}. Pick another name.", MessageType.Error);
            }

            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(taken || (start == MoorChunkTools.StartingGround.CopyOfAnotherChunk && copyFrom == null)))
            {
                if (GUILayout.Button("Create And Open", GUILayout.Height(32f)))
                {
                    string made = MoorChunkTools.CreateChunk(chunkName, role, start, copyFrom, weight, maxPerLevel);
                    AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<GameObject>(made));
                    Close();
                }
            }
        }
    }
}
