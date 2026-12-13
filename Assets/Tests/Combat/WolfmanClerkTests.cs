// Play mode tests for the Wolfman pack surrounding and biting and the Clerk keeping its distance and spitting acid
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using AudioStudio;
using UnityEngine.TestTools;
using Hedgewitch.Combat.Testing;

namespace Hedgewitch.Combat.Tests
{
    public class WolfmanClerkTests
    {
        private const string WolfmanPrefabPath = "Assets/Prefabs/Enemies/Wolfman.prefab";
        private const string ClerkPrefabPath = "Assets/Prefabs/Enemies/Clerk.prefab";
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
            foreach (AcidPuddle puddle in Object.FindObjectsByType<AcidPuddle>())
            {
                Object.Destroy(puddle.gameObject);
            }
        }

        private void BuildArena(float size = 40f)
        {
            GameObject room = new GameObject("Test Room");
            spawned.Add(room);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(room.transform, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(size, 1f, size);

            NavMeshSurface surface = room.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        private Health SpawnPlayer(Vector3 position, float maxHealth = 500f)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(player);
            player.name = "Test Player";
            player.tag = "Player";
            player.transform.position = position;
            Rigidbody body = player.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            Health health = player.AddComponent<Health>();
            health.SetMaxHealth(maxHealth);
            player.AddComponent<HitReaction>();
            return health;
        }

        private T Spawn<T>(string path, Vector3 position) where T : Component
        {
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, $"{path} is missing");
            GameObject enemy = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(enemy);
            return enemy.GetComponent<T>();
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

        // Degrees round the player the pack covers measured as the full circle minus the widest empty gap
        private static float Spread(Transform player, List<WolfmanAgent> wolves)
        {
            List<float> angles = new List<float>();
            foreach (WolfmanAgent wolf in wolves)
            {
                if (wolf == null || wolf.CurrentState == WolfmanAgent.State.Wander || wolf.CurrentState == WolfmanAgent.State.Chase)
                {
                    continue;
                }

                Vector3 offset = wolf.transform.position - player.position;
                angles.Add(Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg);
            }

            if (angles.Count < 2)
            {
                return 0f;
            }

            angles.Sort();
            float widestGap = 360f - (angles[angles.Count - 1] - angles[0]);
            for (int i = 1; i < angles.Count; i++)
            {
                widestGap = Mathf.Max(widestGap, angles[i] - angles[i - 1]);
            }

            return 360f - widestGap;
        }

        [UnityTest]
        public IEnumerator APackSurroundsThePlayerAndOnlyAFewBiteAtOnce()
        {
            BuildArena();
            Health player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            Rigidbody playerBody = player.GetComponent<Rigidbody>();
            List<WolfmanAgent> wolves = new List<WolfmanAgent>();
            for (int i = 0; i < 5; i++)
            {
                wolves.Add(Spawn<WolfmanAgent>(WolfmanPrefabPath, new Vector3(-7f + i * 0.9f, 0.55f, -8f)));
            }

            List<float> bites = new List<float>();
            player.Damaged += (info, _) => bites.Add(info.Amount);

            int mostBiting = 0;
            float widestSpread = 0f;
            float end = Time.time + 8f;
            while (Time.time < end)
            {
                // Keeps the player standing still so only the wolves move
                playerBody.linearVelocity = Vector3.zero;
                playerBody.position = new Vector3(0f, playerBody.position.y, 0f);
                mostBiting = Mathf.Max(mostBiting, WolfmanAgent.BitersOn(player.transform));
                widestSpread = Mathf.Max(widestSpread, Spread(player.transform, wolves));
                yield return null;
            }

            float bruiserDamage = 12f;
#if UNITY_EDITOR
            bruiserDamage = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BruiserPrefabPath).GetComponent<BruiserAgent>().Damage;
#endif
            Assert.Greater(bites.Count, 1, "the pack should land several bites");
            foreach (float bite in bites)
            {
                Assert.Less(bite, bruiserDamage, "each bite should hurt less than a bruiser swing");
            }

            Assert.LessOrEqual(mostBiting, wolves[0].MaxBiters, "too many wolves bit at the same time");
            Assert.Greater(widestSpread, 150f, "the pack should spread round the player instead of bunching on one side");
        }

