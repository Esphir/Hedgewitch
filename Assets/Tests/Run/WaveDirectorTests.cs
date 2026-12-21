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

        private WaveDirector MakeDirector(bool withRooms = false, int roomsFrom = 2)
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
            director.EditorSetRooms(withRooms
                ? new List<MoorRoom> { MoorRoomTests.Load(MoorRoomTests.BogRoomPath), MoorRoomTests.Load(MoorRoomTests.GorseRoomPath) }
                : new List<MoorRoom>(), roomsFrom);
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
            MoorMistBorder mist = Object.FindAnyObjectByType<MoorMistBorder>();
            foreach (MistPath path in director.Paths)
            {
                Assert.IsFalse(path.IsOpen, "paths stay shut while the moor is uncleared");
                Assert.IsFalse(path.IsShown, "lanterns stay hidden during the fight");
                float into = Vector3.Dot(path.LanternPosition - path.Slot.Centre, path.Slot.Inward);
                Assert.Less(into, mist.Depth, "the lantern should stand in the mist, not on the fighting floor");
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
                Assert.IsTrue(path.IsShown, "lanterns show the choices once the moor is clear");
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

        // Takes the reward and the first path, then waits until the next level is standing
        private IEnumerator TakeAPath(WaveDirector director, Rigidbody player, MoorMistBorder border, int pathIndex = 0)
        {
            yield return MoveTo(player, director.Reward.transform.position + Vector3.up);
            Assert.AreEqual(WaveDirector.Phase.Choosing, director.CurrentPhase);
            bool arrived = false;
            System.Action<WaveDirector> mark = _ => arrived = true;
            director.Arrived += mark;
            yield return WalkInto(player, director.Paths[pathIndex], border.Depth);
            yield return WaitUntil(() => arrived, 2f);
            director.Arrived -= mark;
            Assert.IsTrue(arrived, "the next level should be reached");
            yield return WaitUntil(() => director.MistCover <= 0f, 1f);
        }

        [UnityTest]
        public IEnumerator After_the_house_moor_each_level_is_one_of_the_designers_rooms()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector(true);
            MoorMistBorder border = Object.FindAnyObjectByType<MoorMistBorder>();
            yield return null;
            Assert.IsNull(director.CurrentRoom, "the first level is the moor with the house");

            yield return ClearTheMoor(director, player);
            MoorMistBorder.Side arriveSide = MoorMistBorder.OppositeSide(director.Paths[0].Slot.Side);
            yield return TakeAPath(director, player, border);

            MoorRoom room = director.CurrentRoom;
            Assert.IsNotNull(room, "level two should be a handmade room");
            Assert.IsTrue(border.WrapsRoom, "the mist wraps the room");
            Assert.AreEqual(arriveSide, border.Nearest(room.Entry.position).Side, "the room turns so its entry faces the side she came in from");
            Assert.Less(FlatDistance(player.position, room.Entry.position), 0.6f, "she walks in at the room's entry");

            Assert.AreEqual(room.Exits.Count, director.Paths.Count, "one path for each of the room's doors");
            foreach (MistPath path in director.Paths)
            {
                float nearest = float.MaxValue;
                foreach (Transform exit in room.Exits)
                {
                    nearest = Mathf.Min(nearest, FlatDistance(path.Slot.Centre, exit.position));
                }

                Assert.Less(nearest, 3.5f, "each path opens at a door");
                Assert.IsFalse(path.IsOpen);
            }

            // Walking in starts the fight and every enemy appears on one of the room's spawn markers
            Dictionary<Health, Vector3> firstSeen = new Dictionary<Health, Vector3>();
            HashSet<Health> before = new HashSet<Health>(Object.FindObjectsByType<Health>());
            yield return MoveTo(player, room.transform.position + Vector3.up);
            for (int i = 0; i < director.WaveCount; i++)
            {
                float end = Time.time + 4f;
                while (!(director.Wave == i + 1 && !director.IsSpawning && director.AliveCount > 0) && Time.time < end)
                {
                    Note(firstSeen, before, player);
                    yield return null;
                }

                Note(firstSeen, before, player);
                KillEveryEnemy(player);
            }

            Assert.Greater(firstSeen.Count, 0, "the waves should spawn enemies");
            foreach (KeyValuePair<Health, Vector3> seen in firstSeen)
            {
                float nearest = float.MaxValue;
                foreach (MoorRoom.SpawnMarker marker in room.Spawns)
                {
                    nearest = Mathf.Min(nearest, FlatDistance(seen.Value, marker.point.position));
                }

                Assert.Less(nearest, 4f, $"an enemy appeared at {seen.Value}, away from every spawn marker");
            }

            yield return WaitUntil(() => director.Reward != null, 2f);
            Assert.IsNotNull(director.Reward);
            Assert.Less(FlatDistance(director.Reward.transform.position, room.Reward.position), 1f, "the reward waits by the stump");

            string first = room.name;
            yield return TakeAPath(director, player, border);
            Assert.IsNotNull(director.CurrentRoom, "later levels stay rooms");
            Assert.AreNotEqual(first, director.CurrentRoom.name, "the next room differs from the last");
            Assert.IsTrue(room == null, "the old room is cleared away");
        }

        [UnityTest]
        public IEnumerator A_big_wave_trickles_in_under_the_cap_on_enemies_up_at_once()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector();
#if UNITY_EDITOR
            director.EditorSetPressure(3f, 0f, 9, 0, 0, 4, 5f, 10f, 12f);
