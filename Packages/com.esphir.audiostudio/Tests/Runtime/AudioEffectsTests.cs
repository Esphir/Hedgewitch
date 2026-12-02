// Play mode tests for muffle, room reverb, low health, nature ambience, live tuning, bus solos and the activity log
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AudioStudio.Tests
{
    public class AudioEffectsTests
    {
        private readonly List<Object> spawned = new List<Object>();
        private GameObject host;
        private UnityAudioBackend backend;

        [SetUp]
        public void SetUp()
        {
            AudioWarnings.Reset();
            AudioMix.Reset();
            host = new GameObject("Test Audio Host");
            host.AddComponent<AudioListener>();
            spawned.Add(host);
            backend = new UnityAudioBackend(host.transform, 2, 8);
        }

        [TearDown]
        public void TearDown()
        {
            AmbienceSystem.StopAll();
            AudioMix.Reset();
            AudioListenerLocator.Override = null;
            AudioMixSettings.Active = null;
            AudioVolume.Muted.Clear();
            AudioVolume.Soloed.Clear();
            LowHealthMix.HealthOverride = null;

            foreach (AudioManager manager in Object.FindObjectsByType<AudioManager>(FindObjectsInactive.Include))
            {
                Object.DestroyImmediate(manager.gameObject);
            }

            foreach (Object item in spawned)
            {
                if (item != null)
                {
                    Object.Destroy(item);
                }
            }

            spawned.Clear();
        }

        private SoundEvent MakeEvent(bool loop = true, float volume = 1f)
        {
            AudioClip clip = AudioClip.Create("Test Clip", 44100 * 4, 1, 44100, false);
            spawned.Add(clip);
            SoundEvent sound = ScriptableObject.CreateInstance<SoundEvent>();
            sound.name = "Test_Effect";
            sound.EditorConfigure(null, 1f, loop, 4, 0f);
            sound.EditorSetClips(clip);
            sound.EditorSetVolume(volume);
            spawned.Add(sound);
            return sound;
        }

        private static AudioLowPassFilter LowPassOf(AudioSource source) => source.GetComponent<AudioLowPassFilter>();

        private UnityAudioBackend MakeManager()
        {
            GameObject managerHost = new GameObject("Test Audio Manager");
            managerHost.AddComponent<AudioListener>();
            managerHost.AddComponent<AudioManager>();
            return (UnityAudioBackend)AudioManager.Backend;
        }

        [Test]
        public void MuffleDullsOnlySoundsThatAllowIt()
        {
            SoundEvent world = MakeEvent();
            SoundEvent warning = MakeEvent();
            warning.EditorSetEffects(false, 0f);
            backend.Play(world, Vector3.zero);
            backend.Play(warning, null);

            backend.SetMuffle(1f, 700f);
            backend.Tick(0.016f);
            AudioLowPassFilter worldFilter = LowPassOf(backend.SourceFor(world));
            Assert.IsTrue(worldFilter.enabled, "a world sound should be muffled");
            Assert.AreEqual(700f, worldFilter.cutoffFrequency, 1f);
            Assert.IsFalse(LowPassOf(backend.SourceFor(warning)).enabled, "a warning sound must stay clear");

            backend.SetMuffle(0f, 700f);
            backend.Tick(0.016f);
            Assert.IsFalse(worldFilter.enabled, "no muffle means no filter cost");
        }

        [Test]
        public void MuffleCutoffMovesEvenlyInPitchAndTheStrongestRequestWins()
        {
            Assert.AreEqual(AudioMix.OpenCutoff, AudioMix.CutoffFor(0f, 700f), 1f);
            Assert.AreEqual(700f, AudioMix.CutoffFor(1f, 700f), 1f);
            Assert.AreEqual(Mathf.Sqrt(AudioMix.OpenCutoff * 700f), AudioMix.CutoffFor(0.5f, 700f), 5f);

            AudioMix.SetMuffle(host, 0.3f);
            AudioMix.SetMuffle(host.transform, 0.7f);
            Assert.AreEqual(0.7f, AudioMix.Muffle, 0.001f);
            AudioMix.ClearMuffle(host.transform);
            Assert.AreEqual(0.3f, AudioMix.Muffle, 0.001f);
        }

        [Test]
        public void PositionedSoundsSendToReverbAndFlatOnesStayDry()
        {
            SoundEvent sound = MakeEvent();
            sound.EditorSetEffects(true, 0.5f);
            backend.Play(sound, Vector3.one);
            Assert.AreEqual(0.5f, backend.SourceFor(sound).reverbZoneMix, 0.001f);

            SoundEvent flat = MakeEvent();
            backend.Play(flat, null);
            Assert.AreEqual(0f, backend.SourceFor(flat).reverbZoneMix, 0.001f, "UI and other 2D sounds should not echo");
        }

        [Test]
        public void ReverbAreasBlendInFromTheirEdgeAndPriorityWins()
        {
            ReverbPreset cave = ScriptableObject.CreateInstance<ReverbPreset>();
            ReverbPreset chamber = ScriptableObject.CreateInstance<ReverbPreset>();
            spawned.Add(cave);
            spawned.Add(chamber);

            GameObject big = new GameObject("Cave Area");
            spawned.Add(big);
            ReverbArea caveArea = big.AddComponent<ReverbArea>();
            caveArea.EditorConfigure(cave, ReverbArea.AreaShape.Box, new Vector3(20f, 10f, 20f), 0f, 4f);

            Assert.AreEqual(1f, caveArea.WeightAt(Vector3.zero), 0.001f);
            Assert.AreEqual(0.5f, caveArea.WeightAt(new Vector3(8f, 0f, 0f)), 0.001f, "2 m inside a 4 m blend is half way");
            Assert.AreEqual(0f, caveArea.WeightAt(new Vector3(11f, 0f, 0f)), 0.001f);

            GameObject small = new GameObject("Chamber Area");
            small.transform.position = new Vector3(5f, 0f, 0f);
            spawned.Add(small);
            ReverbArea chamberArea = small.AddComponent<ReverbArea>();
            chamberArea.EditorConfigure(chamber, ReverbArea.AreaShape.Sphere, Vector3.one, 3f, 2f, 1);

            Assert.AreSame(chamber, ReverbArea.Evaluate(new Vector3(5f, 0f, 0f), out float weight), "the higher priority chamber wins inside the cave");
            Assert.AreEqual(1f, weight, 0.001f);
            Assert.AreSame(cave, ReverbArea.Evaluate(new Vector3(-5f, 0f, 0f), out _));
            Assert.IsNull(ReverbArea.Evaluate(new Vector3(40f, 0f, 0f), out _));
        }

        [Test]
        public void RoomReverbFadesInOnTheListenerAndSwitchesOffOutside()
        {
            ReverbPreset cave = ScriptableObject.CreateInstance<ReverbPreset>();
            cave.decayTime = 2.9f;
            cave.room = -1000f;
            spawned.Add(cave);
            AudioListenerLocator.Override = new Vector3(3f, 1f, 2f);

            backend.SetReverb(cave, 1f);
            backend.Tick(0.05f);
            Assert.Less(backend.CurrentReverbAmount, 0.9f, "reverb should blend in rather than snap");
            for (int i = 0; i < 10; i++)
            {
                backend.Tick(1f);
            }

            AudioReverbZone zone = backend.ReverbZone;
            Assert.IsTrue(zone.enabled);
            Assert.AreEqual(2.9f, zone.decayTime, 0.01f);
            Assert.AreEqual(-1000, zone.room, 2);
            Assert.AreEqual(new Vector3(3f, 1f, 2f), zone.transform.position);

            backend.SetReverb(null, 0f);
            for (int i = 0; i < 10; i++)
            {
                backend.Tick(1f);
            }

            Assert.IsFalse(zone.enabled, "outside every area the reverb is switched off");
        }

        [UnityTest]
        public IEnumerator LowHealthMufflesTheWorldAndRaisesTheWarningSound()
        {
            UnityAudioBackend live = MakeManager();
            SoundEvent heartbeat = MakeEvent(true, 1f);
            heartbeat.EditorSetEffects(false, 0f);
            LowHealthAudio settings = ScriptableObject.CreateInstance<LowHealthAudio>();
            settings.EditorConfigure(0.35f, heartbeat);
            settings.EditorSetSmoothing(0f);
            spawned.Add(settings);
            LowHealthMix mix = new LowHealthMix(host);

            mix.Update(settings, 1f, true, 0.02f);
            Assert.AreEqual(0f, AudioMix.Muffle, "healthy means no muffle");
            Assert.IsFalse(mix.OverlayPlaying);

            mix.Update(settings, 0.3f, true, 0.02f);
            yield return null;
            Assert.IsTrue(mix.OverlayPlaying, "the warning sound starts below the threshold");
            float mild = live.SourceFor(heartbeat).volume;
            float mildMuffle = AudioMix.Muffle;
            Assert.Greater(mildMuffle, 0f);

            mix.Update(settings, 0.05f, true, 0.02f);
            yield return null;
            Assert.Greater(AudioMix.Muffle, mildMuffle, "lower health muffles more");
            Assert.Greater(live.SourceFor(heartbeat).volume, mild, "lower health makes the warning louder");
            Assert.Greater(live.SourceFor(heartbeat).pitch, 1.05f, "lower health speeds the warning up");

            mix.Update(settings, 0.9f, true, 0.02f);
            Assert.AreEqual(0f, AudioMix.Muffle, "healing clears the muffle");
            Assert.IsFalse(mix.OverlayPlaying);

            mix.Update(settings, 0.1f, true, 0.02f);
            mix.Update(settings, 0f, false, 0.02f);
            Assert.AreEqual(0f, AudioMix.Muffle, "death clears the effect unless told to hold it");
        }

        [UnityTest]
        public IEnumerator NearbyEmittersPlayTheirLoopsWithinTheLimits()
        {
            UnityAudioBackend live = MakeManager();
            AudioListenerLocator.Override = Vector3.zero;
            SoundEvent wind = MakeEvent();

            AmbienceEmitter Emitter(float x)
            {
                GameObject bush = new GameObject($"Bush {x}");
                bush.transform.position = new Vector3(x, 0f, 0f);
                spawned.Add(bush);
                AmbienceEmitter emitter = bush.AddComponent<AmbienceEmitter>();
                emitter.EditorConfigure(wind, null, AmbienceEmitter.EmitterShape.Point, Vector3.one, 1f);
                return emitter;
            }

            AmbienceEmitter near = Emitter(5f);
            AmbienceEmitter middle = Emitter(8f);
            AmbienceEmitter third = Emitter(12f);
            AmbienceEmitter far = Emitter(60f);

            AmbienceSystem.ChooseNow();
            AmbienceSystem.Tick(0.05f);
            yield return null;
            Assert.IsTrue(AmbienceSystem.IsPlaying(near));
            Assert.IsTrue(AmbienceSystem.IsPlaying(middle));
            Assert.IsFalse(AmbienceSystem.IsPlaying(third), "only two copies of one loop by default");
            Assert.IsFalse(AmbienceSystem.IsPlaying(far), "out of the loop's range");
            Assert.Less(live.SourceFor(wind).volume, 0.5f, "loops fade in rather than pop");

            for (int i = 0; i < 5; i++)
            {
                AmbienceSystem.Tick(1f);
            }

            Assert.AreEqual(1f, live.SourceFor(wind).volume, 0.01f);

            AudioListenerLocator.Override = new Vector3(58f, 0f, 0f);
            AmbienceSystem.ChooseNow();
            AmbienceSystem.Tick(0.05f);
            Assert.IsTrue(AmbienceSystem.IsPlaying(far));
            Assert.IsFalse(AmbienceSystem.IsPlaying(near), "walking away fades the old loops out");
        }

        [Test]
        public void AreaEmittersPlayFromTheirNearestEdgeOrAllAround()
        {
            GameObject reeds = new GameObject("Reeds");
            reeds.transform.position = new Vector3(20f, 0f, 0f);
            spawned.Add(reeds);
            AmbienceEmitter emitter = reeds.AddComponent<AmbienceEmitter>();
            emitter.EditorConfigure(null, null, AmbienceEmitter.EmitterShape.Box, new Vector3(10f, 4f, 10f), 1f);

            Assert.AreEqual(new Vector3(15f, 0f, 0f), emitter.ClosestPoint(Vector3.zero));
            Assert.AreEqual(new Vector3(22f, 1f, 3f), emitter.ClosestPoint(new Vector3(22f, 1f, 3f)), "inside the patch it plays all around");
        }

        [Test]
        public void EditsToAPlayingSoundAreHeardStraightAway()
        {
            SoundEvent sound = MakeEvent(true, 1f);
            backend.Play(sound, Vector3.zero);
            sound.EditorSetVolume(0.2f);
            backend.Tick(0.016f);
            Assert.AreEqual(0.2f, backend.SourceFor(sound).volume, 0.001f);
        }

        [Test]
        public void HandlesCanTurnAPlayingSoundUpOrDown()
        {
            SoundEvent sound = MakeEvent(true, 0.8f);
            AudioHandle handle = backend.Play(sound, null);
            handle.SetVolumeScale(0.5f);
            handle.SetPitchScale(2f);
            Assert.AreEqual(0.4f, backend.SourceFor(sound).volume, 0.001f);
            Assert.AreEqual(2f, backend.SourceFor(sound).pitch, 0.001f);
        }

        [Test]
        public void BusLevelsMutesAndSolosShapeTheMix()
        {
            AudioMixSettings settings = ScriptableObject.CreateInstance<AudioMixSettings>();
            spawned.Add(settings);
            settings.AddBus("Master", "");
            settings.AddBus("Music", "Master");
            settings.AddBus("SFX", "Master");
            settings.AddBus("UI", "Master");
            settings.AddBus("Player", "SFX");
            settings.AddBus("Weapons", "SFX");
            settings.SetLevel("Music", -6f);
            AudioMixSettings.Active = settings;
            CollectionAssert.AreEqual(new[] { "Master", "Music", "SFX", "UI", "Player", "Weapons" }, AudioVolume.Buses);
            Assert.AreEqual(2, settings.DepthOf("Weapons"));
            Assert.AreEqual(-6f, AudioVolume.MixDecibels("Music", 1f), 0.01f);
            Assert.AreEqual(AudioVolume.MinDecibels, AudioVolume.MixDecibels("Music", 0f), "a player muting music stays muted");

            AudioVolume.Soloed.Add("Player");
            Assert.AreEqual(AudioVolume.MinDecibels, AudioVolume.MixDecibels("Music", 1f), "solo silences other buses");
            Assert.AreEqual(0f, AudioVolume.MixDecibels("SFX", 1f), 0.01f, "a solo keeps its parent open");
            Assert.AreEqual(0f, AudioVolume.MixDecibels("Master", 1f), 0.01f);
            Assert.AreEqual(0f, AudioVolume.MixDecibels("Player", 1f), 0.01f);
            Assert.AreEqual(AudioVolume.MinDecibels, AudioVolume.MixDecibels("Weapons", 1f));

            AudioVolume.Soloed.Clear();
            AudioVolume.Muted.Add("UI");
            Assert.AreEqual(AudioVolume.MinDecibels, AudioVolume.MixDecibels("UI", 1f));
        }

        [Test]
        public void TheActivityLogSaysWhatHappenedToEachRequest()
        {
            List<AudioOutcome> outcomes = new List<AudioOutcome>();
            void Listen(AudioActivity.Entry entry) => outcomes.Add(entry.Outcome);
            AudioActivity.Reported += Listen;
            try
            {
                SoundEvent empty = ScriptableObject.CreateInstance<SoundEvent>();
                spawned.Add(empty);
                backend.Play(empty, null);

                SoundEvent shot = MakeEvent(false);
                shot.EditorConfigure(null, 1f, false, 1, 10f);
                backend.Play(shot, null);
                backend.Play(shot, null);
            }
            finally
            {
                AudioActivity.Reported -= Listen;
            }

            CollectionAssert.AreEqual(new[] { AudioOutcome.NoClips, AudioOutcome.Played, AudioOutcome.TooSoon }, outcomes);
        }
    }
}
