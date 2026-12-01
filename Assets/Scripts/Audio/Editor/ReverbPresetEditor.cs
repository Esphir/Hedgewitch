// Reverb preset inspector with a way to start from one of Unity's built in rooms
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Audio.EditorTools
{
    [CustomEditor(typeof(ReverbPreset))]
    [CanEditMultipleObjects]
    public class ReverbPresetEditor : Editor
    {
        private AudioReverbPreset startFrom = AudioReverbPreset.Cave;

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("The room sound a Reverb Area gives every sound inside it. Start from a built in room, then tune it. Changes are heard live while playing.", MessageType.None);
            DrawDefaultInspector();

            if (targets.Length != 1)
            {
                return;
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                startFrom = (AudioReverbPreset)EditorGUILayout.EnumPopup("Built In Room", startFrom);
                using (new EditorGUI.DisabledScope(startFrom == AudioReverbPreset.User || startFrom == AudioReverbPreset.Off))
                {
                    if (GUILayout.Button("Copy", GUILayout.Width(60f)))
                    {
                        ReverbPreset preset = (ReverbPreset)target;
                        Undo.RecordObject(preset, "Copy Built In Room");
                        AudioEffectsSetup.CopyUnityRoom(preset, startFrom);
                        EditorUtility.SetDirty(preset);
                    }
                }
            }
        }
    }
}
