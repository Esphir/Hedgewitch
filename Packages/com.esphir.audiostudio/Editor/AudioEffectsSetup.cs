// Creates the mix settings, low health, room reverb and ambience assets and keeps the mixer's buses in step without touching anything already set
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace AudioStudio.EditorTools
{
    public static class AudioEffectsSetup
    {
        public static string MixSettingsPath => AudioStudioPaths.MixSettingsPath;

        public static string LowHealthPath => AudioStudioPaths.LowHealthPath;

        public static string ReverbFolder => AudioStudioPaths.ReverbFolder;

        public static string AmbienceLibraryPath => AudioStudioPaths.AmbienceLibraryPath;

        public static string HeartbeatPath => AudioStudioPaths.EventsRoot + "/Player/Player_LowHealthWarning.asset";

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
            AudioMixSettings settings = EnsureMixSettings();
            SyncBuses(settings, mixer);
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

            AudioStudioSetup.EnsureFolder(AudioStudioPaths.Root);
            settings = ScriptableObject.CreateInstance<AudioMixSettings>();

            // A project that already has a mixer keeps its buses, a new one starts with the defaults
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioStudioPaths.MixerPath);
            if (mixer == null)
            {
                foreach ((string name, string parent) in AudioMixSettings.DefaultBuses)
                {
                    settings.AddBus(name, parent);
                }
            }

            AssetDatabase.CreateAsset(settings, MixSettingsPath);
            SyncBuses(settings, mixer);
            return settings;
        }

        // Every bus the mixer has is listed in the settings and every listed bus exists in the mixer
        public static void SyncBuses(AudioMixSettings settings, AudioMixer mixer)
        {
            if (settings == null)
            {
                return;
            }

            bool changed = !settings.HasBus(AudioMixSettings.MasterBus);
            settings.AddBus(AudioMixSettings.MasterBus, "");
            foreach ((string name, string parent) in AudioMixerTools.ReadHierarchy(mixer))
            {
                if (!settings.HasBus(name))
                {
                    settings.AddBus(name, parent);
                    changed = true;
                }
            }

            if (mixer != null)
            {
                foreach (AudioMixSettings.Bus bus in settings.Buses)
                {
                    if (bus.name != AudioMixSettings.MasterBus && AudioMixerTools.FindGroup(mixer, bus.name) == null)
                    {
                        AudioMixerTools.EnsureGroup(mixer, bus.name, bus.parent);
                        Debug.Log($"[Audio] Added the {bus.name} bus to the mixer.");
                    }
                }
            }

            if (changed)
            {
                EditorUtility.SetDirty(settings);
            }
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
            AudioStudioSetup.EnsureFolder(ReverbFolder);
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

                string path = $"{AudioStudioSetup.EventsRoot}/Ambience/{eventName}.asset";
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
            AudioStudioSetup.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            SoundEvent sound = ScriptableObject.CreateInstance<SoundEvent>();
            AssetDatabase.CreateAsset(sound, path);

            SerializedObject data = new SerializedObject(sound);
            data.FindProperty("output").objectReferenceValue = AudioStudioSetup.FindGroup(mixer, group) ?? AudioStudioSetup.FindGroup(mixer, "SFX");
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
            if (AssetDatabase.LoadAssetAtPath<GameObject>(AudioStudioSetup.SystemPrefabPath) == null)
            {
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(AudioStudioSetup.SystemPrefabPath);
            try
            {
                AudioManager manager = contents.GetComponent<AudioManager>();
                SerializedObject data = new SerializedObject(manager);
                SerializedProperty property = data.FindProperty("mixSettings");
                if (property.objectReferenceValue == null)
                {
                    property.objectReferenceValue = settings;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(contents, AudioStudioSetup.SystemPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
