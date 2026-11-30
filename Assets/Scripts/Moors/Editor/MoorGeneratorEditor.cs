// Generator inspector in plain words with checks for common mistakes and buttons to preview a moor
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    [CustomEditor(typeof(MoorGenerator))]
    public class MoorGeneratorEditor : Editor
    {
        private static bool showAdvanced;

        public override void OnInspectorGUI()
        {
            MoorGenerator generator = (MoorGenerator)target;
            serializedObject.Update();

            EditorGUILayout.HelpBox("Builds a new moor out of chunk pieces every time you press Play. Change the settings below, then use Preview to see the result without playing.", MessageType.Info);

            DrawSize();
            DrawStartAndExit();
            DrawVariety();
            DrawSeed(generator);
            DrawPieces();
            DrawAdvanced();
            serializedObject.ApplyModifiedProperties();

            DrawProblems(generator);
            DrawPreview(generator);
            DrawChunkButtons();
        }

        private void DrawSize()
        {
            Header("Moor Size");
            SerializedProperty width = serializedObject.FindProperty("width");
            SerializedProperty depth = serializedObject.FindProperty("depth");
            width.intValue = EditorGUILayout.IntSlider(new GUIContent("Chunks Across", "How many chunks wide the moor is."), width.intValue, 2, 12);
            depth.intValue = EditorGUILayout.IntSlider(new GUIContent("Chunks Deep", "How many chunks deep the moor is."), depth.intValue, 2, 12);
            float size = serializedObject.FindProperty("chunkSize").floatValue;
            EditorGUILayout.LabelField(" ", $"{width.intValue * depth.intValue} chunks, {width.intValue * size:F0} m by {depth.intValue * size:F0} m", EditorStyles.miniLabel);
        }

        private void DrawStartAndExit()
        {
            Header("Start And Exit");
            SerializedProperty distance = serializedObject.FindProperty("minExitDistance");
            int farthest = serializedObject.FindProperty("width").intValue + serializedObject.FindProperty("depth").intValue - 2;
            distance.intValue = EditorGUILayout.IntSlider(new GUIContent("Exit Distance", "The exit is always at least this many chunk steps from the start. The start is always on the edge of the moor."), distance.intValue, 1, Mathf.Max(1, farthest));
            EditorGUILayout.LabelField(" ", $"Exit at least {distance.intValue} chunks from the start (the most this size allows is about {farthest})", EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawVariety()
        {
            Header("Variety");
            SerializedProperty repeat = serializedObject.FindProperty("repeatPenalty");
            repeat.floatValue = EditorGUILayout.Slider(new GUIContent("Same Chunk Side By Side", "0 means the same chunk almost never sits next to itself. 1 means it may as often as chance allows."), repeat.floatValue, 0f, 1f);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(" ", GUILayout.Width(EditorGUIUtility.labelWidth - 4f));
                EditorGUILayout.LabelField("Rarely", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField("Freely", new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight }, GUILayout.Width(60f));
                GUILayout.Space(56f);
            }

            EditorGUILayout.PropertyField(serializedObject.FindProperty("allowRotation"), new GUIContent("Turn Chunks", "Turns chunks in quarter turns so the same chunk looks different. Chunks can opt out with Can Be Turned."));
        }

        private void DrawSeed(MoorGenerator generator)
        {
            Header("Same Moor Every Time");
            SerializedProperty fixedSeed = serializedObject.FindProperty("useFixedSeed");
            SerializedProperty seed = serializedObject.FindProperty("seed");
            EditorGUILayout.PropertyField(fixedSeed, new GUIContent("Use Seed", "On: Play always builds the same moor from the seed number. Off: a new moor every time."));
            using (new EditorGUI.DisabledScope(!fixedSeed.boolValue))
            {
                EditorGUILayout.PropertyField(seed, new GUIContent("Seed", "Any number. The same number always gives the same moor."));
            }

            using (new EditorGUI.DisabledScope(generator.GeneratedRoot == null))
            {
                if (GUILayout.Button(new GUIContent("Keep The Moor I'm Looking At", "Saves the seed of the current preview so Play builds exactly this moor.")))
                {
                    fixedSeed.boolValue = true;
                    seed.intValue = generator.LastSeed;
                }
            }
        }

        private void DrawPieces()
        {
            Header("Pieces");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("database"), new GUIContent("Chunk List", "The list of chunks the moor is built from and how often each turns up."));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("mountainPrefab"), new GUIContent("Mountains", "The mountain ring placed round the moor. Open it and use the terrain tools to sculpt it."));
        }

        private void DrawAdvanced()
        {
            EditorGUILayout.Space();
            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Advanced", true);
            if (!showAdvanced)
            {
                return;
            }

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("chunkSize"), new GUIContent("Chunk Size (m)", "Must match the size of every chunk."));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("mountains"), new GUIContent("Mountain Profile", "Used to build mountains in code when there is no mountain prefab or it is the wrong size. Also sets the boundary wall height."));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("generateOnAwake"), new GUIContent("Build On Play"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("buildNavMesh"), new GUIContent("Build Enemy Paths", "Bakes the NavMesh so enemies can walk the moor."));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("movePlayerToStart"), new GUIContent("Move Player To Start"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("playerStartMarker"), new GUIContent("Respawn Point", "Moved onto the start chunk's PlayerSpawn."));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("scatterPoints"), new GUIContent("Spread Out Points", "Each is moved to a different chunk away from the start, such as enemy spawn points."), true);
            EditorGUI.indentLevel--;
        }

        private void DrawProblems(MoorGenerator generator)
        {
            List<(string message, MessageType type)> problems = new List<(string, MessageType)>();
            ChunkDatabase database = (ChunkDatabase)serializedObject.FindProperty("database").objectReferenceValue;
            MoorMountainRing ring = (MoorMountainRing)serializedObject.FindProperty("mountainPrefab").objectReferenceValue;
            float chunkSize = serializedObject.FindProperty("chunkSize").floatValue;
            int width = generator.Width;
            int depth = generator.Depth;

            if (database == null)
            {
                problems.Add(("Pick a Chunk List under Pieces or the moor cannot be built.", MessageType.Error));
            }
            else
            {
                if (!database.HasAny(ChunkRole.Start))
                {
                    problems.Add(("The chunk list has no Start chunk. Make one with New Moor Chunk.", MessageType.Error));
                }

                if (!database.HasAny(ChunkRole.End))
                {
                    problems.Add(("The chunk list has no End chunk. Make one with New Moor Chunk.", MessageType.Error));
                }

                if (!database.HasAny(ChunkRole.Moor))
                {
                    problems.Add(("The chunk list has no ordinary moor chunks.", MessageType.Error));
                }

                foreach (ChunkDatabase.Entry entry in database.Chunks.Where(e => e != null && e.prefab != null && !Mathf.Approximately(e.prefab.Size, chunkSize)))
                {
                    problems.Add(($"{entry.prefab.name} is {entry.prefab.Size} m but the moor uses {chunkSize} m chunks.", MessageType.Error));
                }

                if (database.Chunks.Any(e => e == null || e.prefab == null))
                {
                    problems.Add(("The chunk list has an empty slot. Select the Chunk List and remove it.", MessageType.Warning));
                }

                IEnumerable<string> missing = MoorChunkTools.AllChunkPrefabs().Where(c => MoorChunkTools.EntryFor(database, c) == null).Select(c => c.name);
                if (missing.Any())
                {
                    problems.Add(($"These chunks are not in the chunk list so they never appear: {string.Join(", ", missing)}. Select one and press Add To Chunk List.", MessageType.Info));
                }
            }

            if (ring == null)
            {
                problems.Add(("No mountain prefab, so the mountains are built in code and cannot be sculpted.", MessageType.Info));
            }
            else if (!ring.Fits(width * chunkSize, depth * chunkSize))
            {
                problems.Add(($"The mountains were made for a {ring.MoorSize.x:F0} by {ring.MoorSize.y:F0} m moor but this one is {width * chunkSize:F0} by {depth * chunkSize:F0} m. Press Make Mountains For This Size.", MessageType.Warning));
            }

            if (Quaternion.Angle(generator.transform.rotation, Quaternion.identity) > 0.1f)
            {
                problems.Add(("Keep the generator unrotated or the mountains will not line up.", MessageType.Warning));
            }

            EditorGUILayout.Space();
            Header("Checks");
            if (problems.Count == 0)
            {
                EditorGUILayout.HelpBox("Everything looks good.", MessageType.Info);
            }

            foreach ((string message, MessageType type) in problems)
            {
                EditorGUILayout.HelpBox(message, type);
            }

            if (ring != null && !ring.Fits(width * chunkSize, depth * chunkSize) && GUILayout.Button("Make Mountains For This Size"))
            {
                MoorMountainRing made = MoorMountainBaker.EnsureForSize(width * chunkSize, depth * chunkSize);
                serializedObject.Update();
                serializedObject.FindProperty("mountainPrefab").objectReferenceValue = made;
                serializedObject.ApplyModifiedProperties();
            }
        }

        private void DrawPreview(MoorGenerator generator)
        {
            EditorGUILayout.Space();
            Header("Preview");
            if (generator.GeneratedRoot != null)
            {
                EditorGUILayout.LabelField(" ", $"Seed {generator.LastSeed}, start chunk {generator.StartCell}, exit chunk {generator.EndCell}", EditorStyles.miniLabel);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("New Moor", "Builds a different random moor."), GUILayout.Height(28f)))
                {
                    generator.Generate(System.Environment.TickCount);
                    MarkDirty(generator);
                }

                using (new EditorGUI.DisabledScope(generator.GeneratedRoot == null))
                {
                    if (GUILayout.Button(new GUIContent("Rebuild Same Moor", "Builds the same moor again, handy after editing a chunk."), GUILayout.Height(28f)))
                    {
                        generator.Generate(generator.LastSeed);
                        MarkDirty(generator);
                    }
                }

                if (GUILayout.Button(new GUIContent("Clear", "Removes the preview."), GUILayout.Height(28f)))
                {
                    generator.Clear();
                    MarkDirty(generator);
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.LabelField("A preview is never saved. Play always builds its own moor.", EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawChunkButtons()
        {
            EditorGUILayout.Space();
            Header("Chunks");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("New Moor Chunk...", "Makes a new chunk ready to shape and decorate.")))
                {
                    MoorNewChunkWindow.Open();
                }

                if (GUILayout.Button(new GUIContent("Show Chunks Folder", "Shows the chunk prefabs in the Project window. Double click one to edit it.")))
                {
                    Object folder = AssetDatabase.LoadAssetAtPath<Object>(MoorChunkBuilder.ChunkFolder);
                    EditorUtility.FocusProjectWindow();
                    Selection.activeObject = folder;
                    EditorGUIUtility.PingObject(folder);
                }

                if (GUILayout.Button(new GUIContent("Open Mountains", "Opens the mountain prefab to sculpt it with the terrain tools.")))
                {
                    MoorMountainRing ring = (MoorMountainRing)serializedObject.FindProperty("mountainPrefab").objectReferenceValue;
                    if (ring != null)
                    {
                        AssetDatabase.OpenAsset(ring.gameObject);
                    }
                }
            }
        }

        private static void Header(string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private static void MarkDirty(MoorGenerator generator)
        {
            if (!Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
            }
        }
    }
}