        [UnityTest]
        public IEnumerator OneWolfSpottingThePlayerCallsInItsPack()
        {
            BuildArena(90f);
            SpawnPlayer(new Vector3(0f, 1f, 0f));
            WolfmanAgent scout = Spawn<WolfmanAgent>(WolfmanPrefabPath, new Vector3(0f, 0.55f, -10f));
            WolfmanAgent packmate = Spawn<WolfmanAgent>(WolfmanPrefabPath, new Vector3(0f, 0.55f, -20f));
            WolfmanAgent stranger = Spawn<WolfmanAgent>(WolfmanPrefabPath, new Vector3(0f, 0.55f, -40f));

            yield return new WaitForSeconds(1f);

            Assert.AreNotEqual(WolfmanAgent.State.Wander, scout.CurrentState, "the close wolf should have spotted the player");
            Assert.AreNotEqual(WolfmanAgent.State.Wander, packmate.CurrentState, "a wolf near the scout should be called in although it cannot see the player");
            Assert.AreEqual(WolfmanAgent.State.Wander, stranger.CurrentState, "a wolf far from the pack should not hear the call");
        }

        [UnityTest]
        public IEnumerator TheSpawnerBringsAWholePackAtOnce()
        {
            BuildArena();
            GameObject holder = new GameObject("Spawner");
            spawned.Add(holder);
            EnemySpawner spawner = holder.AddComponent<EnemySpawner>();
            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(WolfmanPrefabPath);
#endif
            spawner.EditorConfigure(20, new Transform[0], new EnemySpawner.SpawnOption { name = "Wolfman Pack", prefab = prefab, groupSize = 5 });

            spawner.Spawn(0);
            yield return null;

            WolfmanAgent[] pack = Object.FindObjectsByType<WolfmanAgent>();
            foreach (WolfmanAgent wolf in pack)
            {
                spawned.Add(wolf.gameObject);
            }

            Assert.AreEqual(5, pack.Length);
            Assert.AreEqual(5, spawner.AliveCount);
            foreach (WolfmanAgent wolf in pack)
            {
                StringAssert.EndsWith("(Pack 1)", wolf.name, "all five should be named as one pack");
            }

            spawner.Spawn(0);
            yield return null;
            int secondPack = 0;
            foreach (WolfmanAgent wolf in Object.FindObjectsByType<WolfmanAgent>())
            {
                spawned.Add(wolf.gameObject);
                secondPack += wolf.name.EndsWith("(Pack 2)") ? 1 : 0;
            }

            Assert.AreEqual(5, secondPack, "the next press should bring a second pack");
        }

        [UnityTest]
        public IEnumerator TheClerkSpitsAcidThatHitsAStandingPlayerAndLeavesAPuddle()
        {
            BuildArena();
            Health player = SpawnPlayer(new Vector3(0f, 1f, 8f));
            ClerkAgent clerk = Spawn<ClerkAgent>(ClerkPrefabPath, new Vector3(0f, 0.95f, 0f));

            AcidPuddle puddle = null;
            int globs = 0;
            clerk.GlobLaunched += (_, __) => globs++;
            clerk.GlobBurst += (_, __, pool) => puddle = puddle != null ? puddle : pool;
            DamageTags tags = DamageTags.None;
            player.Damaged += (info, _) => tags |= info.Tags;

            yield return WaitUntil(() => puddle != null, 6f);

            Assert.Greater(globs, 0, "the Clerk never spat");
            Assert.IsNotNull(puddle, "the glob should leave an acid puddle where it lands");
            Assert.Less(player.Current, player.Max, "the glob should hit a player who stands still");
            Assert.IsTrue((tags & DamageTags.Acid) != 0, "the hit should count as acid");
            Assert.IsTrue((tags & DamageTags.Melee) == 0, "the glob is not a melee hit");
        }

        [UnityTest]
        public IEnumerator TheClerkBacksAwayFromAPlayerWhoGetsTooClose()
        {
            BuildArena();
            Health player = SpawnPlayer(new Vector3(0f, 1f, 2.5f));
            ClerkAgent clerk = Spawn<ClerkAgent>(ClerkPrefabPath, new Vector3(0f, 0.95f, 0f));
            float start = Vector3.Distance(clerk.transform.position, player.transform.position);

            yield return new WaitForSeconds(2f);

            float after = Vector3.Distance(clerk.transform.position, player.transform.position);
            Assert.Greater(after, start + 1.5f, "the Clerk should back off to spitting range");
        }

