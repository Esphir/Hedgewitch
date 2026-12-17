// Play mode tests for the bruiser chasing telegraphing and hitting the player, shrugging off stun locks and slamming through hits
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hedgewitch.Combat.Tests
{
    public class BruiserTests
    {
        private const string BruiserPrefabPath = "Assets/Prefabs/Enemies/Bruiser.prefab";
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

        private GameObject Box(Transform parent, Vector3 position, Vector3 scale, int layer = 0)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            box.layer = layer;
            return box;
        }

        // Floor plus an optional see through wall then a baked navmesh
        private void BuildArena(bool wall, float size = 30f)
        {
            GameObject room = new GameObject("Test Room");
            spawned.Add(room);
            Box(room.transform, new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size));
            if (wall)
            {
                // Ignore Raycast keeps line of sight so only pathfinding can get round it
                Box(room.transform, new Vector3(0f, 1.5f, 0f), new Vector3(16f, 3f, 1f), 2);
            }

            NavMeshSurface surface = room.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        private Health SpawnPlayer(Vector3 position)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(player);
            player.name = "Test Player";
            player.tag = "Player";
            player.transform.position = position;
            Rigidbody body = player.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            Health health = player.AddComponent<Health>();
            player.AddComponent<HitReaction>();
            return health;
        }

        private BruiserAgent SpawnBruiser(Vector3 position)
        {
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BruiserPrefabPath);
            Assert.IsNotNull(prefab, "Bruiser prefab is missing");
            GameObject bruiser = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(bruiser);
            return bruiser.GetComponent<BruiserAgent>();
#else
            return null;
