// Edit mode tests for sound creation, import defaults, play mode tuning and the Audio Studio window using a throwaway folder
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using AudioStudio;
using AudioStudio.EditorTools;

namespace AudioStudio.EditorTools.Tests
{
    public class AudioStudioEditorTests
    {
        private const string TempFolder = "Assets/__AudioEditorTestTemp";

        private const string TestLibraryName = "ZzAudioTestLibrary";

        private static string TempEventPath => AudioStudioPaths.EventsRoot + "/ZzStudioTest_Event.asset";

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(TempFolder);
            AssetDatabase.DeleteAsset($"{AudioStudioPaths.EventsRoot}/{TestLibraryName}");
            AssetDatabase.DeleteAsset(TempEventPath);
        }

        private static SoundLibrary MakeLibraryAsset()
        {
            AssetDatabase.CreateFolder("Assets", TempFolder.Substring("Assets/".Length));
            SoundLibrary library = ScriptableObject.CreateInstance<SoundLibrary>();
            AssetDatabase.CreateAsset(library, $"{TempFolder}/{TestLibraryName}.asset");
            return library;
        }

        [Test]
        public void CreateSoundMakesAnEventAndAddsItToTheLibrary()
        {
            SoundLibrary library = MakeLibraryAsset();
            UnityEngine.Audio.AudioMixerGroup ui = AudioStudioSetup.FindGroup(
                AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(AudioStudioPaths.MixerPath), "UI");
            if (ui == null)
            {
                Assert.Ignore("This project's mixer has no UI bus.");
            }

            SoundEvent created = SoundLibraryTools.CreateSound(library, "Button Click", ui, false, out string error);

            Assert.IsNull(error);
            Assert.IsNotNull(created);
            Assert.AreEqual($"{AudioStudioPaths.EventsRoot}/{TestLibraryName}/{TestLibraryName}_Button_Click.asset", AssetDatabase.GetAssetPath(created));
            Assert.AreSame(created, library.Find("Button_Click"));
            Assert.AreSame(ui, created.Output);
            Assert.AreEqual(0f, created.SpatialBlend, "UI sounds should be flat");
        }

        [Test]
        public void CreateSoundRejectsBlankAndDuplicateNames()
        {
            SoundLibrary library = MakeLibraryAsset();
            Assert.IsNotNull(SoundLibraryTools.CreateSound(library, "Wind", null, true, out _));

            Assert.IsNull(SoundLibraryTools.CreateSound(library, "  ", null, false, out string blank));
            Assert.IsNull(SoundLibraryTools.CreateSound(library, "wind", null, false, out string duplicate));
            StringAssert.Contains("name", blank);
            StringAssert.Contains("already has", duplicate);
            Assert.AreEqual(1, library.ExtraSounds.Count);
        }

        [Test]
        public void NameProblemsFlagsBlankAndRepeatedNames()
        {
            SoundLibrary library = MakeLibraryAsset();
            library.AddExtraSound("Rain", null);
            library.AddExtraSound("rain", null);
            library.AddExtraSound("", null);

            Assert.AreEqual(2, SoundLibraryTools.NameProblems(library).Count);
        }

        private static string WriteWav(string fileName)
        {
            Directory.CreateDirectory(TempFolder);
            string path = $"{TempFolder}/{fileName}";

            const int sampleRate = 22050;
            const int samples = sampleRate / 10;
            using (BinaryWriter writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + samples * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(samples * 2);
                for (int i = 0; i < samples; i++)
                {
                    writer.Write((short)(Mathf.Sin(i * 0.1f) * 8000f));
                }
            }

            AssetDatabase.ImportAsset(path);
            return path;
        }

        [Test]
        public void OnlyTheClipFolderGetsDefaults()
        {
            string clips = AudioStudioPaths.ClipFolder;
            Assert.IsTrue(AudioImportDefaults.IsInAudioFolder($"{clips}/SFX/Gun_Shoot.wav"));
            Assert.IsTrue(AudioImportDefaults.IsInAudioFolder($"{clips.ToLowerInvariant()}/x.ogg"), "folder case should not matter");
            Assert.IsFalse(AudioImportDefaults.IsInAudioFolder($"{clips}Other/x.wav"), "a folder that only starts the same is not the clip folder");
            Assert.IsFalse(AudioImportDefaults.IsInAudioFolder("Assets/__SomewhereElse/x.wav"));
        }

