// Play mode tests for title to level music fight switching hysteresis track sync explore resume and the level intro
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AudioStudio.Tests
{
    public class MusicManagerTests
    {
        private readonly List<Object> spawned = new List<Object>();
        private SoundEvent title;
        private SoundEvent explore;
        private SoundEvent fight;
        private MusicLibrary library;
        private MusicManager music;
        private Transform player;
        private Transform enemy;

        [SetUp]
        public void SetUp()
        {
            AudioWarnings.Reset();
            title = MakeTrack("Music_Title");
            explore = MakeTrack("Music_LevelExplore");
            fight = MakeTrack("Music_LevelFight");

            library = ScriptableObject.CreateInstance<MusicLibrary>();
            library.EditorSetTracks(title, explore, fight);
            spawned.Add(library);

            Spawn("Listener").AddComponent<AudioListener>();
            player = Spawn("Player").transform;
            enemy = Spawn("Enemy").transform;
            enemy.position = new Vector3(50f, 0f, 0f);
            AudioFocus.Set(player);
            MusicThreats.Register(enemy);
        }

        [TearDown]
        public void TearDown()
        {
            MusicThreats.Unregister(enemy);
            AudioFocus.Clear(player);
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null)
                {
                    Object.Destroy(spawned[i]);
                }
            }

            spawned.Clear();
        }

        private GameObject Spawn(string objectName)
        {
            GameObject created = new GameObject(objectName);
            spawned.Add(created);
            return created;
        }

        private SoundEvent MakeTrack(string trackName, float seconds = 4f, bool loop = true)
        {
            AudioClip clip = AudioClip.Create(trackName, Mathf.RoundToInt(44100 * seconds), 1, 44100, false);
            SoundEvent track = ScriptableObject.CreateInstance<SoundEvent>();
            track.name = trackName;
            track.EditorConfigure(null, 0f, loop, 1, 0f);
            track.EditorSetClips(clip);
            spawned.Add(clip);
            spawned.Add(track);
            return track;
        }

        private IEnumerator MakeManager(float leaveDelay, bool sync, bool resume = true)
        {
            GameObject host = Spawn("Music");
            music = host.AddComponent<MusicManager>();
            music.EditorConfigure(library, 0.1f, 5f, leaveDelay, 0.02f, sync, resume);
            yield return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        [UnityTest]
        public IEnumerator TitleThenLevelPlaysExplore()
        {
            yield return MakeManager(0.5f, false);

            MusicManager.SetState(MusicState.Title);
            yield return null;
            Assert.AreSame(title, music.CurrentTrack);

            MusicManager.SetState(MusicState.Level);
            yield return null;
            Assert.AreSame(explore, music.CurrentTrack);
            Assert.IsFalse(music.InFight);
        }

        [UnityTest]
        public IEnumerator NearbyEnemySwitchesToFightAndLeavesAfterTheDelay()
        {
            yield return MakeManager(0.5f, false);
            MusicManager.SetState(MusicState.Level);
            yield return null;

            enemy.position = new Vector3(3f, 0f, 0f);
            yield return Wait(0.1f);
            Assert.IsTrue(music.InFight);
            Assert.AreSame(fight, music.CurrentTrack);

            // Stepping just outside the range must not drop the fight music straight away
            enemy.position = new Vector3(6f, 0f, 0f);
            yield return Wait(0.2f);
            Assert.IsTrue(music.InFight, "left fight music before the delay");

            enemy.position = new Vector3(4f, 0f, 0f);
            yield return Wait(0.1f);
            enemy.position = new Vector3(6f, 0f, 0f);
            yield return Wait(0.3f);
            Assert.IsTrue(music.InFight, "re-entering the range should restart the delay");

            yield return Wait(0.4f);
            Assert.IsFalse(music.InFight);
            Assert.AreSame(explore, music.CurrentTrack);
        }

        [UnityTest]
        public IEnumerator DeadEnemiesNoLongerCount()
        {
            yield return MakeManager(0.1f, false);
            enemy.position = new Vector3(2f, 0f, 0f);
            MusicManager.SetState(MusicState.Level);
            yield return null;
            Assert.IsTrue(music.InFight);

            MusicThreats.Unregister(enemy);
            yield return Wait(0.3f);
            Assert.IsFalse(music.InFight);
        }

        [UnityTest]
        public IEnumerator SyncStartsTheFightTrackWhereExploreWas()
        {
            yield return MakeManager(0.5f, true);
            MusicManager.SetState(MusicState.Level);
            yield return Wait(0.6f);

            int exploreSamples = music.CurrentTimeSamples;
            enemy.position = new Vector3(2f, 0f, 0f);
            yield return Wait(0.05f);

            Assert.AreSame(fight, music.CurrentTrack);
            Assert.Greater(exploreSamples, 0, "explore track never advanced");
            Assert.GreaterOrEqual(music.CurrentTimeSamples, exploreSamples);
        }

        private IEnumerator FightThenLeave()
        {
            enemy.position = new Vector3(2f, 0f, 0f);
            yield return Wait(0.3f);
            Assert.AreSame(fight, music.CurrentTrack);
            enemy.position = new Vector3(50f, 0f, 0f);
            yield return Wait(0.2f);
            Assert.AreSame(explore, music.CurrentTrack);
        }

        [UnityTest]
        public IEnumerator ExploreCarriesOnWhereItStoppedAfterAFight()
        {
            yield return MakeManager(0.05f, false);
            MusicManager.SetState(MusicState.Level);
            yield return Wait(1f);
            int before = music.CurrentTimeSamples;
            Assert.Greater(before, 0, "explore track never advanced");

            yield return FightThenLeave();
            Assert.GreaterOrEqual(music.CurrentTimeSamples, before, "explore should pick up where the fight interrupted it");
        }

        [UnityTest]
        public IEnumerator ExploreStartsAgainWhenResumeIsOff()
        {
            yield return MakeManager(0.05f, false, false);
            MusicManager.SetState(MusicState.Level);
            yield return Wait(1f);
            int before = music.CurrentTimeSamples;

            yield return FightThenLeave();
            Assert.Less(music.CurrentTimeSamples, before, "explore should start from the top with resume off");
        }

        [UnityTest]
        public IEnumerator TheIntroPlaysOnceThenHandsOverToExplore()
        {
            SoundEvent intro = MakeTrack("Music_LevelIntro", 0.4f, false);
            library.EditorSetIntro(intro);
            yield return MakeManager(0.05f, false);

            MusicManager.SetState(MusicState.Level);
            yield return null;
            Assert.IsTrue(music.IntroPlaying);
            Assert.AreSame(intro, music.CurrentTrack);

            yield return Wait(0.7f);
            Assert.IsFalse(music.IntroPlaying, "the intro should finish on its own");
            Assert.AreSame(explore, music.CurrentTrack, "explore should follow the intro");

            yield return FightThenLeave();
            Assert.IsFalse(music.IntroPlaying, "the intro should not come back after a fight");

            // Restarting the level plays it again
            MusicManager.SetState(MusicState.Level);
            yield return null;
            Assert.IsTrue(music.IntroPlaying);
        }

        [UnityTest]
        public IEnumerator AnEnemyAtTheStartWaitsForTheIntroThenBringsFightMusic()
        {
            SoundEvent intro = MakeTrack("Music_LevelIntro", 0.4f, false);
            library.EditorSetIntro(intro);
            enemy.position = new Vector3(2f, 0f, 0f);
            yield return MakeManager(0.5f, false);

            MusicManager.SetState(MusicState.Level);
            yield return Wait(0.2f);
            Assert.AreSame(intro, music.CurrentTrack, "the intro is not cut short by an enemy");

            yield return Wait(0.6f);
            Assert.IsTrue(music.InFight);
            Assert.AreSame(fight, music.CurrentTrack);
        }

        [UnityTest]
        public IEnumerator AnEmptyIntroIsSkipped()
        {
            library.EditorSetIntro(ScriptableObject.CreateInstance<SoundEvent>());
            yield return MakeManager(0.5f, false);

            MusicManager.SetState(MusicState.Level);
            yield return null;
            Assert.IsFalse(music.IntroPlaying);
            Assert.AreSame(explore, music.CurrentTrack);
        }

        [UnityTest]
        public IEnumerator MissingTrackWarnsOnceAndStaysQuiet()
        {
            library.EditorSetTracks(null, ScriptableObject.CreateInstance<SoundEvent>(), fight);
            yield return MakeManager(0.5f, false);

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("has no clips"));
            MusicManager.SetState(MusicState.Level);
            MusicManager.SetState(MusicState.Level);
            yield return null;

            Assert.IsNull(music.CurrentTrack);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