#endif
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
        {
            float end = Time.time + timeout;
            while (!condition() && Time.time < end)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ChasesTelegraphsAndHitsThePlayer()
        {
            BuildArena(false);
            Health player = SpawnPlayer(new Vector3(0f, 1f, 4f));
            BruiserAgent bruiser = SpawnBruiser(new Vector3(0f, 1.1f, -6f));

            int windUps = 0;
            bool landed = false;
            bruiser.AttackStarted += _ => windUps++;
            bruiser.AttackLanded += (_, __) => landed = true;
            float startZ = player.transform.position.z;

            yield return WaitUntil(() => landed, 8f);

            Assert.Greater(windUps, 0, "never wound up an attack");
            Assert.IsTrue(landed, "the swing never landed");
            Assert.Less(player.Current, player.Max);
            yield return new WaitForSeconds(0.15f);
            Assert.Greater(player.transform.position.z, startZ, "the player should be knocked away from the bruiser");
        }

        [UnityTest]
        public IEnumerator PathsAroundAWallItCannotWalkThrough()
        {
            BuildArena(true);
            Health player = SpawnPlayer(new Vector3(0f, 1f, 6f));
            BruiserAgent bruiser = SpawnBruiser(new Vector3(0f, 1.1f, -6f));

            yield return WaitUntil(() => player.Current < player.Max, 8f);

            Assert.Less(player.Current, player.Max, "the bruiser never reached the player behind the wall");
            Assert.Greater(bruiser.transform.position.z, 0f, "it should have gone round to the player's side");
        }

        [UnityTest]
        public IEnumerator LocksOnWhenShotFromBeyondItsDetectionRange()
        {
            BuildArena(false, 80f);
            Health player = SpawnPlayer(new Vector3(0f, 1f, 25f));
            BruiserAgent bruiser = SpawnBruiser(new Vector3(0f, 1.1f, -25f));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(BruiserAgent.State.Wander, bruiser.CurrentState, "50 m away it should not notice the player yet");

            float startDistance = Vector3.Distance(bruiser.transform.position, player.transform.position);
            bruiser.GetComponent<Health>().ApplyDamage(new DamageInfo
            {
                Amount = 5f,
                Point = bruiser.transform.position,
                Direction = Vector3.back,
                Tags = DamageTags.Ranged,
                Source = player.gameObject
            });

            Assert.IsTrue(bruiser.IsProvoked);
            yield return new WaitForSeconds(3f);

            Assert.AreEqual(BruiserAgent.State.Chase, bruiser.CurrentState, "should still be chasing past its give up range");
            Assert.AreSame(player.transform, bruiser.Target);
            Assert.Less(Vector3.Distance(bruiser.transform.position, player.transform.position), startDistance - 8f, "should be closing in");
        }

        [UnityTest]
        public IEnumerator DamageFromSomethingElseDoesNotProvoke()
        {
            BuildArena(false, 80f);
            SpawnPlayer(new Vector3(0f, 1f, 25f));
            BruiserAgent bruiser = SpawnBruiser(new Vector3(0f, 1.1f, -25f));
            GameObject thorns = new GameObject("Thorns");
            spawned.Add(thorns);
            yield return null;

            bruiser.GetComponent<Health>().ApplyDamage(new DamageInfo { Amount = 5f, Point = bruiser.transform.position, Source = thorns });
            yield return new WaitForSeconds(0.3f);

            Assert.IsFalse(bruiser.IsProvoked);
            Assert.AreEqual(BruiserAgent.State.Wander, bruiser.CurrentState);
        }

        [UnityTest]
        public IEnumerator IgnoresAPlayerOutOfAggroRange()
        {
            BuildArena(false);
            SpawnPlayer(new Vector3(12f, 1f, 12f));
            BruiserAgent bruiser = SpawnBruiser(new Vector3(-12f, 1.1f, -12f));

            yield return new WaitForSeconds(1f);
            Assert.AreEqual(BruiserAgent.State.Wander, bruiser.CurrentState);
        }

        private static void ReadySlam(BruiserAgent bruiser)
        {
            typeof(BruiserAgent).GetField("nextSlamTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(bruiser, 0f);
        }

        private static void Hit(BruiserAgent bruiser, float stagger, float knockback)
        {
            bruiser.GetComponent<Health>().ApplyDamage(new DamageInfo
            {
                Amount = 1f,
                Point = bruiser.transform.position,
                Direction = Vector3.back,
                Knockback = knockback,
                Stagger = stagger,
                Tags = DamageTags.Melee
            });
        }

        [UnityTest]
        public IEnumerator CannotBeStunLockedByRepeatedHits()
        {
            BuildArena(false);
            BruiserAgent bruiser = SpawnBruiser(new Vector3(0f, 1.1f, 0f));
            HitReaction reaction = bruiser.GetComponent<HitReaction>();
            yield return null;

            Hit(bruiser, 0.3f, 0f);
            Assert.IsTrue(reaction.IsStaggered, "the first hit should still stagger him");
            yield return WaitUntil(() => !reaction.IsStaggered, 2f);

            Hit(bruiser, 0.3f, 0f);
            Assert.IsFalse(reaction.IsStaggered, "straight after a stagger he should shrug the next one off");
            Assert.IsTrue(bruiser.enabled, "his brain should keep running");

            yield return new WaitForSeconds(reaction.StaggerImmunity + 0.1f);
            Hit(bruiser, 0.3f, 0f);
            Assert.IsTrue(reaction.IsStaggered, "once the window passes he can be staggered again");
        }

        [UnityTest]
        public IEnumerator HeavySlamCannotBeInterruptedAndHitsHard()
        {
            BuildArena(false);
            Health player = SpawnPlayer(new Vector3(0f, 1f, 3.2f));
            BruiserAgent bruiser = SpawnBruiser(new Vector3(0f, 1.1f, 0f));
            ReadySlam(bruiser);
            HitReaction reaction = bruiser.GetComponent<HitReaction>();
            Rigidbody body = bruiser.GetComponent<Rigidbody>();

            yield return WaitUntil(() => bruiser.CurrentState == BruiserAgent.State.SlamWindUp, 3f);
            Assert.AreEqual(BruiserAgent.State.SlamWindUp, bruiser.CurrentState, "close by with the slam ready he should wind it up");
            Assert.IsNotNull(GameObject.Find("Slam Warning"), "the slam should be telegraphed on the ground");

            float health = player.Current;
            float start = Time.time;
            while (bruiser.CurrentState == BruiserAgent.State.SlamWindUp && Time.time - start < 3f)
            {
                Hit(bruiser, 1f, 20f);
                Assert.IsFalse(reaction.IsStaggered, "hits should not stagger him mid slam");
                Assert.IsTrue(bruiser.enabled, "hits should not switch his brain off mid slam");
                Assert.Less(new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude, 1f, "hits should not shove him mid slam");
                yield return new WaitForSeconds(0.1f);
            }

            yield return WaitUntil(() => player.Current < health, 1f);
            Assert.AreEqual(health - bruiser.SlamDamage, player.Current, 0.01f, "standing in the circle takes the full slam");
            Assert.IsNull(GameObject.Find("Slam Warning"), "the warning goes once the slam lands");
        }

        [UnityTest]
        public IEnumerator HeavySlamCanBeDodgedOnceItsSpotLocks()
        {
            BuildArena(false);
            Health player = SpawnPlayer(new Vector3(0f, 1f, 3.2f));
            BruiserAgent bruiser = SpawnBruiser(new Vector3(0f, 1.1f, 0f));
            ReadySlam(bruiser);

            yield return WaitUntil(() => bruiser.CurrentState == BruiserAgent.State.SlamWindUp, 3f);
            yield return new WaitForSeconds(bruiser.SlamAimTime + 0.1f);
            Vector3 locked = bruiser.SlamPoint;

            // Steps sideways out of the circle after the spot has stopped following
            Rigidbody body = player.GetComponent<Rigidbody>();
            body.position = new Vector3(bruiser.SlamRadius + 3f, 1f, 3.2f);
            player.transform.position = body.position;
            yield return new WaitForFixedUpdate();

            Assert.AreEqual(locked, bruiser.SlamPoint, "the spot should stay locked for the rest of the wind up");
            yield return WaitUntil(() => bruiser.CurrentState == BruiserAgent.State.Recover, 2f);
            Assert.AreEqual(BruiserAgent.State.Recover, bruiser.CurrentState, "the slam should land and leave him winded");
            Assert.AreEqual(player.Max, player.Current, "a dodge out of the circle takes no damage");
        }
    }
}
