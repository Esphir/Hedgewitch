// Play mode tests that a moor's waves run in turn, leave a reward and open paths through the mist to the next moor
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.TestTools;
using Hedgewitch.Combat;
using Hedgewitch.Moors;

namespace Hedgewitch.Run.Tests
{
    public class WaveDirectorTests
    {
        private const string BasicPath = "Assets/Prefabs/Enemies/BasicEnemy.prefab";
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            MoorRun.Reset();
        }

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
            foreach (Health enemy in Object.FindObjectsByType<Health>())
            {
                Object.Destroy(enemy.gameObject);
            }

            foreach (RewardOrb orb in Object.FindObjectsByType<RewardOrb>())
            {
                Object.Destroy(orb.gameObject);
            }

            MoorRun.Reset();
        }

        private void BuildArena()
        {
            GameObject room = new GameObject("Test Room");
            spawned.Add(room);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(room.transform, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(80f, 1f, 80f);

            NavMeshSurface surface = room.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        private Rigidbody SpawnPlayer(Vector3 position)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(player);
            player.name = "Test Player";
            player.tag = "Player";
            player.transform.position = position;
            Rigidbody body = player.AddComponent<Rigidbody>();
            body.isKinematic = true;
            Health health = player.AddComponent<Health>();
            health.SetMaxHealth(1e6f);
            return body;
        }

        private WaveDirector MakeDirector()
        {
            // An 80 m moor with a path slot every 16 m of edge, like the misty moor
            GameObject mist = new GameObject("Mist Border");
            spawned.Add(mist);
            MoorMistBorder border = mist.AddComponent<MoorMistBorder>();
#if UNITY_EDITOR
            border.EditorConfigure(null, new Vector2(80f, 80f), 16f);
#endif

            GameObject host = new GameObject("Wave Director");
            host.SetActive(false);
            spawned.Add(host);
            WaveDirector director = host.AddComponent<WaveDirector>();
#if UNITY_EDITOR
            GameObject basic = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BasicPath);
            Assert.IsNotNull(basic, $"{BasicPath} is missing");
            director.EditorConfigure(null, border, new List<WaveDirector.EnemyEntry>
            {
                new WaveDirector.EnemyEntry { name = "Basic", prefab = basic, cost = 1 }
            });
            director.EditorSetTiming(3f, 0.1f, 0.1f, 2, 2);
#endif
            host.SetActive(true);
            return director;
        }

        private static IEnumerator MoveTo(Rigidbody body, Vector3 position)
        {
            body.position = position;
            body.transform.position = position;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
        {
            float end = Time.time + timeout;
            while (!condition() && Time.time < end)
            {
                yield return null;
            }
        }

        private static void KillEveryEnemy(Rigidbody player)
        {
            foreach (Health enemy in Object.FindObjectsByType<Health>())
            {
                if (enemy.gameObject != player.gameObject && enemy.IsAlive)
                {
                    enemy.ApplyDamage(new DamageInfo { Amount = 1e6f, Point = enemy.transform.position });
                }
            }
        }

        private static IEnumerator WalkInto(Rigidbody player, MistPath path, float depth)
        {
            yield return MoveTo(player, path.Slot.Centre + path.Slot.Inward * (depth * 0.5f) + Vector3.up);
        }

        private IEnumerator ClearTheMoor(WaveDirector director, Rigidbody player)
        {
            yield return MoveTo(player, new Vector3(4f, 1f, 0f));
            for (int i = 0; i < director.WaveCount; i++)
            {
                yield return WaitUntil(() => director.Wave == i + 1 && !director.IsSpawning && director.AliveCount > 0, 3f);
                KillEveryEnemy(player);
            }

            yield return WaitUntil(() => director.Reward != null, 2f);
        }

        [UnityTest]
        public IEnumerator Waves_lead_to_a_reward_that_opens_paths_through_the_mist()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector();
            yield return null;

            Assert.AreEqual(WaveDirector.Phase.Waiting, director.CurrentPhase, "nothing happens until the witch walks out");
            Assert.That(director.Paths.Count, Is.InRange(2, 3));
            foreach (MistPath path in director.Paths)
            {
                Assert.IsFalse(path.IsOpen, "paths stay shut while the moor is uncleared");
            }

            yield return MoveTo(player, new Vector3(4f, 1f, 0f));
            Assert.AreEqual(WaveDirector.Phase.Fighting, director.CurrentPhase);
            Assert.AreEqual(1, director.Wave);
            yield return WaitUntil(() => !director.IsSpawning && director.AliveCount > 0, 2f);
            Assert.AreEqual(2, director.AliveCount, "a budget of 2 should bring two basics");

            KillEveryEnemy(player);
            yield return WaitUntil(() => director.Wave == 2 && !director.IsSpawning && director.AliveCount > 0, 2f);
            Assert.AreEqual(2, director.Wave, "the second wave should follow the first");
            Assert.AreEqual(3, director.AliveCount, "each wave should be a little bigger");
            Assert.IsNull(director.Reward);

            KillEveryEnemy(player);
            yield return WaitUntil(() => director.Reward != null, 2f);
            Assert.AreEqual(WaveDirector.Phase.Reward, director.CurrentPhase, "the reward appears once every wave is down");
            foreach (MistPath path in director.Paths)
            {
                Assert.IsFalse(path.IsOpen, "paths wait for the reward to be taken");
            }

            yield return MoveTo(player, director.Reward.transform.position + Vector3.up);
            Assert.AreEqual(WaveDirector.Phase.Choosing, director.CurrentPhase);
            foreach (MistPath path in director.Paths)
            {
                Assert.IsTrue(path.IsOpen, "taking the reward opens every path");
                Assert.IsTrue(Object.FindAnyObjectByType<MoorMistBorder>().ShowsPath(path.Slot), "an open path glows so it is easy to spot");
            }
        }

        [UnityTest]
        public IEnumerator Walking_into_a_shut_path_does_nothing()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector();
            yield return null;

            MistPath path = director.Paths[0];
            MoorMistBorder border = Object.FindAnyObjectByType<MoorMistBorder>();
            yield return WalkInto(player, path, border.Depth);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, MoorRun.MoorNumber, "a shut path should not lead on");
            Assert.AreEqual(0f, director.MistCover, "the mist should not close in");
        }

        [UnityTest]
        public IEnumerator Taking_a_path_brings_the_witch_out_of_the_mist_on_the_far_side()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            Health health = player.GetComponent<Health>();
            WaveDirector director = MakeDirector();
            MoorMistBorder border = Object.FindAnyObjectByType<MoorMistBorder>();
            yield return null;

            yield return ClearTheMoor(director, player);
            yield return MoveTo(player, director.Reward.transform.position + Vector3.up);
            health.ApplyDamage(new DamageInfo { Amount = 1234f, Point = player.position });
            float hurt = health.Current;

            MistPath chosen = director.Paths[0];
            MoorMistBorder.Slot expected = border.Opposite(chosen.Slot);
            bool arrived = false;
            director.Arrived += _ => arrived = true;
            yield return WalkInto(player, chosen, border.Depth);
            Assert.AreEqual(WaveDirector.Phase.Leaving, director.CurrentPhase);
            yield return WaitUntil(() => arrived, 2f);

            Assert.IsTrue(arrived, "the next moor should be reached");
            Assert.AreEqual(2, MoorRun.MoorNumber);
            Assert.AreEqual(chosen.Kind, MoorRun.PendingReward, "the next moor's reward is the one on the path");
            Vector3 offset = player.position - border.ArrivalPoint(expected);
            offset.y = 0f;
            Assert.Less(offset.magnitude, 0.5f, "the witch should come out of the mist opposite the path she took");
            Assert.IsTrue(border.Contains(player.position, -0.5f), "she should stand just clear of the mist");
            Assert.AreEqual(hurt, health.Current, 0.01f, "health carries over to the next moor");

            Assert.AreEqual(WaveDirector.Phase.Waiting, director.CurrentPhase, "the new moor waits for her to walk in");
            Assert.AreEqual(0, director.Wave);
            List<int> indexes = new List<int>();
            foreach (MistPath path in director.Paths)
            {
                Assert.IsFalse(path.IsOpen, "the new moor's paths start shut");
                Assert.IsFalse(border.ShowsPath(path.Slot), "the new moor's paths start dark");
                Assert.AreEqual(MoorMistBorder.OppositeSide(expected.Side), path.Slot.Side, "the paths wait on the far side from where she came in");
                Assert.That(path.Slot.Index, Is.InRange(1, 3), "paths stay out of the corners");
                indexes.Add(path.Slot.Index);
            }

            indexes.Sort();
            for (int i = 1; i < indexes.Count; i++)
            {
                Assert.AreEqual(indexes[i - 1] + 1, indexes[i], "the paths sit side by side so every one is easy to find");
            }

            yield return WaitUntil(() => director.MistCover <= 0f, 1f);
            Assert.AreEqual(0f, director.MistCover, "the mist clears once she has arrived");
        }

        [Test]
        public void Later_moors_bring_more_waves_and_bigger_ones()
        {
            GameObject host = new GameObject("Wave Director");
            spawned.Add(host);
            WaveDirector director = host.AddComponent<WaveDirector>();

            Assert.AreEqual(2, director.WavesFor(1));
            Assert.Greater(director.WavesFor(5), director.WavesFor(1));
            Assert.LessOrEqual(director.WavesFor(50), 4, "waves are capped");
            Assert.Greater(director.BudgetFor(3, 1), director.BudgetFor(1, 1), "later moors are harder");
            Assert.Greater(director.BudgetFor(1, 2), director.BudgetFor(1, 1), "later waves are bigger");
        }
    }
}
