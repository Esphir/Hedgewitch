// Where Audio Studio keeps each project's audio assets, editable under Project Settings > Audio Studio
using UnityEditor;
using UnityEngine;

namespace AudioStudio.EditorTools
{
    [FilePath("ProjectSettings/AudioStudioSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    public class AudioStudioProjectSettings : ScriptableSingleton<AudioStudioProjectSettings>
    {
        [Tooltip("Folder for sound events, libraries, mix settings and reverb rooms.")]
        public string settingsFolder = "Assets/Settings/Audio";

        [Tooltip("The project's audio mixer. Set Up makes one here if it is missing.")]
        public string mixerPath = "Assets/Settings/Audio/AudioStudioMixer.mixer";

        [Tooltip("The prefab with the AudioManager, MusicManager and listener that every scene needs.")]
        public string systemPrefabPath = "Assets/Prefabs/Audio/AudioSystem.prefab";

        [Tooltip("Folder the audio clips are imported into. New clips here get sensible import settings.")]
        public string clipFolder = "Assets/Audio";

        public void SaveSettings()
        {
            Save(true);
        }
    }

    // Short names for the paths every tool needs
    public static class AudioStudioPaths
    {
        public static string Root => Clean(AudioStudioProjectSettings.instance.settingsFolder);

        public static string MixerPath => Clean(AudioStudioProjectSettings.instance.mixerPath);

        public static string SystemPrefabPath => Clean(AudioStudioProjectSettings.instance.systemPrefabPath);

        public static string ClipFolder => Clean(AudioStudioProjectSettings.instance.clipFolder);

        public static string EventsRoot => Root + "/Events";

        public static string LibrariesRoot => Root + "/Libraries";

        public static string MixSettingsPath => Root + "/AudioMixSettings.asset";

        public static string LowHealthPath => Root + "/LowHealthAudio.asset";

        public static string ReverbFolder => Root + "/Reverb";

        public static string AmbienceLibraryPath => LibrariesRoot + "/AmbienceSfx.asset";

        private static string Clean(string path)
        {
            return (path ?? "").Replace('\\', '/').TrimEnd('/');
        }
    }

    internal static class AudioStudioSettingsProvider
    {
        [SettingsProvider]
        public static SettingsProvider Create()
        {
            return new SettingsProvider("Project/Audio Studio", SettingsScope.Project)
            {
                label = "Audio Studio",
                guiHandler = _ =>
                {
                    AudioStudioProjectSettings settings = AudioStudioProjectSettings.instance;
                    SerializedObject data = new SerializedObject(settings);
                    EditorGUILayout.HelpBox("Where this project keeps its audio. Change these before running Tools > Audio Studio > Set Up Audio Studio in a new project.", MessageType.None);
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(data.FindProperty("settingsFolder"));
                    EditorGUILayout.PropertyField(data.FindProperty("mixerPath"));
                    EditorGUILayout.PropertyField(data.FindProperty("systemPrefabPath"));
                    EditorGUILayout.PropertyField(data.FindProperty("clipFolder"));
                    if (EditorGUI.EndChangeCheck())
                    {
                        data.ApplyModifiedPropertiesWithoutUndo();
                        settings.SaveSettings();
                    }
                },
                keywords = new[] { "audio", "sound", "mixer", "music" }
            };
        }
    }
}
