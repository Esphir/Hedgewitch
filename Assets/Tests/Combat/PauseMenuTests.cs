// Play mode tests for the pause menu on the real Player prefab
using System.Collections;
using System.Collections.Generic;
using AudioStudio;
using Hedgewitch.UI;
using Hedgewitch.Vacuum.Demo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hedgewitch.Combat.Tests
{
    public class PauseMenuTests
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in spawned)
            {
                if (item != null)
                {
                    Object.Destroy(item);
                }
            }

            spawned.Clear();
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator Pausing_freezes_the_game_blocks_input_and_sets_volume()
        {
            GameObject view = new GameObject("Test Camera", typeof(Camera));
            view.tag = "MainCamera";
            spawned.Add(view);

            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            GameObject player = Object.Instantiate(prefab, new Vector3(0f, 1.05f, 0f), Quaternion.identity);
            spawned.Add(player);
            yield return null;

            PauseMenu menu = player.GetComponent<PauseMenu>();
            Assert.IsNotNull(menu, "run PauseMenuSetup.AddToPlayer");
            PlayerInputReader reader = Object.FindAnyObjectByType<PlayerInputReader>();

            menu.SetPaused(true);
            yield return null;
            Assert.IsTrue(menu.IsPaused);
            Assert.AreEqual(0f, Time.timeScale, "pausing should stop game time");
            Assert.IsTrue(reader.Blocked, "the witch should ignore input while paused");
            Assert.IsTrue(AudioListener.pause, "game sounds should stop while paused");
            Assert.Greater(menu.Sliders.Count, 0, "there should be volume sliders");
            Assert.IsTrue(Hedgewitch.Vacuum.MenuOverlay.IsOpen, "debug readouts should hide behind the menu");

            Slider slider = menu.Sliders[0];
            string bus = slider.gameObject.name;
            float before = AudioVolume.Get(bus);
            try
            {
                slider.value = 0.3f;
                Assert.AreEqual(0.3f, AudioVolume.Get(bus), 0.001f, "the slider should set the bus volume");
            }
            finally
            {
                AudioVolume.Set(bus, before);
            }

            menu.Resume();
            yield return null;
            Assert.IsFalse(menu.IsPaused);
            Assert.AreEqual(1f, Time.timeScale, "resuming should restart game time");
            Assert.IsFalse(reader.Blocked);
            Assert.IsFalse(AudioListener.pause);
            Assert.IsFalse(Hedgewitch.Vacuum.MenuOverlay.IsOpen, "readouts come back once the menu closes");
        }
#endif
    }
}