#endif
            yield return null;
            yield return MoveTo(player, new Vector3(4f, 1f, 0f));

            int most = 0;
            int killed = 0;
            float end = Time.time + 8f;
            while (Time.time < end && killed < 9)
            {
                most = Mathf.Max(most, director.AliveCount);
                if (director.AliveCount >= 4 || (!director.IsSpawning && director.AliveCount > 0))
                {
                    // Thin the field so the rest of the wave has room to come in
                    foreach (Health enemy in Object.FindObjectsByType<Health>())
                    {
                        if (enemy.gameObject != player.gameObject && enemy.IsAlive)
                        {
                            enemy.ApplyDamage(new DamageInfo { Amount = 1e6f, Point = enemy.transform.position });
                            killed++;
                            break;
                        }
                    }
                }

                yield return null;
            }

            Assert.LessOrEqual(most, 4, "no more than the cap should be up at once");
            Assert.GreaterOrEqual(killed, 9, "the whole wave should still arrive as others fall");
        }

        [UnityTest]
        public IEnumerator The_fight_starts_by_itself_soon_after_she_arrives()
        {
            BuildArena();
            SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector();
#if UNITY_EDITOR
            director.EditorSetPressure(30f, 0.5f, 2, 0, 0, 6, 5f, 10f, 12f);
#endif
            yield return null;
            yield return WaitUntil(() => director.Wave == 1, 2f);
            Assert.AreEqual(1, director.Wave, "standing still she still gets a fight after a moment");
        }

        [UnityTest]
        public IEnumerator An_enemy_with_a_limit_never_has_more_than_that_in_a_wave_or_up_at_once()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector();
#if UNITY_EDITOR
            // Budget for eight but only two may come, like the Clerk's limit of three
            director.EditorSetPressure(3f, 0f, 8, 0, 0, 9, 5f, 10f, 12f);
            director.EditorSetLimit(0, 2);
#endif
            yield return null;
            yield return MoveTo(player, new Vector3(4f, 1f, 0f));
            yield return WaitUntil(() => director.Wave == 1 && !director.IsSpawning, 4f);

            int most = 0;
            float end = Time.time + 1.5f;
            while (Time.time < end)
            {
                most = Mathf.Max(most, director.AliveCount);
                yield return null;
            }

            Assert.AreEqual(2, most, "the wave stops at the enemy's limit even with budget left");
        }

        [UnityTest]
        public IEnumerator Moor_enemies_appear_close_enough_to_be_on_screen()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector();
#if UNITY_EDITOR
            director.EditorSetPressure(3f, 0f, 4, 0, 0, 6, 5f, 10f, 12f);
#endif
            yield return null;
            yield return MoveTo(player, new Vector3(4f, 1f, 0f));
            yield return WaitUntil(() => director.Wave == 1 && !director.IsSpawning && director.AliveCount > 0, 3f);
            foreach (Health enemy in Object.FindObjectsByType<Health>())
            {
                if (enemy.gameObject != player.gameObject)
                {
                    Assert.LessOrEqual(FlatDistance(enemy.transform.position, player.position), 11f, "spawns should be within the camera's view");
                }
            }
        }

        [UnityTest]
        public IEnumerator A_run_can_start_inside_a_room()
        {
            BuildArena();
            Rigidbody player = SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector(true, 1);
            MoorMistBorder border = Object.FindAnyObjectByType<MoorMistBorder>();
            yield return null;

            MoorRoom room = director.CurrentRoom;
            Assert.IsNotNull(room, "the first level should be a room");
            Assert.IsTrue(border.WrapsRoom);
            Assert.AreEqual(MoorMistBorder.Side.South, border.Nearest(room.Entry.position).Side, "she walks in from the south");
            Assert.Less(FlatDistance(player.position, room.Entry.position), 0.6f, "she starts at the room's entry");
            Assert.AreEqual(WaveDirector.Phase.Waiting, director.CurrentPhase);
            Assert.AreEqual(room.Exits.Count, director.Paths.Count);

            yield return MoveTo(player, room.transform.position + Vector3.up);
            yield return WaitUntil(() => director.Wave == 1, 3f);
            Assert.AreEqual(1, director.Wave, "walking in starts the fight");
        }

        // Remembers where each new living enemy was first seen, skipping bodies from the last level
        private static void Note(Dictionary<Health, Vector3> firstSeen, HashSet<Health> before, Rigidbody player)
        {
            foreach (Health enemy in Object.FindObjectsByType<Health>())
            {
                if (enemy.gameObject != player.gameObject && enemy.IsAlive && !before.Contains(enemy) && !firstSeen.ContainsKey(enemy))
                {
                    firstSeen.Add(enemy, enemy.transform.position);
                }
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        [UnityTest]
        public IEnumerator Path_labels_draw_over_the_mist()
        {
            BuildArena();
            SpawnPlayer(new Vector3(0f, 1f, 0f));
            WaveDirector director = MakeDirector();
            MoorMistBorder border = Object.FindAnyObjectByType<MoorMistBorder>();
            yield return null;

            int mistQueue = 0;
            foreach (Renderer mist in border.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in mist.sharedMaterials)
                {
                    mistQueue = material != null ? Mathf.Max(mistQueue, material.renderQueue) : mistQueue;
                }
            }

            Assert.Greater(director.Paths.Count, 0);
            foreach (MistPath path in director.Paths)
            {
                TextMesh label = path.GetComponentInChildren<TextMesh>(true);
                Assert.IsNotNull(label, "each path names its reward");
                Material material = label.GetComponent<MeshRenderer>().sharedMaterial;
                Assert.Greater(material.renderQueue, mistQueue, "labels should draw after the mist");
                Assert.AreEqual((float)UnityEngine.Rendering.CompareFunction.Always, material.GetFloat("unity_GUIZTestMode"), "nothing in the scene should hide a label");
                Assert.AreEqual(label.font.material.mainTexture, material.mainTexture, "the label still uses the font's letters");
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
