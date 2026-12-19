// Play mode tests for the stand in wind up telegraphs, a red flash and a strip on the ground
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hedgewitch.Combat.Tests
{
    public class EnemyTelegraphTests
    {
        private const string WolfmanPrefabPath = "Assets/Prefabs/Enemies/Wolfman.prefab";
        private const string BruiserPrefabPath = "Assets/Prefabs/Enemies/Bruiser.prefab";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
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
        }

        private void BuildArena()
        {
            GameObject room = new GameObject("Test Room");
            spawned.Add(room);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(room.transform, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);
            NavMeshSurface surface = room.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        private void SpawnPlayer(Vector3 position)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(player);
            player.name = "Test Player";
            player.tag = "Player";
            player.transform.position = position;
            Rigidbody body = player.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            Health health = player.AddComponent<Health>();
            health.SetMaxHealth(1000f);
        }

        private GroundEnemyAgent Spawn(string path, Vector3 position)
        {
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject enemy = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(enemy);
            return enemy.GetComponent<GroundEnemyAgent>();
#else
            return null;
#endif
        }

        private static float Redness(GroundEnemyAgent enemy)
        {
            float most = 0f;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (MeshRenderer renderer in enemy.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.GetPropertyBlock(block);
                if (block.isEmpty)
                {
                    continue;
                }

                Color color = block.GetColor(BaseColorId);
                most = Mathf.Max(most, color.r - Mathf.Max(color.g, color.b));
            }

            return most;
        }

        private IEnumerator CheckTelegraph(string path, float shortestWindUp)
        {
            BuildArena();
            SpawnPlayer(new Vector3(0f, 1f, 0f));
            GroundEnemyAgent enemy = Spawn(path, new Vector3(1.5f, 1.1f, 0f));
            enemy.Provoke(GameObject.FindWithTag("Player").transform);
            float started = -1f;
            float released = -1f;
            enemy.AttackStarted += _ => started = started < 0f ? Time.time : started;
            enemy.AttackReleased += _ => released = released < 0f && started >= 0f ? Time.time : released;

            float end = Time.time + 6f;
            while (started < 0f && Time.time < end)
            {
                yield return null;
            }

            Assert.GreaterOrEqual(started, 0f, "the enemy never wound up");

            // Late in the wind up the body is red and the strip is down
            float late = started + shortestWindUp * 0.8f;
            while (Time.time < late && released < 0f)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Less(released, 0f, "the hit should not land this early");
            Assert.Greater(Redness(enemy), 0.25f, "the body should flush red before the hit");
            Assert.IsNotNull(enemy.Shape);
            Assert.IsTrue(enemy.Shape.IsShown, "a strip should mark where the hit lands");
            Vector3 toPlayer = -enemy.transform.position;
            toPlayer.y = 0f;
            Assert.Greater(Vector3.Dot(enemy.Shape.Root.forward, toPlayer.normalized), 0.7f, "the strip should point at the target");

            end = Time.time + 2f;
            while (released < 0f && Time.time < end)
            {
                yield return null;
            }

            Assert.GreaterOrEqual(released - started, shortestWindUp - 0.05f, "the wind up should be long enough to react to");
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(enemy.Shape.IsShown, "the strip goes once the hit is thrown");
        }

        [UnityTest]
        public IEnumerator After_a_few_interruptions_one_attack_goes_through_then_it_can_be_interrupted_again()
        {
            BuildArena();
            SpawnPlayer(new Vector3(0f, 1f, 0f));
            GroundEnemyAgent wolf = Spawn(WolfmanPrefabPath, new Vector3(2.5f, 1.1f, 0f));
            HitReaction reaction = wolf.GetComponent<HitReaction>();
            Health health = wolf.GetComponent<Health>();
            health.SetMaxHealth(10000f);
            wolf.Provoke(GameObject.FindWithTag("Player").transform);
            yield return null;

            // Three staggers in a row, each waited out
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(wolf.IsArmoured, $"one stagger short of the limit it can still be interrupted ({i})");
                health.ApplyDamage(new DamageInfo { Amount = 1f, Stagger = 0.15f, Point = wolf.transform.position });
                Assert.IsTrue(reaction.IsStaggered, "a hit should stagger it");
                float end = Time.time + 1f;
                while ((reaction.IsStaggered || !wolf.enabled) && Time.time < end)
                {
                    yield return null;
                }
            }

            Assert.IsTrue(wolf.IsArmoured, "the third interruption should let its next attack through");
            Assert.IsTrue(reaction.Unstoppable);

            float released = -1f;
            wolf.AttackReleased += _ => released = released < 0f ? Time.time : released;
            health.ApplyDamage(new DamageInfo { Amount = 1f, Stagger = 0.5f, Point = wolf.transform.position });
            Assert.IsFalse(reaction.IsStaggered, "hits should not stop it now");
            Assert.IsTrue(wolf.enabled);

            float wait = Time.time + 6f;
            while (released < 0f && Time.time < wait)
            {
                yield return null;
            }

            Assert.GreaterOrEqual(released, 0f, "the attack should go through");
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(wolf.IsArmoured, "once the attack is thrown it can be interrupted again");
            Assert.IsFalse(reaction.Unstoppable);
            Assert.AreEqual(0, wolf.Interruptions, "the count starts again");
            health.ApplyDamage(new DamageInfo { Amount = 1f, Stagger = 0.2f, Point = wolf.transform.position });
            Assert.IsTrue(reaction.IsStaggered);
        }

        [UnityTest]
        public IEnumerator A_wolf_flushes_red_and_marks_its_lunge_before_biting()
        {
            yield return CheckTelegraph(WolfmanPrefabPath, 0.5f);
        }

        [UnityTest]
        public IEnumerator A_bruiser_flushes_red_and_marks_its_swing_before_striking()
        {
            yield return CheckTelegraph(BruiserPrefabPath, 0.65f);
        }
    }
}
