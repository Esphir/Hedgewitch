// Edit mode tests that Hedgewitch's audio assets are set up and wired on top of the Audio Studio package
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Hedgewitch.Audio.EditorTools;
using AudioStudio;
using AudioStudio.EditorTools;

namespace Hedgewitch.Audio.Editor.Tests
{
    public class AudioStudioTests
    {
        [Test]
        public void SetupMakesTheMixLowHealthReverbAndAmbienceAssets()
        {
            AudioMixSettings settings = AssetDatabase.LoadAssetAtPath<AudioMixSettings>(AudioStudioPaths.MixSettingsPath);
            Assert.IsNotNull(settings, "run Tools > Hedgewitch > Audio > Set Up Audio Assets");
            GameObject system = AssetDatabase.LoadAssetAtPath<GameObject>(AudioStudioPaths.SystemPrefabPath);
            Assert.AreSame(settings, new SerializedObject(system.GetComponent<AudioManager>()).FindProperty("mixSettings").objectReferenceValue, "the AudioSystem prefab should use the mix settings");

            LowHealthAudio lowHealth = AssetDatabase.LoadAssetAtPath<LowHealthAudio>(AudioStudioPaths.LowHealthPath);
            Assert.IsNotNull(lowHealth);
            Assert.IsNotNull(lowHealth.Overlay, "low health needs a warning sound");
            Assert.IsTrue(lowHealth.Overlay.Loop);
            Assert.IsFalse(lowHealth.Overlay.CanBeMuffled, "the warning sound must not muffle itself");
            Assert.AreEqual(0f, lowHealth.Overlay.SpatialBlend, "the warning sound is heard in the head, not in the world");

            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            Component playerAudio = player.GetComponents<Component>().First(c => c != null && c.GetType().Name == "PlayerAudio");
            Assert.AreSame(lowHealth, new SerializedObject(playerAudio).FindProperty("lowHealth").objectReferenceValue, "the player should drive low health");

            ReverbPreset cave = AssetDatabase.LoadAssetAtPath<ReverbPreset>($"{AudioStudioPaths.ReverbFolder}/Reverb_Cave.asset");
            Assert.IsNotNull(cave);
            Assert.AreEqual(2.91f, cave.decayTime, 0.05f, "the cave should start from Unity's cave room");
            Assert.GreaterOrEqual(AssetDatabase.FindAssets("t:ReverbPreset", new[] { AudioStudioPaths.ReverbFolder }).Length, 5);

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioStudioPaths.MixerPath);
            AudioMixerGroup ambience = AudioStudioSetup.FindGroup(mixer, "Ambience");
            Assert.IsNotNull(ambience, "the mixer should have an Ambience bus");
            Assert.IsTrue(mixer.GetFloat(AudioVolume.ParameterName("Ambience"), out _), "players need an Ambience volume");

            SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AudioStudioPaths.AmbienceLibraryPath);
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
        public void EveryBusHasAnExposedMixerVolume()
        {
            AudioMixSettings settings = AssetDatabase.LoadAssetAtPath<AudioMixSettings>(AudioStudioPaths.MixSettingsPath);
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioStudioPaths.MixerPath);
            CollectionAssert.IsSubsetOf(new[] { "Master", "Music", "SFX", "Player", "Weapons", "Enemies", "UI", "VO", "Ambience" }, settings.Buses.Select(b => b.name).ToArray(), "Hedgewitch's buses should all be listed");
            Assert.AreEqual("SFX", settings.ParentOf("Weapons"));
            foreach (AudioMixSettings.Bus bus in settings.Buses)
            {
                Assert.IsTrue(mixer.GetFloat(AudioVolume.ParameterName(bus.name), out _), $"{bus.name} has no exposed volume");
            }
        }

        [Test]
        public void ValidatorFindsEveryLibraryAndEvent()
        {
            AudioValidator.Report report = AudioValidator.Run();
            Assert.GreaterOrEqual(report.LibraryCount, 6);
            Assert.GreaterOrEqual(report.EventCount, 24);
            Assert.IsFalse(report.Issues.Exists(i => i.Severity == AudioValidator.Severity.Unassigned), "a library slot is empty");
            Assert.IsFalse(report.Issues.Exists(i => i.Severity == AudioValidator.Severity.Setup), "a sound event is misconfigured");
        }
    }
}
