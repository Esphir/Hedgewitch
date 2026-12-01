// Edit mode tests that the Audio Studio's assets exist and are wired and that play mode tuning can be kept or undone
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Hedgewitch.Audio.EditorTools;

namespace Hedgewitch.Audio.Editor.Tests
{
    public class AudioStudioTests
    {
        private const string TempEventPath = AudioAssetSetup.EventsRoot + "/ZzStudioTest_Event.asset";

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(TempEventPath);
        }

        [Test]
        public void SetupMakesTheMixLowHealthReverbAndAmbienceAssets()
        {
            AudioMixSettings settings = AssetDatabase.LoadAssetAtPath<AudioMixSettings>(AudioEffectsSetup.MixSettingsPath);
            Assert.IsNotNull(settings, "run Tools > Hedgewitch > Audio > Set Up Audio Assets");
            GameObject system = AssetDatabase.LoadAssetAtPath<GameObject>(AudioAssetSetup.SystemPrefabPath);
            Assert.AreSame(settings, new SerializedObject(system.GetComponent<AudioManager>()).FindProperty("mixSettings").objectReferenceValue, "the AudioSystem prefab should use the mix settings");

            LowHealthAudio lowHealth = AssetDatabase.LoadAssetAtPath<LowHealthAudio>(AudioEffectsSetup.LowHealthPath);
            Assert.IsNotNull(lowHealth);
            Assert.IsNotNull(lowHealth.Overlay, "low health needs a warning sound");
            Assert.IsTrue(lowHealth.Overlay.Loop);
            Assert.IsFalse(lowHealth.Overlay.CanBeMuffled, "the warning sound must not muffle itself");
            Assert.AreEqual(0f, lowHealth.Overlay.SpatialBlend, "the warning sound is heard in the head, not in the world");

            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            Component playerAudio = player.GetComponents<Component>().First(c => c != null && c.GetType().Name == "PlayerAudio");
            Assert.AreSame(lowHealth, new SerializedObject(playerAudio).FindProperty("lowHealth").objectReferenceValue, "the player should drive low health");

            ReverbPreset cave = AssetDatabase.LoadAssetAtPath<ReverbPreset>($"{AudioEffectsSetup.ReverbFolder}/Reverb_Cave.asset");
            Assert.IsNotNull(cave);
            Assert.AreEqual(2.91f, cave.decayTime, 0.05f, "the cave should start from Unity's cave room");
            Assert.GreaterOrEqual(AssetDatabase.FindAssets("t:ReverbPreset", new[] { AudioEffectsSetup.ReverbFolder }).Length, 5);

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioAssetSetup.MixerPath);
            AudioMixerGroup ambience = AudioAssetSetup.FindGroup(mixer, "Ambience");
            Assert.IsNotNull(ambience, "the mixer should have an Ambience bus");
            Assert.IsTrue(mixer.GetFloat(AudioVolume.ParameterName(AudioBus.Ambience), out _), "players need an Ambience volume");

            SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AudioEffectsSetup.AmbienceLibraryPath);
            foreach (string slot in new[] { "Wind", "Insects", "Stream", "Birdsong" })
            {
                SoundEvent sound = library.Find(slot);
                Assert.IsNotNull(sound, $"ambience is missing {slot}");
                Assert.AreSame(ambience, sound.Output, $"{slot} should play through the Ambience bus");
            }

            Assert.IsTrue(library.Find("Wind").Loop);
            Assert.IsFalse(library.Find("Birdsong").Loop, "birdsong is an occasional sound");
        }

        [Test]
        public void TheSoundListShowsEveryLibraryAndItsSounds()
        {
            var catalog = AudioCatalog.Build();
            foreach (string guid in AssetDatabase.FindAssets("t:SfxLibrary"))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsTrue(catalog.Any(g => g.Name == name), $"{name} is missing from the Audio Studio");
            }

            AudioCatalog.Group player = catalog.First(g => g.Name == "PlayerSfx");
            Assert.IsTrue(player.Entries.Any(e => e.Slot == "Footsteps"));
            Assert.IsTrue(player.Entries.Any(e => e.Slot == "LowHealthWarning"));
            Assert.IsTrue(AudioCatalog.Matches(player, player.Entries.First(e => e.Slot == "Footsteps"), "foot"));
            Assert.IsFalse(AudioCatalog.Matches(player, player.Entries.First(e => e.Slot == "Footsteps"), "birdsong"));
        }

        [Test]
        public void ChangesMadeWhilePlayingCanBeUndone()
        {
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
        public void TheAudioStudioOpensAndCloses()
        {
            AudioStudioWindow window = ScriptableObject.CreateInstance<AudioStudioWindow>();
            Assert.DoesNotThrow(() => Object.DestroyImmediate(window));
        }
    }
}
