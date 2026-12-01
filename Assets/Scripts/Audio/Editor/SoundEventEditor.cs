// Inspector for sound events with buttons to audition them in or out of play mode
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Audio.EditorTools
{
    [CustomEditor(typeof(SoundEvent))]
    [CanEditMultipleObjects]
    public class SoundEventEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            SoundEvent sound = (SoundEvent)target;

            if (targets.Length != 1)
            {
                EditorGUILayout.HelpBox($"Editing {targets.Length} sounds at once. A changed value is set on all of them.", MessageType.None);
                DrawDefaultInspector();
                return;
            }

            EditorGUILayout.LabelField("Event name", sound.EventName, EditorStyles.boldLabel);

            if (!sound.HasClips)
            {
                EditorGUILayout.HelpBox("No clips yet. Drag AudioClips into Clips below. Until then this event plays nothing.", MessageType.Warning);
            }

            if (sound.Output == null)
            {
                EditorGUILayout.HelpBox("No mixer group set so this sound skips the mixer volumes.", MessageType.Info);
            }

            DrawDefaultInspector();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!sound.HasClips))
                {
                    if (GUILayout.Button("▶ Preview", GUILayout.Height(26)))
                    {
                        SoundPreview.Play(sound);
                    }
                }

                if (GUILayout.Button("■ Stop", GUILayout.Height(26)))
                {
                    SoundPreview.Stop();
                }
            }
        }

        private void OnDisable()
        {
            SoundPreview.Stop();
        }
    }
}
