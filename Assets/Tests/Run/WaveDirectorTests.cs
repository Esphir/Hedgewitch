// Play mode tests that a moor's waves run in turn, leave a reward and open gates that lead to the next moor
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.TestTools;
using Hedgewitch.Combat;

namespace Hedgewitch.Run.Tests
{
    public class WaveDirectorTests
    {
        private const string BasicPath = "Assets/Prefabs/Enemies/BasicEnemy.prefab";
        private readonly List<Object> spawned = new List<Object>();
        private int loads;

        [SetUp]
        public void SetUp()
        {
            MoorRun.Reset();
            loads = 0;
            MoorRun.LoadNextMoor = () => loads++;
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

        private WaveDirector MakeDirector(Vector3 gateCentre)
        {
            GameObject centre = new GameObject("Gate Centre");
            spawned.Add(centre);
            centre.transform.position = gateCentre;

            GameObject host = new GameObject("Wave Director");
            host.SetActive(false);
            spawned.Add(host);
            WaveDirector director = host.AddComponent<WaveDirector>();
#if UNITY_EDITOR
            GameObject basic = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BasicPath);
            Assert.IsNotNull(basic, $"{BasicPath} is missing");
            director.EditorConfigure(null, centre.transform, new List<WaveDirector.EnemyEntry>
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

        [UnityTest]
        public IEnumerator Waves_lead_to_a_reward_that_opens_the_gates_to_the_next_moor()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector(new Vector3(0f, 0f, 25f));
            yield return null;

            Assert.AreEqual(WaveDirector.Phase.Waiting, director.CurrentPhase, "nothing happens until the witch walks out");
            Assert.That(director.Gates.Count, Is.InRange(2, 3));
            foreach (MoorGate gate in director.Gates)
            {
                Assert.IsFalse(gate.IsOpen, "gates stay shut while the moor is uncleared");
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
            foreach (MoorGate gate in director.Gates)
            {
                Assert.IsFalse(gate.IsOpen, "gates wait for the reward to be taken");
            }

            yield return MoveTo(player, director.Reward.transform.position + Vector3.up);
            Assert.AreEqual(WaveDirector.Phase.Choosing, director.CurrentPhase);
            foreach (MoorGate gate in director.Gates)
            {
                Assert.IsTrue(gate.IsOpen, "taking the reward opens every gate");
            }

            MoorGate chosen = director.Gates[0];
            yield return MoveTo(player, chosen.transform.position + Vector3.up * 1.5f);
            Assert.AreEqual(1, loads, "walking through a gate should load the next moor");
            Assert.AreEqual(2, MoorRun.MoorNumber);
            Assert.AreEqual(chosen.Kind, MoorRun.PendingReward, "the next moor's reward is the one on the gate");
            for (int i = 1; i < director.Gates.Count; i++)
            {
                Assert.IsTrue(director.Gates[i].IsClosed, "the other gates shut");
            }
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