        [Test]
        public void MusicStreamsAndEffectsDecompressOnLoad()
        {
            string path = WriteWav("clip.wav");
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);

            AudioImportDefaults.ApplyDefaults(importer, $"{AudioStudioPaths.ClipFolder}/Music/Level_Explore.wav");
            Assert.AreEqual(AudioClipLoadType.Streaming, importer.defaultSampleSettings.loadType);

            AudioImportDefaults.ApplyDefaults(importer, $"{AudioStudioPaths.ClipFolder}/Weapons/Gun_Shoot.wav");
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, importer.defaultSampleSettings.loadType);
        }

        [Test]
        public void ClipsOutsideTheAudioFolderKeepUnityDefaults()
        {
            string path = WriteWav("music_outside.wav");
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreNotEqual(AudioClipLoadType.Streaming, importer.defaultSampleSettings.loadType);
        }

        [Test]
        public void ChangesMadeWhilePlayingCanBeUndone()
        {
            AudioStudioSetup.EnsureFolder(AudioStudioPaths.EventsRoot);
            SoundEvent sound = ScriptableObject.CreateInstance<SoundEvent>();
            AssetDatabase.CreateAsset(sound, TempEventPath);
            sound.EditorSetVolume(0.9f);
            EditorUtility.SetDirty(sound);
            AssetDatabase.SaveAssets();

            AudioLiveTuning.TakeSnapshot();
            sound.EditorSetVolume(0.25f);
            var changed = AudioLiveTuning.ChangedSinceSnapshot();
            CollectionAssert.Contains(changed, sound);

            AudioLiveTuning.UndoChanges(changed);
            Assert.AreEqual(0.9f, sound.Volume, 0.001f);
        }

        [Test]
        public void MusicChangesMadeWhilePlayingCanBeUndone()
        {
            GameObject system = AssetDatabase.LoadAssetAtPath<GameObject>(AudioStudioPaths.SystemPrefabPath);
            MusicManager music = system != null ? system.GetComponent<MusicManager>() : null;
            Assert.IsNotNull(music, "the AudioSystem prefab should have a music manager");

            SerializedObject data = new SerializedObject(music);
            SerializedProperty fade = data.FindProperty("fadeTime");
            float before = fade.floatValue;
            try
            {
                AudioLiveTuning.TakeSnapshot();
                fade.floatValue = before + 2f;
                data.ApplyModifiedPropertiesWithoutUndo();
                var changed = AudioLiveTuning.ChangedSinceSnapshot();
                CollectionAssert.Contains(changed, music, "music settings should count as tuned audio");

                AudioLiveTuning.UndoChanges(changed);
                data.Update();
                Assert.AreEqual(before, data.FindProperty("fadeTime").floatValue, 0.001f);
            }
            finally
            {
                data.Update();
                data.FindProperty("fadeTime").floatValue = before;
                data.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        [Test]
        public void TheAudioStudioOpensAndCloses()
        {
            AudioStudioWindow window = ScriptableObject.CreateInstance<AudioStudioWindow>();
            Assert.DoesNotThrow(() => Object.DestroyImmediate(window));
        }

        [Test]
        public void ANewBusIsAddedToTheMixerWithItsOwnVolume()
        {
            AssetDatabase.CreateFolder("Assets", TempFolder.Substring("Assets/".Length));
            string path = $"{TempFolder}/ZzTestMixer.mixer";
            UnityEngine.Audio.AudioMixer mixer = AudioMixerTools.CreateMixer(path, new[] { ("Music", "Master"), ("SFX", "Master"), ("Footsteps", "SFX") });

            Assert.IsNotNull(AudioMixerTools.FindGroup(mixer, "Footsteps"));
            Assert.IsTrue(mixer.GetFloat("MasterVolume", out _));
            Assert.IsTrue(mixer.GetFloat("FootstepsVolume", out _));
            CollectionAssert.Contains(AudioMixerTools.ReadHierarchy(mixer), ("Footsteps", "SFX"));

            AudioMixerTools.EnsureGroup(mixer, "Rain", "Music");
            Assert.IsTrue(mixer.GetFloat("RainVolume", out _), "an added bus gets an exposed volume");
            CollectionAssert.Contains(AudioMixerTools.ReadHierarchy(mixer), ("Rain", "Music"));
        }
    }
}
