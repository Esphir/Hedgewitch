// Play mode tests that bog and rock catch the witch and enemies, deep water only a dash crosses and knockback into a wall slams
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Hedgewitch.Vacuum.Demo;

namespace Hedgewitch.Combat.Tests
{
    public class GroundZoneTests
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private readonly List<Object> spawned = new List<Object>();

        private GameObject player;
        private Rigidbody body;
        private PlayerDash dash;
        private HitReaction reaction;
        private IsometricPlayerController walker;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(floor);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);

            GameObject view = new GameObject("Test Camera");
            spawned.Add(view);
            view.tag = "MainCamera";
            view.AddComponent<Camera>();
            view.AddComponent<AudioListener>();
            view.transform.SetPositionAndRotation(new Vector3(0f, 12f, -12f), Quaternion.Euler(45f, 0f, 0f));

#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, "Player prefab is missing");
            player = Object.Instantiate(prefab, new Vector3(0f, 1.05f, 0f), Quaternion.identity);
            spawned.Add(player);
#endif
            body = player.GetComponent<Rigidbody>();
            dash = player.GetComponent<PlayerDash>();
            reaction = player.GetComponent<HitReaction>();
            walker = player.GetComponent<IsometricPlayerController>();
            WeaponInventory inventory = player.GetComponent<WeaponInventory>();
            inventory.Equip(inventory.GetWeapon<MusketWeapon>().Slot);

            yield return null;
            yield return new WaitForFixedUpdate();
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
        }

        private GroundZone Zone(GroundZone.Kind kind, Vector3 centre, Vector2 size)
        {
            GameObject host = new GameObject($"{kind} Zone");
            spawned.Add(host);
            host.transform.position = centre;
            BoxCollider area = host.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.size = new Vector3(size.x, 2f, size.y);
            area.center = Vector3.up;
            GroundZone zone = host.AddComponent<GroundZone>();
#if UNITY_EDITOR
            zone.EditorConfigure(kind);
#endif
            return zone;
        }

        // Holds the stick a way for a while and reports whether she ever stumbled
        private IEnumerator Walk(Vector2 stick, float seconds, System.Action<bool> tripped)
        {
            bool stumbled = false;
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = stick });
                float end = Time.time + seconds;
                while (Time.time < end)
                {
                    yield return null;
                    stumbled |= reaction.IsStaggered;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }

            tripped(stumbled);
        }

        // Deep water three metres across starting at from, blocking walking like a room's channel
        private GameObject Water(float from, float width)
        {
            GameObject block = new GameObject("Deep Water Block") { layer = 2 };
            spawned.Add(block);
            block.transform.position = new Vector3(0f, 0.6f, from + width * 0.5f);
            block.AddComponent<BoxCollider>().size = new Vector3(10f, 1.2f, width);
            block.AddComponent<DashGap>();
            return block;
        }

        private GameObject Wolf(Vector3 position)
        {
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Wolfman.prefab");
            Assert.IsNotNull(prefab, "Wolfman prefab is missing");
            GameObject wolf = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(wolf);
            return wolf;
#else
            return null;
#endif
        }

        [UnityTest]
        public IEnumerator Deep_water_stops_her_walking_but_a_dash_carries_her_over()
        {
            Water(1.5f, 3f);
            bool stumbled = false;
            yield return Walk(new Vector2(0f, 1f), 1.2f, value => stumbled = value);
            Assert.Less(player.transform.position.z, 1.5f, "walking should stop at the water's edge");

            Assert.IsTrue(dash.TryDash(Vector3.forward));
            yield return new WaitForSeconds(dash.Duration + 0.3f);
            Assert.Greater(player.transform.position.z, 4.5f, "a dash from the edge should land on the far bank");

            // And she cannot walk back in from the far side either
            yield return Walk(new Vector2(0f, -1f), 1f, value => stumbled = value);
            Assert.Greater(player.transform.position.z, 4.5f, "the far bank's edge holds too");
        }

        [UnityTest]
        public IEnumerator A_dash_that_falls_short_puts_her_back_on_a_bank()
        {
            GameObject water = Water(1.5f, 8f);
            Assert.IsTrue(dash.TryDash(Vector3.forward));
            yield return new WaitForSeconds(dash.Duration + 0.3f);

            Bounds deep = water.GetComponent<BoxCollider>().bounds;
            float z = player.transform.position.z;
            Assert.IsTrue(z < deep.min.z + 0.05f || z > deep.max.z - 0.05f, $"she should be on a bank, not stood in the water at z {z}");
        }

        [UnityTest]
        public IEnumerator Bog_slows_enemies_and_rock_trips_them_too()
        {
            Zone(GroundZone.Kind.Bog, new Vector3(10f, 0f, 0f), new Vector2(4f, 4f));
            GameObject wolf = Wolf(new Vector3(10f, 1f, 0f));
            GroundEnemyAgent agent = wolf.GetComponent<GroundEnemyAgent>();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.Less(agent.GroundScale, 0.9f, "an enemy wading the bog should be slowed");

            Zone(GroundZone.Kind.Rock, new Vector3(-10f, 0f, 0f), new Vector2(6f, 6f));
            Rigidbody body = wolf.GetComponent<Rigidbody>();
            HitReaction wolfReaction = wolf.GetComponent<HitReaction>();
            agent.enabled = false;
            body.position = new Vector3(-12f, 1f, 0f);
            wolf.transform.position = body.position;
            bool stumbled = false;
            float end = Time.time + 0.8f;
            while (Time.time < end)
            {
                body.linearVelocity = new Vector3(3f, body.linearVelocity.y, 0f);
                yield return new WaitForFixedUpdate();
                stumbled |= wolfReaction.IsStaggered;
            }

            Assert.IsTrue(stumbled, "an enemy running over loose rock should trip");
        }

        [UnityTest]
        public IEnumerator Knocking_an_enemy_into_a_wall_slams_it_for_extra_damage()
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(wall);
            wall.transform.position = new Vector3(20f, 1f, 2.2f);
            wall.transform.localScale = new Vector3(4f, 2f, 0.5f);

            Health against = Dummy(new Vector3(20f, 1.05f, 0f));
            Health open = Dummy(new Vector3(20f, 1.05f, -12f));
            yield return new WaitForFixedUpdate();

            DamageInfo shove = new DamageInfo { Amount = 1f, Direction = Vector3.forward, Knockback = 6f, Stagger = 0.3f };
            against.ApplyDamage(shove);
            open.ApplyDamage(shove);
            yield return new WaitForSeconds(0.6f);

            Assert.AreEqual(open.Max - 1f, open.Current, 0.01f, "knockback into open ground costs only the hit");
            Assert.Less(against.Current, against.Max - 5f, "knockback into a wall should slam for extra damage");
        }

        private Health Dummy(Vector3 position)
        {
            GameObject dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(dummy);
            dummy.transform.position = position;
            Rigidbody body = dummy.AddComponent<Rigidbody>();
            body.freezeRotation = true;
            body.mass = 45f;
            Health health = dummy.AddComponent<Health>();
            health.SetMaxHealth(100f);
            dummy.AddComponent<HitReaction>();
            return health;
        }

        [UnityTest]
        public IEnumerator Bog_slows_the_witch_only_while_she_wades()
        {
            Zone(GroundZone.Kind.Bog, player.transform.position - Vector3.up, new Vector2(6f, 6f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.Less(walker.GroundScale, 0.9f, "wading should slow her");

            body.position = new Vector3(15f, 1.05f, 0f);
            player.transform.position = body.position;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1f, walker.GroundScale, 0.001f, "out of the bog she walks at full speed");
        }

        [UnityTest]
        public IEnumerator Walking_onto_rock_trips_the_witch()
        {
            Zone(GroundZone.Kind.Rock, new Vector3(0f, 0f, 3.5f), new Vector2(10f, 3f));
            int trips = 0;
            System.Action<GroundZone, GameObject> count = (_, who) => trips += who == player ? 1 : 0;
            GroundZone.Tripped += count;
            try
            {
                bool stumbled = false;
                yield return Walk(new Vector2(0f, 1f), 1.5f, value => stumbled = value);
                Assert.Greater(player.transform.position.z, 2f, "she should have walked onto the rock");
                Assert.IsTrue(stumbled, "walking onto rock should trip her");
                Assert.AreEqual(1, trips, "one trip per crossing thanks to the grace after it");
            }
            finally
            {
                GroundZone.Tripped -= count;
            }
        }

        [UnityTest]
        public IEnumerator Dashing_over_rock_never_trips_the_witch()
        {
            Zone(GroundZone.Kind.Rock, new Vector3(0f, 0f, 2.5f), new Vector2(10f, 2f));
            int trips = 0;
            System.Action<GroundZone, GameObject> count = (_, who) => trips += who == player ? 1 : 0;
            GroundZone.Tripped += count;
            try
            {
                Assert.IsTrue(dash.TryDash(Vector3.forward));
                bool stumbled = false;
                float end = Time.time + dash.Duration + 0.6f;
                while (Time.time < end)
                {
                    yield return null;
                    stumbled |= reaction.IsStaggered;
                }

                Assert.Greater(player.transform.position.z, 3.5f, "the dash should carry her past the rock");
                Assert.IsFalse(stumbled, "dashing over rock should never trip her");
                Assert.AreEqual(0, trips);
            }
            finally
            {
                GroundZone.Tripped -= count;
            }
        }
    }
}
