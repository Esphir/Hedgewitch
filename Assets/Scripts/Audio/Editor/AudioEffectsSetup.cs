// Creates the mix settings, low health, room reverb and ambience assets and the Ambience bus without touching anything already set
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Hedgewitch.Audio.EditorTools
{
    public static class AudioEffectsSetup
    {
        public const string MixSettingsPath = AudioAssetSetup.Root + "/AudioMixSettings.asset";
        public const string LowHealthPath = AudioAssetSetup.Root + "/LowHealthAudio.asset";
        public const string ReverbFolder = AudioAssetSetup.Root + "/Reverb";
        public const string AmbienceLibraryPath = AudioAssetSetup.LibrariesRoot + "/AmbienceSfx.asset";
        public const string HeartbeatPath = AudioAssetSetup.EventsRoot + "/Player/Player_LowHealthWarning.asset";

        // Starter rooms copied from Unity's built in reverb presets
        private static readonly (string asset, AudioReverbPreset source)[] Rooms =
        {
            ("Reverb_Cave", AudioReverbPreset.Cave),
            ("Reverb_SmallRoom", AudioReverbPreset.Room),
            ("Reverb_StoneRoom", AudioReverbPreset.Stoneroom),
            ("Reverb_Tunnel", AudioReverbPreset.StoneCorridor),
            ("Reverb_Forest", AudioReverbPreset.Forest)
        };

        // Library slot then event name, whether it loops, and how far it carries
        private static readonly (string slot, string eventName, bool loop, float near, float far)[] AmbienceSounds =
        {
            ("Wind", "Ambience_Wind", true, 4f, 25f),
            ("Insects", "Ambience_Insects", true, 3f, 15f),
            ("Stream", "Ambience_Stream", true, 3f, 20f),
            ("Birdsong", "Ambience_Birdsong", false, 4f, 30f)
        };

        public static void EnsureAll(AudioMixer mixer)
        {
            EnsureAmbienceBus(mixer);
            AudioMixSettings settings = EnsureMixSettings();
            EnsureLowHealth(mixer);
            EnsureReverbPresets();
            EnsureAmbience(mixer);
            AssignMixSettingsToSystem(settings);
        }

        public static AudioMixSettings EnsureMixSettings()
        {
            AudioMixSettings settings = AssetDatabase.LoadAssetAtPath<AudioMixSettings>(MixSettingsPath);
            if (settings != null)
            {
                return settings;
            }

            settings = ScriptableObject.CreateInstance<AudioMixSettings>();
            foreach (AudioBus bus in Enum.GetValues(typeof(AudioBus)))
            {
                settings.SetLevel(bus, 0f);
            }

            AssetDatabase.CreateAsset(settings, MixSettingsPath);
            return settings;
        }

        public static LowHealthAudio EnsureLowHealth(AudioMixer mixer)
        {
            SoundEvent heartbeat = AssetDatabase.LoadAssetAtPath<SoundEvent>(HeartbeatPath);
            if (heartbeat == null)
            {
                heartbeat = CreateEvent(HeartbeatPath, mixer, "Player", true, 0f, 1, 0f, 2f, 30f);
                heartbeat.EditorSetEffects(false, 0f);
                EditorUtility.SetDirty(heartbeat);
            }

            // Listed with the witch's other sounds so the engineer finds it in the library
            PlayerSfx player = AudioAssetSetup.LoadLibrary<PlayerSfx>("PlayerSfx");
            if (player != null && !player.HasSlot("LowHealthWarning"))
            {
                player.AddExtraSound("LowHealthWarning", heartbeat);
                EditorUtility.SetDirty(player);
            }

            LowHealthAudio lowHealth = AssetDatabase.LoadAssetAtPath<LowHealthAudio>(LowHealthPath);
            if (lowHealth == null)
            {
                lowHealth = ScriptableObject.CreateInstance<LowHealthAudio>();
                lowHealth.EditorConfigure(0.35f, heartbeat);
                AssetDatabase.CreateAsset(lowHealth, LowHealthPath);
            }

            return lowHealth;
        }

        public static void EnsureReverbPresets()
        {
            AudioAssetSetup.EnsureFolder(ReverbFolder);
            foreach ((string asset, AudioReverbPreset source) in Rooms)
            {
                string path = $"{ReverbFolder}/{asset}.asset";
                if (AssetDatabase.LoadAssetAtPath<ReverbPreset>(path) != null)
                {
                    continue;
                }

                ReverbPreset preset = ScriptableObject.CreateInstance<ReverbPreset>();
                CopyUnityRoom(preset, source);
                AssetDatabase.CreateAsset(preset, path);
            }
        }

        // Reads the numbers Unity uses for one of its built in rooms
        public static void CopyUnityRoom(ReverbPreset preset, AudioReverbPreset source)
        {
            GameObject host = EditorUtility.CreateGameObjectWithHideFlags("Reverb Copy", HideFlags.HideAndDontSave, typeof(AudioReverbZone));
            try
            {
                AudioReverbZone zone = host.GetComponent<AudioReverbZone>();
                zone.reverbPreset = source;
                preset.EditorCopyFrom(zone);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        public static SoundLibrary EnsureAmbience(AudioMixer mixer)
        {
            SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AmbienceLibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(library, AmbienceLibraryPath);
            }

            foreach ((string slot, string eventName, bool loop, float near, float far) in AmbienceSounds)
            {
                if (library.HasSlot(slot))
                {
                    continue;
                }

                string path = $"{AudioAssetSetup.EventsRoot}/Ambience/{eventName}.asset";
                SoundEvent sound = AssetDatabase.LoadAssetAtPath<SoundEvent>(path);
                if (sound == null)
                {
                    sound = loop
                        ? CreateEvent(path, mixer, "Ambience", true, 1f, 4, 0f, near, far)
                        : CreateEvent(path, mixer, "Ambience", false, 1f, 3, 0.5f, near, far, 2f, 0.3f);
                }

                library.AddExtraSound(slot, sound);
                EditorUtility.SetDirty(library);
            }

            return library;
        }

        private static SoundEvent CreateEvent(string path, AudioMixer mixer, string group, bool loop, float blend, int instances, float retrigger, float near, float far, float pitchVariation = 0f, float volumeVariation = 0f)
        {
            AudioAssetSetup.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            SoundEvent sound = ScriptableObject.CreateInstance<SoundEvent>();
            AssetDatabase.CreateAsset(sound, path);

            SerializedObject data = new SerializedObject(sound);
            data.FindProperty("output").objectReferenceValue = AudioAssetSetup.FindGroup(mixer, group) ?? AudioAssetSetup.FindGroup(mixer, "SFX");
            data.FindProperty("spatialBlend").floatValue = blend;
            data.FindProperty("loop").boolValue = loop;
            data.FindProperty("maxInstances").intValue = instances;
            data.FindProperty("minRetriggerInterval").floatValue = retrigger;
            data.FindProperty("minDistance").floatValue = near;
            data.FindProperty("maxDistance").floatValue = far;
            data.FindProperty("pitchVariation").floatValue = pitchVariation;
            data.FindProperty("volumeVariation").floatValue = volumeVariation;
            data.ApplyModifiedPropertiesWithoutUndo();
            return sound;
        }

        private static void AssignMixSettingsToSystem(AudioMixSettings settings)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(AudioAssetSetup.SystemPrefabPath) == null)
            {
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(AudioAssetSetup.SystemPrefabPath);
            try
            {
                AudioManager manager = contents.GetComponent<AudioManager>();
                SerializedObject data = new SerializedObject(manager);
                SerializedProperty property = data.FindProperty("mixSettings");
                if (property.objectReferenceValue == null)
                {
                    property.objectReferenceValue = settings;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(contents, AudioAssetSetup.SystemPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // Adds the Ambience group under Master with an exposed AmbienceVolume to a mixer made before it existed
        public static void EnsureAmbienceBus(AudioMixer mixer)
        {
            if (mixer == null || AudioAssetSetup.FindGroup(mixer, "Ambience") != null)
            {
                return;
            }

            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Assembly editor = typeof(Editor).Assembly;
            Type controllerType = editor.GetType("UnityEditor.Audio.AudioMixerController", true);
            Type groupType = editor.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
            Type pathType = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
            Type parameterPathBase = editor.GetType("UnityEditor.Audio.AudioParameterPath", true);
            object controller = mixer;

            object master = controllerType.GetProperty("masterGroup", all).GetValue(controller);
            object group = controllerType.GetMethod("CreateNewGroup", all).Invoke(controller, new object[] { "Ambience", false });
            controllerType.GetMethod("AddChildToParent", all).Invoke(controller, new[] { group, master });

            // Show it in the mixer window's view too
            PropertyInfo viewsProperty = controllerType.GetProperty("views", all);
            Array views = viewsProperty?.GetValue(controller) as Array;
            PropertyInfo groupId = groupType.GetProperty("groupID", all);
            if (views != null && views.Length > 0 && groupId != null)
            {
                object view = views.GetValue(0);
                FieldInfo guidsField = view.GetType().GetField("guids", all);
                List<GUID> guids = new List<GUID>((GUID[])guidsField.GetValue(view)) { (GUID)groupId.GetValue(group) };
                guidsField.SetValue(view, guids.ToArray());
                views.SetValue(view, 0);
                viewsProperty.SetValue(controller, views);
            }

            GUID volume = (GUID)groupType.GetMethod("GetGUIDForVolume", all).Invoke(group, null);
            ConstructorInfo makePath = pathType.GetConstructor(all, null, new[] { groupType, typeof(GUID) }, null);
            controllerType.GetMethod("AddExposedParameter", all, null, new[] { parameterPathBase }, null).Invoke(controller, new[] { makePath.Invoke(new[] { group, (object)volume }) });

            PropertyInfo exposedProperty = controllerType.GetProperty("exposedParameters", all);
            Array exposed = (Array)exposedProperty.GetValue(controller);
            Type exposedType = exposed.GetType().GetElementType();
            FieldInfo guidField = exposedType.GetField("guid", all);
            FieldInfo nameField = exposedType.GetField("name", all);
            for (int i = 0; i < exposed.Length; i++)
            {
                object entry = exposed.GetValue(i);
                if ((GUID)guidField.GetValue(entry) == volume)
                {
                    nameField.SetValue(entry, AudioVolume.ParameterName(AudioBus.Ambience));
                    exposed.SetValue(entry, i);
                }
            }

            exposedProperty.SetValue(controller, exposed);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            Debug.Log("[Audio] Added the Ambience bus to the mixer.");
        }
    }
}