        [UnityTest]
        public IEnumerator TheClerkHoldsItsRangeInsteadOfClosingIn()
        {
            BuildArena();
            Health player = SpawnPlayer(new Vector3(0f, 1f, 9f));
            ClerkAgent clerk = Spawn<ClerkAgent>(ClerkPrefabPath, new Vector3(0f, 0.95f, 0f));
            float closest = float.MaxValue;
            float end = Time.time + 4f;
            while (Time.time < end)
            {
                closest = Mathf.Min(closest, Vector3.Distance(clerk.transform.position, player.transform.position));
                yield return null;
            }

            Assert.AreNotEqual(ClerkAgent.State.Wander, clerk.CurrentState, "the Clerk should have noticed the player");
            Assert.Greater(closest, clerk.FleeRange, "the Clerk should never walk up to the player");
        }

        [UnityTest]
        public IEnumerator AnAcidPuddleBurnsWhileThePlayerStandsInItThenDriesUp()
        {
            BuildArena();
            Health player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            Health bystander = SpawnPlayer(new Vector3(5f, 1f, 0f));
            AcidPuddle puddle = AcidPuddle.Create(Vector3.zero, null);
            puddle.Configure(1.4f, 1.5f, 3f, 0.25f, null);
            int burns = 0;
            puddle.Burned += (_, __) => burns++;

            yield return new WaitForSeconds(1.1f);
            Assert.GreaterOrEqual(burns, 3, "standing in acid should burn on repeat");
            Assert.AreEqual(bystander.Max, bystander.Current, "acid should not reach someone standing clear of it");

            yield return new WaitForSeconds(0.8f);
            Assert.IsTrue(puddle == null, "the puddle should dry up");
            float hurt = player.Current;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(hurt, player.Current, "no burning once the puddle is gone");
        }

        [UnityTest]
        public IEnumerator TheAcidSplatIsHeardWhereTheGlobLands()
        {
            BuildArena();
            SpawnPlayer(new Vector3(0f, 1f, 8f));
            ClerkAgent clerk = Spawn<ClerkAgent>(ClerkPrefabPath, new Vector3(0f, 0.95f, 0f));
            SoundEvent splat = clerk.GetComponent<Hedgewitch.Audio.Hooks.EnemyAudio>().Profile.Impact;
            Assert.IsNotNull(splat, "the Clerk should have an acid splat sound");

            Vector3? landed = null;
            Vector3? heard = null;
            clerk.GlobBurst += (_, point, __) => landed ??= point;
            System.Action<AudioActivity.Entry> listen = entry =>
            {
                if (entry.Sound == splat && heard == null)
                {
                    heard = entry.Position;
                }
            };

            AudioActivity.Reported += listen;
            try
            {
                yield return WaitUntil(() => landed != null, 6f);
            }
            finally
            {
                AudioActivity.Reported -= listen;
            }

            Assert.IsNotNull(landed, "the Clerk never landed a glob");
            Assert.IsNotNull(heard, "the splat should play when the glob lands");
            Assert.Less(Vector3.Distance(landed.Value, heard.Value), 0.01f, "the splat should come from where the glob landed");
        }

#if UNITY_EDITOR
        [Test]
        public void TheNewEnemiesAreBuiltWithTheirSounds()
        {
            GameObject wolf = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(WolfmanPrefabPath);
            GameObject clerk = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ClerkPrefabPath);
            GameObject bruiser = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BruiserPrefabPath);
            Assert.IsNotNull(wolf);
            Assert.IsNotNull(clerk);

            Assert.Less(wolf.GetComponent<Health>().Max, bruiser.GetComponent<Health>().Max, "wolves are smaller than the bruiser");
            Assert.Less(wolf.GetComponent<WolfmanAgent>().Damage, bruiser.GetComponent<BruiserAgent>().Damage);

            Hedgewitch.Audio.EnemySfxProfile wolfSounds = wolf.GetComponent<Hedgewitch.Audio.Hooks.EnemyAudio>().Profile;
            Hedgewitch.Audio.EnemySfxProfile clerkSounds = clerk.GetComponent<Hedgewitch.Audio.Hooks.EnemyAudio>().Profile;
            Assert.IsNotNull(wolfSounds);
            Assert.IsNotNull(clerkSounds);
            Assert.IsNotNull(clerkSounds.WindUp, "the Clerk should have a charge sound before it spits");
            Assert.IsNotNull(clerkSounds.Impact, "the Clerk should have a splat for when its acid lands");
            Assert.IsNotNull(wolfSounds.WindUp, "the Wolfman should warn before it bites");
        }
#endif
    }
}
