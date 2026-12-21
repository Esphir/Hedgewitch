// Sets up Audio Studio in any project: the mixer, mix settings, music library, AudioSystem prefab and effect assets, safe to rerun
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace AudioStudio.EditorTools
{
    // How a new sound event starts out when setup or a game's own setup makes it
    public struct SoundEventSpec
    {
        public string Name;
        public string Group;
        public float Blend;
        public bool Loop;
        public int Instances;
        public float Retrigger;
        public float Pitch;
        public float PitchVariation;
        public float VolumeVariation;

        public SoundEventSpec(string name, string group, float blend, int instances, float retrigger, bool loop = false)
        {
            Name = name;
            Group = group;
            Blend = blend;
            Instances = instances;
            Retrigger = retrigger;
            Loop = loop;
            Pitch = 0f;
            PitchVariation = 0f;
            VolumeVariation = 0f;
        }

        public SoundEventSpec Varied(float pitchVariation, float volumeVariation)
        {
            PitchVariation = pitchVariation;
            VolumeVariation = volumeVariation;
            return this;
        }

        public SoundEventSpec Shifted(float semitones)
        {
            Pitch = semitones;
            return this;
        }
    }

    public static class AudioStudioSetup
    {
        public static string Root => AudioStudioPaths.Root;

        public static string MixerPath => AudioStudioPaths.MixerPath;

        public static string SystemPrefabPath => AudioStudioPaths.SystemPrefabPath;

        public static string EventsRoot => AudioStudioPaths.EventsRoot;

        public static string LibrariesRoot => AudioStudioPaths.LibrariesRoot;

        private static readonly (string field, SoundEventSpec spec)[] MusicSlots =
        {
            ("titleTrack", new SoundEventSpec("Music_Title", "Music", 0f, 1, 0f, true)),
            ("homeTrack", new SoundEventSpec("Music_Home", "Music", 0f, 1, 0f, true)),
            ("levelIntro", new SoundEventSpec("Music_LevelIntro", "Music", 0f, 1, 0f, false)),
            ("levelExplore", new SoundEventSpec("Music_LevelExplore", "Music", 0f, 1, 0f, true)),
            ("levelFight", new SoundEventSpec("Music_LevelFight", "Music", 0f, 1, 0f, true))
        };

        [MenuItem("Tools/Audio Studio/Set Up Audio Studio", false, 20)]
        public static void SetUpAll()
        {
            EnsureFolder(Root);
            AudioMixSettings settings = AudioEffectsSetup.EnsureMixSettings();
            AudioMixer mixer = EnsureMixer();
            AudioEffectsSetup.SyncBuses(settings, mixer);
            EnsureLibrary(typeof(MusicLibrary), "MusicLibrary", MusicSlots, mixer);
            EnsureSystemPrefab(mixer);
            AudioEffectsSetup.EnsureAll(mixer);
            AssetDatabase.SaveAssets();
            Debug.Log("[Audio] Audio Studio is set up.");
        }

        // Adds any missing music events such as a new track slot and leaves the rest alone
        public static MusicLibrary EnsureMusicLibrary()
        {
            MusicLibrary library = (MusicLibrary)EnsureLibrary(typeof(MusicLibrary), "MusicLibrary", MusicSlots, EnsureMixer());
            AssetDatabase.SaveAssets();
            return library;
        }

        public static T LoadLibrary<T>(string assetName) where T : SfxLibrary
        {
            return AssetDatabase.LoadAssetAtPath<T>($"{LibrariesRoot}/{assetName}.asset");
        }

        // Creates the library if missing and fills its empty slots without touching anything already set
        public static SfxLibrary EnsureLibrary(Type type, string assetName, (string field, SoundEventSpec spec)[] slots, AudioMixer mixer)
        {
            EnsureFolder(LibrariesRoot);
            string libraryPath = $"{LibrariesRoot}/{assetName}.asset";
            SfxLibrary library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(libraryPath);
            if (library == null)
            {
                library = (SfxLibrary)ScriptableObject.CreateInstance(type);
                AssetDatabase.CreateAsset(library, libraryPath);
            }

            SerializedObject data = new SerializedObject(library);
            foreach ((string field, SoundEventSpec spec) in slots)
            {
                SerializedProperty slot = data.FindProperty(field);
                if (slot != null && slot.objectReferenceValue == null)
                {
                    slot.objectReferenceValue = EnsureEvent(spec, mixer);
                }
            }

            data.ApplyModifiedPropertiesWithoutUndo();
            return library;
        }

        // Events live in a folder named after the part of their name before the first underscore
        public static SoundEvent EnsureEvent(SoundEventSpec spec, AudioMixer mixer)
        {
            int split = spec.Name.IndexOf('_');
            string category = split > 0 ? spec.Name.Substring(0, split) : "Misc";
            string folder = $"{EventsRoot}/{category}";
            string path = $"{folder}/{spec.Name}.asset";

            SoundEvent existing = AssetDatabase.LoadAssetAtPath<SoundEvent>(path);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(folder);
            SoundEvent sound = ScriptableObject.CreateInstance<SoundEvent>();
            AssetDatabase.CreateAsset(sound, path);

            SerializedObject data = new SerializedObject(sound);
            data.FindProperty("output").objectReferenceValue = FindGroup(mixer, spec.Group);
            data.FindProperty("spatialBlend").floatValue = spec.Blend;
            data.FindProperty("loop").boolValue = spec.Loop;
            data.FindProperty("maxInstances").intValue = spec.Instances;
            data.FindProperty("minRetriggerInterval").floatValue = spec.Retrigger;
            data.FindProperty("pitchOffset").floatValue = spec.Pitch;
            data.FindProperty("pitchVariation").floatValue = spec.PitchVariation;
            data.FindProperty("volumeVariation").floatValue = spec.VolumeVariation;
            data.ApplyModifiedPropertiesWithoutUndo();
            return sound;
        }

        public static AudioMixerGroup FindGroup(AudioMixer mixer, string groupName)
        {
            return AudioMixerTools.FindGroup(mixer, groupName);
        }

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        // The project's mixer, made from the buses in the mix settings when there is none yet
        public static AudioMixer EnsureMixer()
        {
            AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(System.IO.Path.GetDirectoryName(MixerPath));
            AudioMixSettings settings = AudioEffectsSetup.EnsureMixSettings();
            var buses = new System.Collections.Generic.List<(string, string)>();
            foreach (AudioMixSettings.Bus bus in settings.Buses)
            {
                buses.Add((bus.name, bus.parent));
            }

            return AudioMixerTools.CreateMixer(MixerPath, buses);
        }

        public static GameObject EnsureSystemPrefab(AudioMixer mixer)
        {
            EnsureFolder(System.IO.Path.GetDirectoryName(SystemPrefabPath));

            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(SystemPrefabPath) != null;
            GameObject contents = exists ? PrefabUtility.LoadPrefabContents(SystemPrefabPath) : new GameObject("AudioSystem");

            try
            {
                AudioManager manager = GetOrAdd<AudioManager>(contents);
                SerializedObject managerData = new SerializedObject(manager);
                if (managerData.FindProperty("mixer").objectReferenceValue == null)
                {
                    managerData.FindProperty("mixer").objectReferenceValue = mixer;
                    managerData.ApplyModifiedPropertiesWithoutUndo();
                }

                MusicManager music = GetOrAdd<MusicManager>(contents);
                SerializedObject musicData = new SerializedObject(music);
                if (musicData.FindProperty("library").objectReferenceValue == null)
                {
                    musicData.FindProperty("library").objectReferenceValue = LoadLibrary<MusicLibrary>("MusicLibrary");
                    musicData.ApplyModifiedPropertiesWithoutUndo();
                }

                Transform listener = contents.transform.Find("Listener");
                if (listener == null)
                {
                    listener = new GameObject("Listener").transform;
                    listener.SetParent(contents.transform, false);
                }

                GetOrAdd<AudioListener>(listener.gameObject);
                GetOrAdd<AudioListenerAnchor>(listener.gameObject);

                return PrefabUtility.SaveAsPrefabAsset(contents, SystemPrefabPath);
            }
            finally
            {
                if (exists)
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(contents);
                }
            }
        }

        public static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T found = target.GetComponent<T>();
            return found != null ? found : target.AddComponent<T>();
        }
    }
}
