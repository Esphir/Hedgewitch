// Play mode tests for the cottage and moor tutorials, played through by pressing the broom and dash directly
using System.Collections;
using Hedgewitch.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Hedgewitch.Run.Tests
{
    public class TutorialTests
    {
        private const string CottagePath = "Assets/Scenes/Cottage.unity";
        private const string MoorPath = "Assets/Scenes/MoorTest.unity";

        private static IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }
        }

        // Real time so a frozen lesson cannot stall the wait
        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private static void Place(GameObject witch, Vector3 position)
        {
            Rigidbody body = witch.GetComponent<Rigidbody>();
            body.position = position;
            body.linearVelocity = Vector3.zero;
            witch.transform.position = position;
        }

        // Checks a lesson froze the game to be read then carries on as the player would
        private static IEnumerator CarryOn(MoorTutorial tutorial)
        {
            yield return WaitUntil(() => tutorial.Prompt.Holding, 4f);
            Assert.IsTrue(tutorial.Prompt.Holding, "each lesson freezes the game while it is read");
            Assert.AreEqual(0f, Time.timeScale, "time stops while the prompt is read");
            Assert.IsTrue(Object.FindAnyObjectByType<Hedgewitch.Vacuum.Demo.PlayerInputReader>().Blocked, "the witch cannot act while reading");
            StringAssert.Contains("continue", tutorial.Prompt.Hint);
            tutorial.Prompt.Continue();
            yield return WaitUntil(() => !tutorial.Prompt.Holding, 2f);
            Assert.IsFalse(tutorial.Prompt.Holding);
            Assert.AreEqual(1f, Time.timeScale, "time runs again once she carries on");
            Assert.IsFalse(Object.FindAnyObjectByType<Hedgewitch.Vacuum.Demo.PlayerInputReader>().Blocked);
            Assert.AreEqual("", tutorial.Prompt.Hint);
        }

        [UnityTest]
        public IEnumerator The_practice_sack_swings_away_from_the_hit()
        {
            Transform pivot = new GameObject("Swing").transform;
            pivot.position = new Vector3(0f, 2f, 0f);
            GameObject body = new GameObject("Sack");
            body.transform.SetParent(pivot, false);
            body.transform.localPosition = new Vector3(0f, -1f, 0f);
            body.AddComponent<Health>();
            PracticeSack sack = body.AddComponent<PracticeSack>();
            typeof(PracticeSack).GetField("swing", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(sack, pivot);
            try
            {
                yield return null;

                // Hit from the west so the knockback points east
                body.GetComponent<Health>().ApplyDamage(new DamageInfo { Amount = 5f, Point = body.transform.position + Vector3.left * 0.4f, Direction = Vector3.right });
                yield return new WaitForSeconds(0.15f);
                Assert.Greater(body.transform.position.x, 0.05f, "the sack should swing east, away from the hit");
            }
            finally
            {
                Object.Destroy(pivot.gameObject);
            }
        }

        // Starts a broom move and lands a hit on the sack inside its window
        private static IEnumerator Swing(BroomWeapon broom, System.Action press, Health sack)
        {
            bool started = false;
            void Started(BroomWeapon _, MeleeAttackStep __) => started = true;
            broom.SwingStarted += Started;
            float end = Time.time + 2f;
            while (!started && Time.time < end)
            {
                press();
                yield return new WaitForSeconds(0.1f);
            }

            broom.SwingStarted -= Started;
            Assert.IsTrue(started, "the broom should swing");
            sack.ApplyDamage(new DamageInfo { Amount = 5f, Point = sack.transform.position + Vector3.forward, Direction = Vector3.back });
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTest]
        public IEnumerator The_cottage_teaches_moving_the_broom_and_its_three_attacks_then_opens_the_door()
        {
            yield return Load(CottagePath);
            try
            {
                CottageTutorial tutorial = Object.FindAnyObjectByType<CottageTutorial>();
                Assert.IsNotNull(tutorial, "run Tools/Hedgewitch/Build Tutorial");
                GameObject witch = GameObject.FindWithTag("Player");
                WeaponInventory inventory = witch.GetComponent<WeaponInventory>();
                BroomWeapon broom = inventory.GetWeapon<BroomWeapon>();
                Assert.IsNull(inventory.GetWeapon<MusketWeapon>(), "the musket is off the belt");
                Assert.IsTrue(inventory.IsLocked(broom), "the broom waits by the hearth");
                Assert.IsFalse(inventory.Equip(WeaponSlot.Melee), "she cannot draw a broom she has not picked up");
                Assert.IsInstanceOf<GlovesItem>(inventory.Current, "she starts with her gloves");
                Assert.AreEqual(CottageTutorial.Step.Move, tutorial.Current);
                global::AudioStudio.MusicCue cue = Object.FindAnyObjectByType<global::AudioStudio.MusicCue>();
                Assert.IsNotNull(cue, "the cottage picks its own music");
#if UNITY_EDITOR
                Assert.AreEqual((int)global::AudioStudio.MusicState.Home, new UnityEditor.SerializedObject(cue).FindProperty("music").intValue, "the cottage plays the home track");
                global::AudioStudio.MusicLibrary music = UnityEditor.AssetDatabase.LoadAssetAtPath<global::AudioStudio.MusicLibrary>("Assets/Settings/Audio/Libraries/MusicLibrary.asset");
                Assert.IsNotNull(music.HomeTrack, "there is a home track event for Lauren to fill");
#endif
                StringAssert.Contains("Move", tutorial.Prompt.Shown);

                Place(witch, witch.transform.position + new Vector3(2f, 0f, 2.5f));
                yield return WaitUntil(() => tutorial.Current == CottageTutorial.Step.TakeBroom, 3f);
                Assert.AreEqual(CottageTutorial.Step.TakeBroom, tutorial.Current, "walking a few metres finishes the move lesson");

                BroomPickup pickup = Object.FindAnyObjectByType<BroomPickup>();
                Hedgewitch.Rendering.HighlightOutline outline = pickup.GetComponentInChildren<Hedgewitch.Rendering.HighlightOutline>();
                Assert.IsNotNull(outline, "the broom is outlined until taken");
                Assert.IsTrue(outline.isActiveAndEnabled);
#if UNITY_EDITOR
                UnityEngine.Rendering.Universal.ScriptableRendererData renderer = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>("Assets/Settings/URP-Renderer.asset");
                Assert.IsTrue(renderer.rendererFeatures.Exists(f => f is Hedgewitch.Rendering.HighlightOutlineFeature && f.isActive), "the renderer draws highlight outlines");
#endif
                foreach (Renderer part in outline.GetComponentsInChildren<Renderer>())
                {
                    Assert.AreNotEqual(0u, part.renderingLayerMask & Hedgewitch.Rendering.HighlightOutline.Mask, $"{part.name} is on the highlight layer");
                }
                Transform handle = pickup.transform.Find("Broom/Handle");
                Vector3 tip = handle.TransformPoint(new Vector3(0f, 0.75f, 0f));
                Assert.IsTrue(Physics.Raycast(tip, Vector3.forward, 0.25f, ~0, QueryTriggerInteraction.Ignore), "the handle leans on the back wall");
                Place(witch, pickup.transform.position + new Vector3(0f, 1.05f, -0.4f));
                yield return WaitUntil(() => tutorial.Current == CottageTutorial.Step.Sweep, 3f);
                Assert.IsTrue(pickup.IsTaken);
                Assert.IsFalse(outline.isActiveAndEnabled, "the outline goes once the broom is taken");
                Assert.IsFalse(inventory.IsLocked(broom));
                Assert.AreSame(broom, inventory.Current, "taking the broom puts it in hand");

                Health sack = Object.FindAnyObjectByType<PracticeSack>().GetComponent<Health>();
                CottageDoor door = Object.FindAnyObjectByType<CottageDoor>();
                Assert.IsFalse(door.IsOpen, "the door stays shut until the lessons are done");
                for (int i = 0; i < 3; i++)
                {
                    yield return Swing(broom, broom.PressSweep, sack);
                }

                yield return WaitUntil(() => tutorial.Current == CottageTutorial.Step.Stab, 3f);
                Assert.AreEqual(CottageTutorial.Step.Stab, tutorial.Current, "three sweeps on the sack finish the sweep lesson");

                yield return Swing(broom, broom.PressStab, sack);
                yield return WaitUntil(() => tutorial.Current == CottageTutorial.Step.Spin, 3f);
                Assert.AreEqual(CottageTutorial.Step.Spin, tutorial.Current);

                yield return Swing(broom, broom.PressSpin, sack);
                yield return WaitUntil(() => tutorial.Current == CottageTutorial.Step.Leave, 3f);
                Assert.AreEqual(CottageTutorial.Step.Leave, tutorial.Current);
                Assert.IsTrue(door.IsOpen, "the door opens once the broom lessons are done");
                Assert.IsTrue(sack.IsAlive, "the sack never wears out");
            }
            finally
            {
                // Unloaded even when a check fails so later tests never run inside this scene
                SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath(CottagePath));
            }

            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }

            Assert.IsNull(Object.FindAnyObjectByType<TutorialPrompt>(), "the prompt goes with its scene");
        }

        [UnityTest]
        public IEnumerator The_moor_teaches_the_dash_then_each_enemy_then_opens_one_path_to_the_rooms()
        {
            MoorRun.Reset();
            yield return Load(MoorPath);
            try
            {
                MoorTutorial tutorial = Object.FindAnyObjectByType<MoorTutorial>();
                Assert.IsNotNull(tutorial, "run Tools/Hedgewitch/Build Tutorial");
                WaveDirector director = Object.FindAnyObjectByType<WaveDirector>();
                Assert.IsTrue(director == null || !director.enabled, "the tutorial runs this moor instead of the waves");

                GameObject witch = GameObject.FindWithTag("Player");
                PlayerDash dash = witch.GetComponent<PlayerDash>();
                yield return WaitUntil(() => tutorial.Prompt.Shown.Contains("dash"), 3f);
                Assert.AreEqual(MoorTutorial.Step.Dash, tutorial.Current);
                StringAssert.Contains("dash", tutorial.Prompt.Shown);
                yield return CarryOn(tutorial);

                for (int i = 0; i < 2; i++)
                {
                    yield return WaitUntil(() => !dash.IsDashing, 2f);
                    yield return new WaitForSeconds(0.6f);
                    Assert.IsTrue(dash.TryDash(i == 0 ? Vector3.forward : Vector3.back), "the dash should start");
                }

                yield return WaitUntil(() => tutorial.Current == MoorTutorial.Step.Wolf, 4f);
                Assert.AreEqual(MoorTutorial.Step.Wolf, tutorial.Current, "two dashes finish the dash lesson");
                yield return CarryOn(tutorial);
                yield return CheckAndKill(tutorial, witch, 1, "Wolfman");

                yield return WaitUntil(() => tutorial.Current == MoorTutorial.Step.Clerk, 3f);
                Assert.AreEqual(MoorTutorial.Step.Clerk, tutorial.Current);
                yield return CarryOn(tutorial);
                yield return CheckAndKill(tutorial, witch, 1, "Clerk");

                yield return WaitUntil(() => tutorial.Current == MoorTutorial.Step.Together, 3f);
                Assert.AreEqual(MoorTutorial.Step.Together, tutorial.Current);
                StringAssert.Contains("orange", tutorial.Prompt.Detail, "the last fight explains the unstoppable attack");
                yield return CarryOn(tutorial);
                yield return CheckAndKill(tutorial, witch, 3, null);

                yield return WaitUntil(() => tutorial.Current == MoorTutorial.Step.Leave, 3f);
                Assert.AreEqual(MoorTutorial.Step.Leave, tutorial.Current);
                Assert.IsNotNull(tutorial.Path, "one path opens through the mist");
                Assert.IsTrue(tutorial.Path.IsOpen && tutorial.Path.IsShown, "the path is lit and open");
                Assert.IsFalse(tutorial.Prompt.Holding, "the last prompt leaves the game running");

                // An arrow at her feet points to the path until she is near it
                GuideArrow arrow = tutorial.Arrow;
                Assert.IsNotNull(arrow, "an arrow shows the way to the path");
                yield return null;
                Vector3 toPath = tutorial.Path.transform.position - witch.transform.position;
                toPath.y = 0f;
                Assert.Greater(toPath.magnitude, 9f, "she starts far from the path");
                Assert.IsTrue(arrow.IsShowing);
                Assert.Greater(Vector3.Dot(arrow.transform.forward, toPath.normalized), 0.95f, "the arrow points at the path");
                Assert.Less(Vector3.Distance(arrow.transform.position, witch.transform.position), 4f, "the arrow stays by her feet");

                // Moved target rather than walking her to the path so the mist does not load the next scene
                arrow.SetTarget(witch.transform.position + toPath.normalized * 5f);
                yield return WaitUntil(() => !arrow.IsShowing, 2f);
                Assert.IsFalse(arrow.IsShowing, "the arrow fades once the lantern is close");
            }
            finally
            {
                // Unloaded even when a check fails so later tests never run inside this scene
                Scene moor = SceneManager.GetSceneByPath(MoorPath);
                if (moor.isLoaded)
                {
                    SceneManager.UnloadSceneAsync(moor);
                }

                MoorRun.Reset();
                Time.timeScale = 1f;
            }

            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }
        }

        private static IEnumerator CheckAndKill(MoorTutorial tutorial, GameObject witch, int expected, string named)
        {
            int alive = 0;
            foreach (Health enemy in tutorial.Enemies)
            {
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                alive++;
                if (named != null)
                {
                    StringAssert.Contains(named, enemy.name);
                }

                Vector3 offset = enemy.transform.position - witch.transform.position;
                offset.y = 0f;
                Assert.LessOrEqual(offset.magnitude, 12f, "lesson enemies turn up close enough to see");
            }

            Assert.AreEqual(expected, alive);
            foreach (Health enemy in tutorial.Enemies)
            {
                if (enemy != null && enemy.IsAlive)
                {
                    enemy.ApplyDamage(new DamageInfo { Amount = 1e6f, Point = enemy.transform.position });
                }
            }

            yield return null;
        }
    }
}
