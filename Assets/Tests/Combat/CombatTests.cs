// Play mode tests for broom strings musket reload weapon switching and hit reactions
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hedgewitch.Vacuum;

namespace Hedgewitch.Combat.Tests
{
    // Fake input aim and body for tests
    public class TestCombatDriver : MonoBehaviour, ICombatInput, ICombatAim, ICombatMotor
    {
        public bool HoldPrimary;
        public Vector3 AimOffset = Vector3.forward * 5f;

        private bool primaryQueued;
        private bool secondaryQueued;
        private int slotQueued = -1;

        public bool HasAim => true;

        public Vector3 AimPoint => transform.position + AimOffset;

        public Vector3 AimPointAtHeight(float height) => AimPoint;

        public bool TryGetAimSurface(out Vector3 point, out Vector3 normal)
        {
            point = AimPoint;
            normal = Vector3.up;
            return false;
        }

        public void PressPrimary() => primaryQueued = true;

        public void PressSecondary() => secondaryQueued = true;

        public void SelectSlot(int index) => slotQueued = index;

        public CombatInputFrame ReadCombatInput()
        {
            CombatInputFrame frame = new CombatInputFrame
            {
                PrimaryPressed = primaryQueued,
                PrimaryHeld = HoldPrimary || primaryQueued,
                SecondaryPressed = secondaryQueued,
                SecondaryHeld = secondaryQueued,
                SelectSlot = slotQueued,
                CycleSlot = 0
            };

            primaryQueued = false;
            secondaryQueued = false;
            slotQueued = -1;
            return frame;
        }

        public void HoldFacing(Vector3 direction, float seconds)
        {
        }

        public void HoldMoveScale(float scale, float seconds)
        {
        }

        public void Lunge(Vector3 velocity, float seconds)
        {
        }

        public void Dash(Vector3 velocity, float seconds)
        {
        }
    }

    // Fake AI brain to check stagger switches it off
    public class TestBrain : MonoBehaviour
    {
    }

    public class TestGloveAbility : MonoBehaviour, IGloveAbility
    {
        public int Presses;

        public string AbilityName => "Test";

        public bool IsBusy => false;

        public void TickInput(GlovesItem gloves, in CombatInputFrame input)
        {
            if (input.PrimaryPressed)
            {
                Presses++;
            }
        }

        public void Cancel(GlovesItem gloves)
        {
        }
    }

    public class CombatTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<DamageInfo> hits = new List<DamageInfo>();

        private GameObject player;
        private TestCombatDriver driver;
        private WeaponInventory inventory;

