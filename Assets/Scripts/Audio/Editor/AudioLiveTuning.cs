// Remembers every audio setting when play starts and asks whether to keep what was tuned while playing
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Audio.EditorTools
{
    [InitializeOnLoad]
    public static class AudioLiveTuning
    {
        public enum AfterPlay
        {
            Ask,
            AlwaysKeep,
            AlwaysUndo
        }

        private const string ChoiceKey = "Hedgewitch.Audio.LiveTuning.AfterPlay";
        private const string SnapshotKey = "Hedgewitch.Audio.LiveTuning.Snapshot";
        private static readonly Dictionary<string, string> snapshot = new Dictionary<string, string>();

        // Entering play mode reloads scripts, so the snapshot is kept in the editor session rather than in memory
        [System.Serializable]
        private class Stored
        {
            public List<string> paths = new List<string>();
            public List<string> values = new List<string>();
        }

        static AudioLiveTuning()
        {
            EditorApplication.playModeStateChanged += HandlePlayMode;
        }

        public static AfterPlay Choice
        {
            get => (AfterPlay)EditorPrefs.GetInt(ChoiceKey, (int)AfterPlay.Ask);
            set => EditorPrefs.SetInt(ChoiceKey, (int)value);
        }

        // Every asset the Audio Studio edits
        public static IEnumerable<Object> TunableAssets()
        {
            foreach (string filter in new[] { "t:SoundEvent", "t:AudioMixSettings", "t:LowHealthAudio", "t:ReverbPreset" })
            {
                foreach (string guid in AssetDatabase.FindAssets(filter))
                {
                    Object asset = AssetDatabase.LoadAssetAtPath<Object>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null)
                    {
                        yield return asset;
                    }
                }
            }
        }

        private static void HandlePlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                TakeSnapshot();
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                Review();
            }
        }

        public static void TakeSnapshot()
        {
            snapshot.Clear();
            Stored stored = new Stored();
            foreach (Object asset in TunableAssets())
            {
                string path = AssetDatabase.GetAssetPath(asset);
                string json = EditorJsonUtility.ToJson(asset);
                snapshot[path] = json;
                stored.paths.Add(path);
                stored.values.Add(json);
            }

            SessionState.SetString(SnapshotKey, JsonUtility.ToJson(stored));
        }

        private static void LoadSnapshot()
        {
            if (snapshot.Count > 0)
            {
                return;
            }

            Stored stored = JsonUtility.FromJson<Stored>(SessionState.GetString(SnapshotKey, "{}"));
            for (int i = 0; stored?.paths != null && i < stored.paths.Count && i < stored.values.Count; i++)
            {
                snapshot[stored.paths[i]] = stored.values[i];
            }
        }

        private static void ForgetSnapshot()
        {
            snapshot.Clear();
            SessionState.EraseString(SnapshotKey);
        }

        // Assets whose settings differ from when play started
        public static List<Object> ChangedSinceSnapshot()
        {
            LoadSnapshot();
            List<Object> changed = new List<Object>();
            foreach (KeyValuePair<string, string> entry in snapshot)
            {
                Object asset = AssetDatabase.LoadAssetAtPath<Object>(entry.Key);
                if (asset != null && EditorJsonUtility.ToJson(asset) != entry.Value)
                {
                    changed.Add(asset);
                }
            }

            return changed;
        }

        public static void UndoChanges(List<Object> changed)
        {
            LoadSnapshot();
            foreach (Object asset in changed)
            {
                if (snapshot.TryGetValue(AssetDatabase.GetAssetPath(asset), out string json))
                {
                    EditorJsonUtility.FromJsonOverwrite(json, asset);
                    EditorUtility.SetDirty(asset);
                }
            }

            AssetDatabase.SaveAssets();
        }

        private static void Review()
        {
            LoadSnapshot();
            if (snapshot.Count == 0 || Application.isBatchMode)
            {
                ForgetSnapshot();
                return;
            }

            List<Object> changed = ChangedSinceSnapshot();
            if (changed.Count > 0)
            {
                bool keep = Choice == AfterPlay.AlwaysKeep
                    || (Choice == AfterPlay.Ask && EditorUtility.DisplayDialog(
                        "Audio changes made while playing",
                        $"You changed {changed.Count} audio setting{(changed.Count == 1 ? "" : "s")} while playing, such as {changed[0].name}. Keep them?",
                        "Keep", "Undo Them"));

                if (keep)
                {
                    AssetDatabase.SaveAssets();
                }
                else
                {
                    UndoChanges(changed);
                }
            }

            ForgetSnapshot();
        }
    }
}
