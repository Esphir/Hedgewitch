// Inspector buttons to roll a new moor in the editor or during play
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    [CustomEditor(typeof(MoorGenerator))]
    public class MoorGeneratorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            MoorGenerator generator = (MoorGenerator)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Layout", EditorStyles.boldLabel);
            if (generator.GeneratedRoot != null)
            {
                EditorGUILayout.HelpBox($"Seed {generator.LastSeed}: start {generator.StartCell}, exit {generator.EndCell}", MessageType.None);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate New Moor"))
                {
                    generator.Generate(System.Environment.TickCount);
                    MarkDirty(generator);
                }

                using (new EditorGUI.DisabledScope(generator.GeneratedRoot == null))
                {
                    if (GUILayout.Button("Regenerate Same Seed"))
                    {
                        generator.Generate(generator.LastSeed);
                        MarkDirty(generator);
                    }
                }

                if (GUILayout.Button("Clear"))
                {
                    generator.Clear();
                    MarkDirty(generator);
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("A moor generated here is only a preview. Play mode always builds a fresh one.", MessageType.Info);
            }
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