        [SetUp]
        public void SetUp()
        {
            HitStop.Enabled = false;
            hits.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null)
                {
                    Object.DestroyImmediate(spawned[i]);
                }
            }

            spawned.Clear();
            HitStop.Enabled = true;
            Time.timeScale = 1f;
            VacuumRegistry.Clear();
        }

        private void CreatePlayer()
        {
            player = new GameObject("Test Player");
            spawned.Add(player);

            driver = player.AddComponent<TestCombatDriver>();
            inventory = player.AddComponent<WeaponInventory>();
            inventory.SetSources(driver, driver, driver);
            inventory.HitLanded += (weapon, target, info, result) => hits.Add(info);
        }

        private T AddWeapon<T>(string name) where T : Weapon
        {
            GameObject host = new GameObject(name);
            host.transform.SetParent(player.transform, false);
            T weapon = host.AddComponent<T>();
            inventory.AddWeapon(weapon);
            return weapon;
        }

        private (Rigidbody body, Health health, HitReaction reaction) CreateEnemy(Vector3 position, float maxHealth = 1000f)
        {
            GameObject enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            enemy.name = "Test Enemy";
            enemy.transform.position = position;
            spawned.Add(enemy);

            Rigidbody body = enemy.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.freezeRotation = true;
            body.mass = 45f;
            body.linearDamping = 3f;

            Health health = enemy.AddComponent<Health>();
            health.SetMaxHealth(maxHealth);
            HitReaction reaction = enemy.AddComponent<HitReaction>();
            return (body, health, reaction);
        }

        private IEnumerator WaitForHits(int count, float timeout = 1.5f)
        {
            float start = Time.time;
            while (hits.Count < count && Time.time - start < timeout)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Three_sweeps_chain_and_the_last_knocks_the_enemy_up_and_back()
        {
            CreatePlayer();
            BroomWeapon broom = AddWeapon<BroomWeapon>("Broom");
            (Rigidbody body, Health health, _) = CreateEnemy(new Vector3(0f, 0f, 1.2f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(1);
            Assert.AreEqual(1, hits.Count, "the first swing should land");
            Assert.IsFalse(hits[0].HasTag(DamageTags.Finisher), "the first swing is not a finisher");
            Assert.AreEqual(0f, hits[0].Launch, "ordinary swings should not knock up");
            Assert.Less(body.linearVelocity.y, 0.01f);

            driver.PressPrimary();
            yield return WaitForHits(2);
            Assert.AreEqual(2, hits.Count, "the second swing should chain from the first");
            Assert.AreEqual(1, broom.ComboIndex, "the string should be on its second step");

            driver.PressPrimary();
            yield return WaitForHits(3);
            Assert.AreEqual(3, hits.Count, "the third swing should chain from the second");
            Assert.IsTrue(hits[2].HasTag(DamageTags.Finisher), "the third sweep is the finisher");

            yield return new WaitForFixedUpdate();
            Assert.Greater(body.linearVelocity.y, 1.5f, "the finisher should knock the enemy up");
            Assert.Greater(body.linearVelocity.z, 2f, "the finisher should knock the enemy back, away from the witch");
            Assert.Less(health.Current, health.Max, "the hits should have hurt");
        }

        [UnityTest]
        public IEnumerator The_stab_reaches_farther_than_a_sweep()
        {
            CreatePlayer();
            BroomWeapon broom = AddWeapon<BroomWeapon>("Broom");
            CreateEnemy(new Vector3(0f, 0f, 3.4f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, hits.Count, "a sweep should fall short of an enemy this far away");

            driver.PressSecondary();
            yield return WaitForHits(1);
            Assert.AreEqual(1, hits.Count, "right click should stab and reach the enemy");
            Assert.AreEqual(BroomAttack.Stab, broom.CurrentAttack);
            Assert.AreEqual(0f, hits[0].Launch, "the stab pushes back without knocking up");
        }

        [UnityTest]
        public IEnumerator Holding_left_click_spins_without_letting_go_and_hits_all_round()
        {
            CreatePlayer();
            BroomWeapon broom = AddWeapon<BroomWeapon>("Broom");
            CreateEnemy(new Vector3(0f, 0f, -1.4f));
            CreateEnemy(new Vector3(1.4f, 0f, 0f));
            int spins = 0;
            broom.SwingStarted += (weapon, _) => spins += weapon.CurrentAttack == BroomAttack.Spin ? 1 : 0;
            yield return null;
            inventory.Equip(0);

            driver.HoldPrimary = true;
            driver.PressPrimary();
            yield return new WaitForSeconds(broom.Moveset.spinChargeTime * 0.6f);
            Assert.Greater(broom.SpinChargeProgress, 0f, "holding should charge the spin");
            Assert.AreEqual(0, hits.Count, "the opening sweep should not reach behind the witch");

            yield return WaitForHits(2);
            Assert.IsTrue(driver.HoldPrimary, "the button is still held");
            Assert.AreEqual(BroomAttack.Spin, broom.CurrentAttack, "holding long enough should spin");
            Assert.AreEqual(2, hits.Count, "the spin should hit the enemies behind and beside the witch");

            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(1, spins, "keeping the button held should not spin again");
            driver.HoldPrimary = false;
        }

        [UnityTest]
        public IEnumerator A_quick_tap_does_not_spin()
        {
            CreatePlayer();
            BroomWeapon broom = AddWeapon<BroomWeapon>("Broom");
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(BroomAttack.Sweep, broom.CurrentAttack, "a tap only sweeps");
            Assert.AreEqual(0f, broom.SpinChargeProgress);
        }

        [UnityTest]
        public IEnumerator A_swing_does_not_reach_behind_the_witch()
        {
            CreatePlayer();
            AddWeapon<BroomWeapon>("Broom");
            CreateEnemy(new Vector3(0f, 0f, -1.4f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, hits.Count, "an enemy behind the swing should not be hit");
        }

        [UnityTest]
        public IEnumerator The_musket_fires_once_then_must_reload()
        {
            CreatePlayer();
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.ReloadTime = 0.4f;
            int dryFires = 0;
            musket.DryFired += _ => dryFires++;

            (_, Health health, _) = CreateEnemy(new Vector3(0f, 0f, 8f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(1);
            Assert.AreEqual(1, hits.Count, "the ball should hit the enemy");
            Assert.IsTrue(hits[0].HasTag(DamageTags.Ranged));
            Assert.AreEqual(health.Max - musket.Damage, health.Current, 0.01f);
            Assert.IsFalse(musket.IsLoaded, "firing should empty the musket");

            driver.PressPrimary();
            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(1, hits.Count, "an empty musket should not fire");
            Assert.AreEqual(1, dryFires, "pulling the trigger on an empty musket should only click");

            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(musket.IsLoaded, "the musket should have reloaded");

            driver.PressPrimary();
            yield return WaitForHits(2);
            Assert.AreEqual(2, hits.Count, "a reloaded musket should fire again");
        }

        [UnityTest]
        public IEnumerator The_lob_bursts_where_it_lands_and_catches_everything_nearby()
        {
            CreatePlayer();
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.Mode = MusketMode.Lob;
            driver.AimOffset = Vector3.forward * 6f;
            CreateEnemy(new Vector3(0f, 0f, 6f));
            CreateEnemy(new Vector3(1.8f, 0f, 6f));
            int shells = 0;
            musket.ShellLaunched += (_, _) => shells++;
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(2, 2f);
            Assert.AreEqual(1, shells, "one shell should be thrown");
            Assert.AreEqual(2, hits.Count, "the blast should catch both enemies");
            Assert.IsTrue(hits[0].HasTag(DamageTags.Ranged));
            Assert.Greater(hits[0].Launch, 0f, "the blast throws enemies up");
            Assert.IsFalse(musket.IsLoaded, "the lob uses the shot");
        }

        [UnityTest]
        public IEnumerator The_spray_fires_several_pellets_but_falls_short_far_away()
        {
            CreatePlayer();
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.Mode = MusketMode.Spray;
            int balls = 0;
            musket.BallLaunched += (_, _) => balls++;
            CreateEnemy(new Vector3(0f, 0f, 3f));
            CreateEnemy(new Vector3(0f, 0f, 20f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(musket.Spray.pellets, balls, "every pellet should leave the barrel");
            Assert.GreaterOrEqual(hits.Count, 2, "several pellets should hit the close enemy");
            foreach (DamageInfo hit in hits)
            {
                Assert.Less(hit.Point.z, 10f, "no pellet should reach the far enemy");
                Assert.AreEqual(musket.Spray.damage, hit.Amount, 0.01f);
            }
        }

        // Witch with a real 2 m body so the shot's hit column is measured from her feet
        private MusketWeapon CreateGunner()
        {
            CreatePlayer();
            CapsuleCollider body = player.AddComponent<CapsuleCollider>();
            body.height = 2f;
            body.radius = 0.4f;
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            driver.AimOffset = Vector3.forward * 8f;
            return musket;
        }

        private GameObject CreateBlock(Vector3 position, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Test Block";
            block.transform.position = position;
            block.transform.localScale = size;
            spawned.Add(block);
            return block;
        }

        [UnityTest]
        public IEnumerator The_musket_hits_short_and_tall_enemies_on_the_aim_line()
        {
            MusketWeapon musket = CreateGunner();
            musket.ReloadTime = 0.1f;

            // Wolfman sized enemy standing well below barrel height
            (Rigidbody shortBody, _, _) = CreateEnemy(new Vector3(0f, -0.7f, 8f));
            shortBody.transform.localScale = new Vector3(0.6f, 0.3f, 0.6f);
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(1);
            Assert.AreEqual(1, hits.Count, "a short enemy on the line should be hit even though the ball flies over its head");
            Object.DestroyImmediate(shortBody.gameObject);

            // Tall enemy whose body starts above the barrel
            CreateEnemy(new Vector3(0f, 1.6f, 8f));
            yield return new WaitForSeconds(0.3f);
            driver.PressPrimary();
            yield return WaitForHits(2);
            Assert.AreEqual(2, hits.Count, "an enemy high above the barrel on the line should be hit");
        }

        [UnityTest]
        public IEnumerator Walls_block_musket_shots_but_low_rocks_do_not()
        {
            MusketWeapon musket = CreateGunner();
            musket.ReloadTime = 0.1f;
            (Rigidbody enemy, _, _) = CreateEnemy(new Vector3(0f, -0.7f, 8f));
            enemy.transform.localScale = new Vector3(0.6f, 0.3f, 0.6f);

            // Rock below barrel height between the witch and the enemy
            GameObject rock = CreateBlock(new Vector3(0f, -0.7f, 4f), new Vector3(1.5f, 0.6f, 1f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(1);
            Assert.AreEqual(1, hits.Count, "a low rock should not stop the shot");
            Object.DestroyImmediate(rock);

            // Wall taller than the witch
            CreateBlock(new Vector3(0f, 0.5f, 4f), new Vector3(4f, 3f, 0.4f));
            yield return new WaitForSeconds(0.3f);
            driver.PressPrimary();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1, hits.Count, "a wall should stop the shot before it reaches the enemy");
        }

        [UnityTest]
        public IEnumerator Spray_pellets_hit_short_enemies_on_the_aim_line()
        {
            MusketWeapon musket = CreateGunner();
            musket.Mode = MusketMode.Spray;
            (Rigidbody enemy, _, _) = CreateEnemy(new Vector3(0f, -0.7f, 3f));
            enemy.transform.localScale = new Vector3(0.8f, 0.3f, 0.8f);
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return new WaitForSeconds(0.6f);
            Assert.GreaterOrEqual(hits.Count, 2, "pellets should hit a short enemy close in front");
        }

        [UnityTest]
        public IEnumerator The_gloves_do_nothing_until_an_upgrade_gives_them_an_ability()
        {
            CreatePlayer();
            GlovesItem gloves = AddWeapon<GlovesItem>("Gloves");
            CreateEnemy(new Vector3(0f, 0f, 1.2f));
            int emptyUses = 0;
            gloves.UsedWithoutAbility += _ => emptyUses++;
            yield return null;
            inventory.Equip(0);
            Assert.AreEqual(WeaponSlot.Utility, gloves.Slot);

            driver.PressPrimary();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0, hits.Count, "the gloves have no attack");
            Assert.AreEqual(1, emptyUses);

            TestGloveAbility ability = gloves.gameObject.AddComponent<TestGloveAbility>();
            gloves.AddAbility(ability);
            driver.PressPrimary();
            yield return null;
            yield return null;
            Assert.AreEqual(1, ability.Presses, "an added ability should get the button presses");
            Assert.AreEqual(1, emptyUses);
        }

#if UNITY_EDITOR
        [Test]
        public void The_player_belt_is_broom_musket_then_gloves()
        {
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            Assert.IsNotNull(prefab);
            WeaponInventory belt = prefab.GetComponent<WeaponInventory>();
            Assert.AreEqual(3, belt.Weapons.Count);
            Assert.IsInstanceOf<BroomWeapon>(belt.Weapons[0]);
            Assert.IsInstanceOf<MusketWeapon>(belt.Weapons[1]);
            Assert.IsInstanceOf<GlovesItem>(belt.Weapons[2], "the gloves take the vacuum's place");

            VacuumWeapon vacuum = prefab.GetComponentInChildren<VacuumWeapon>(true);
            Assert.IsTrue(vacuum == null || !vacuum.gameObject.activeSelf, "the vacuum is on the back burner");
        }

        [Test]
        public void The_broom_moveset_has_a_sweep_stab_and_spin()
        {
            MeleeMoveset moveset = UnityEditor.AssetDatabase.LoadAssetAtPath<MeleeMoveset>("Assets/Settings/Combat/BroomMoveset.asset");
            Assert.IsNotNull(moveset);
            Assert.Greater(moveset.sweepCombo.Length, 0);
            Assert.Greater(moveset.stabCombo.Length, 0);
            Assert.Greater(moveset.spinCombo.Length, 0);
            Assert.AreEqual(360f, moveset.spinCombo[0].arc, "the spin hits all the way round");
        }
#endif

        [UnityTest]
        public IEnumerator Number_keys_swap_the_weapon_in_hand()
        {
            CreatePlayer();

            GameObject rig = new GameObject("Test Vacuum Rig");
            rig.transform.SetParent(player.transform, false);
            GameObject nozzleHost = new GameObject("Test Nozzle");
            nozzleHost.transform.SetParent(rig.transform, false);
            nozzleHost.AddComponent<VacuumNozzle>();
            VacuumSettings settings = VacuumSettings.CreateDefault();
            VacuumController controller = rig.AddComponent<VacuumController>();
            controller.Settings = settings;

            BroomWeapon broom = AddWeapon<BroomWeapon>("Broom");
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            VacuumWeapon vacuum = AddWeapon<VacuumWeapon>("Vacuum");
            Assert.AreEqual(controller, vacuum.Controller, "the vacuum weapon should find the player's vacuum");

            yield return null;
            Assert.AreEqual(broom, inventory.Current, "slot 1 is in hand at the start");

            driver.SelectSlot(1);
            yield return null;
            Assert.AreEqual(musket, inventory.Current, "key 2 should take up the musket");
            Assert.IsTrue(musket.IsEquipped);
            Assert.IsFalse(broom.IsEquipped);

            driver.SelectSlot(2);
            yield return null;
            Assert.AreEqual(vacuum, inventory.Current, "key 3 should take up the vacuum");

            driver.HoldPrimary = true;
            yield return null;
            yield return null;
            Assert.IsTrue(controller.IsSucking, "holding the primary button with the vacuum out should suck");

            driver.SelectSlot(0);
            yield return null;
            Assert.AreEqual(broom, inventory.Current, "key 1 should take the broom back up");
            Assert.IsFalse(controller.IsSucking, "putting the vacuum away should stop it");

            yield return new WaitForSeconds(0.1f);
            Assert.IsFalse(controller.IsSucking, "the vacuum should stay off while the broom is in hand");

            Object.DestroyImmediate(settings);
        }

        [UnityTest]
        public IEnumerator Defeat_is_reported_and_the_enemy_is_tidied_away()
        {
            CreatePlayer();
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            (_, Health health, _) = CreateEnemy(new Vector3(0f, 0f, 6f), maxHealth: 30f);

            int defeats = 0;
            inventory.Defeated += (weapon, target, info) => defeats++;

            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(1);
            Assert.AreEqual(1, defeats, "a lethal hit should be reported as a defeat");
            Assert.IsFalse(health.IsAlive);

            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(health.gameObject.activeSelf, "a defeated enemy should be removed after its short delay");
        }

        [UnityTest]
        public IEnumerator A_stagger_switches_the_brain_off_and_back_on()
        {
            (_, _, HitReaction reaction) = CreateEnemy(Vector3.zero);
            TestBrain brain = reaction.gameObject.AddComponent<TestBrain>();
            reaction.SetStaggerBehaviours(brain);

            reaction.Stagger(0.2f);
            Assert.IsFalse(brain.enabled, "a staggered enemy should lose its brain");
            Assert.IsTrue(reaction.IsStaggered);

            yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(brain.enabled, "the brain should come back when the stagger ends");
            Assert.IsFalse(reaction.IsStaggered);
        }

        [UnityTest]
        public IEnumerator Weapon_modifiers_change_damage_on_the_next_hit()
        {
            CreatePlayer();
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.AddModifier(new DoubleDamage());
            CreateEnemy(new Vector3(0f, 0f, 6f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(1);
            Assert.AreEqual(musket.Damage * 2f, hits[0].Amount, 0.01f, "a modifier should scale the hit");
        }

        private class DoubleDamage : IWeaponModifier
        {
            public void ModifyStats(Weapon weapon, ref WeaponStats stats)
            {
                stats.DamageMultiplier *= 2f;
            }
        }
    }
}
