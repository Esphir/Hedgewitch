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
        private CombatInputFrame padQueued;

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

        // Controller buttons from the Hedgewitch scheme
        public void PressMelee() => padQueued.MeleePressed = true;

        public void PressHeavy() => padQueued.HeavyPressed = true;

        public void PressSpin() => padQueued.SpinPressed = true;

        public void PressRanged() => padQueued.RangedPressed = true;

        public bool HoldRanged;

        public void PressChangeHand() => padQueued.ChangeHandPressed = true;

        public CombatInputFrame ReadCombatInput()
        {
            CombatInputFrame frame = new CombatInputFrame
            {
                PrimaryPressed = primaryQueued,
                PrimaryHeld = HoldPrimary || primaryQueued,
                SecondaryPressed = secondaryQueued,
                SecondaryHeld = secondaryQueued,
                SelectSlot = slotQueued,
                CycleSlot = 0,
                MeleePressed = padQueued.MeleePressed,
                HeavyPressed = padQueued.HeavyPressed,
                SpinPressed = padQueued.SpinPressed,
                RangedPressed = padQueued.RangedPressed,
                RangedHeld = HoldRanged || padQueued.RangedPressed,
                ChangeHandPressed = padQueued.ChangeHandPressed
            };

            padQueued = default;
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
        public IEnumerator A_sweep_reaches_a_little_past_the_bristles()
        {
            CreatePlayer();
            AddWeapon<BroomWeapon>("Broom");
            MeleeMoveset moveset = MeleeMoveset.CreateDefault();
            Assert.GreaterOrEqual(moveset.sweepCombo[0].range, 2.4f, "a sweep should reach past the broom's 2 m tip");

            // Its near side sits 2.3 m out, just beyond where the bristles end
            CreateEnemy(new Vector3(0f, 0f, 2.8f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return WaitForHits(1);
            Assert.AreEqual(1, hits.Count, "a sweep should catch an enemy just out past the bristles");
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

        private MusketWeapon CreateQuickMusket()
        {
            CreatePlayer();
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.ReloadTime = 0.1f;
            driver.AimOffset = Vector3.forward * 8f;
            return musket;
        }

        private IEnumerator FireAt(GameObject enemy, int expectedHits, string message)
        {
            driver.PressPrimary();
            yield return WaitForHits(expectedHits, 0.6f);
            Assert.AreEqual(expectedHits, hits.Count, message);
            Object.DestroyImmediate(enemy);
            yield return new WaitForSeconds(0.25f);
        }

        [UnityTest]
        public IEnumerator The_musket_forgives_near_misses_at_every_height()
        {
            CreateQuickMusket();
            (Rigidbody low, _, _) = CreateEnemy(new Vector3(0f, -0.7f, 8f));
            low.transform.localScale = new Vector3(0.6f, 0.3f, 0.6f);
            yield return null;
            inventory.Equip(0);
            yield return FireAt(low.gameObject, 1, "a short enemy under the shot should still be hit");

            (Rigidbody high, _, _) = CreateEnemy(new Vector3(0f, 1.6f, 8f));
            yield return FireAt(high.gameObject, 2, "an enemy just above the shot should still be hit");

            (Rigidbody beside, _, _) = CreateEnemy(new Vector3(0.75f, 0f, 8f));
            yield return FireAt(beside.gameObject, 3, "an enemy just beside the shot should still be hit");
        }

        [UnityTest]
        public IEnumerator The_musket_still_misses_wide_shots_and_stops_at_walls()
        {
            CreateQuickMusket();
            (Rigidbody wide, _, _) = CreateEnemy(new Vector3(1.6f, 0f, 8f));
            yield return null;
            inventory.Equip(0);
            yield return FireAt(wide.gameObject, 0, "an enemy well off the line should be missed");

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Test Wall";
            wall.transform.position = new Vector3(0f, 0.5f, 4f);
            wall.transform.localScale = new Vector3(4f, 3f, 0.4f);
            spawned.Add(wall);
            (Rigidbody hidden, _, _) = CreateEnemy(new Vector3(0f, 0f, 8f));
            yield return FireAt(hidden.gameObject, 0, "a wall should stop the shot before the enemy behind it");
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

        private MusketWeapon CreateChargedMusket()
        {
            CreatePlayer();
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.Mode = MusketMode.Charged;
            musket.Charge.chargeTime = 0.3f;
            musket.Charge.minRange = 4f;
            musket.Charge.maxRange = 18f;
            driver.AimOffset = Vector3.forward * 8f;
            return musket;
        }

        private GameObject CreateBox(Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.position = position;
            box.transform.localScale = size;
            spawned.Add(box);
            return box;
        }

        [UnityTest]
        public IEnumerator A_full_charge_hits_every_enemy_along_the_line()
        {
            MusketWeapon musket = CreateChargedMusket();
            CreateEnemy(new Vector3(0f, 0f, 3f));
            CreateEnemy(new Vector3(0f, 0f, 7f));
            CreateEnemy(new Vector3(0f, 0f, 12f));
            CreateEnemy(new Vector3(3f, 0f, 7f));
            yield return null;
            inventory.Equip(0);

            driver.HoldPrimary = true;
            driver.PressPrimary();
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(musket.IsCharging, "holding should charge");
            Assert.AreEqual(1f, musket.ChargeProgress, 0.001f);
            Assert.AreEqual(0, hits.Count, "nothing fires until the button is let go");

            driver.HoldPrimary = false;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(3, hits.Count, "every enemy on the line should be hit and the one off to the side missed");
            foreach (DamageInfo hit in hits)
            {
                Assert.AreEqual(musket.Charge.maxDamage, hit.Amount, 0.01f, "a full charge deals full damage");
                Assert.IsTrue(hit.HasTag(DamageTags.Ranged));
            }

            Assert.IsFalse(musket.IsLoaded, "the charged shot uses the load");
        }

        [UnityTest]
        public IEnumerator A_tap_fires_a_short_weak_line()
        {
            MusketWeapon musket = CreateChargedMusket();
            CreateEnemy(new Vector3(0f, 0f, 3f));
            CreateEnemy(new Vector3(0f, 0f, 7f));
            yield return null;
            inventory.Equip(0);

            driver.PressPrimary();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, hits.Count, "a tap should only reach the close enemy");
            Assert.AreEqual(musket.Charge.minDamage, hits[0].Amount, 0.01f, "a tap deals the least damage");
        }

        [UnityTest]
        public IEnumerator Walls_cut_the_charged_line_short_but_low_rocks_do_not()
        {
            CreateChargedMusket();
            CreateBox(new Vector3(0f, -0.7f, 2f), new Vector3(1.5f, 0.6f, 1f));
            CreateEnemy(new Vector3(0f, 0f, 4f));
            CreateBox(new Vector3(0f, 0.5f, 6f), new Vector3(4f, 3f, 0.4f));
            CreateEnemy(new Vector3(0f, 0f, 9f));
            yield return null;
            inventory.Equip(0);

            driver.HoldPrimary = true;
            driver.PressPrimary();
            yield return new WaitForSeconds(0.5f);
            driver.HoldPrimary = false;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, hits.Count, "the low rock lets the shot through and the wall stops it before the far enemy");
            Assert.Less(hits[0].Point.z, 6f);
        }

        [UnityTest]
        public IEnumerator Holding_the_ranged_button_charges_from_the_broom()
        {
            CreatePlayer();
            AddWeapon<BroomWeapon>("Broom");
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.Mode = MusketMode.Charged;
            musket.Charge.chargeTime = 0.3f;
            driver.AimOffset = Vector3.forward * 8f;
            CreateEnemy(new Vector3(0f, 0f, 12f));
            yield return null;
            inventory.Equip(0);

            driver.HoldRanged = true;
            driver.PressRanged();
            yield return new WaitForSeconds(0.5f);
            Assert.AreSame(musket, inventory.Current, "B should bring out the musket");
            Assert.IsTrue(musket.IsCharging, "holding B should charge");

            driver.HoldRanged = false;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, hits.Count, "letting go of B should fire the charged shot");
        }

        [UnityTest]
        public IEnumerator Controller_buttons_reach_straight_for_their_weapon()
        {
            CreatePlayer();
            BroomWeapon broom = AddWeapon<BroomWeapon>("Broom");
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            musket.ReloadTime = 0.1f;
            driver.AimOffset = Vector3.forward * 8f;
            CreateEnemy(new Vector3(0f, 0f, 8f));
            yield return null;
            inventory.Equip(0);

            driver.PressRanged();
            yield return WaitForHits(1);
            Assert.AreSame(musket, inventory.Current, "B should bring out the musket");
            Assert.AreEqual(1, hits.Count, "B should fire the musket straight away");

            int spins = 0;
            broom.SwingStarted += (weapon, _) => spins += weapon.CurrentAttack == BroomAttack.Spin ? 1 : 0;
            yield return new WaitForSeconds(0.2f);
            driver.PressSpin();
            yield return null;
            yield return null;
            Assert.AreSame(broom, inventory.Current, "Y should bring the broom back");
            Assert.AreEqual(1, spins, "Y should spin without charging");

            yield return new WaitForSeconds(1.5f);
            driver.PressRanged();
            yield return null;
            yield return null;
            driver.PressMelee();
            yield return new WaitForSeconds(0.4f);
            Assert.AreSame(broom, inventory.Current, "X should go back to the broom after a shot");
            Assert.AreEqual(BroomAttack.Sweep, broom.CurrentAttack, "X should sweep");
            Assert.AreEqual(0f, broom.SpinChargeProgress, "X never charges a spin");
        }

        [UnityTest]
        public IEnumerator Changing_weapon_swaps_broom_and_gloves_and_skips_the_musket()
        {
            CreatePlayer();
            BroomWeapon broom = AddWeapon<BroomWeapon>("Broom");
            MusketWeapon musket = AddWeapon<MusketWeapon>("Musket");
            GlovesItem gloves = AddWeapon<GlovesItem>("Gloves");
            TestGloveAbility ability = gloves.gameObject.AddComponent<TestGloveAbility>();
            gloves.AddAbility(ability);
            yield return null;
            inventory.Equip(0);

            driver.PressChangeHand();
            yield return null;
            Assert.AreSame(gloves, inventory.Current, "the right trigger should skip the musket");

            driver.PressRanged();
            yield return new WaitForSeconds(0.2f);
            Assert.AreSame(musket, inventory.Current);

            driver.PressMelee();
            yield return null;
            yield return null;
            Assert.AreSame(gloves, inventory.Current, "X should return to the gloves since they were last in hand");
            Assert.AreEqual(1, ability.Presses, "X should use the gloves");

            driver.PressChangeHand();
            yield return null;
            Assert.AreSame(broom, inventory.Current, "the right trigger should come back round to the broom");
        }

#if UNITY_EDITOR
        [Test]
        public void The_player_belt_is_the_broom_then_the_gloves()
        {
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            Assert.IsNotNull(prefab);
            WeaponInventory belt = prefab.GetComponent<WeaponInventory>();
            Assert.AreEqual(2, belt.Weapons.Count, "the musket is cut for now");
            Assert.IsInstanceOf<BroomWeapon>(belt.Weapons[0]);
            Assert.IsInstanceOf<GlovesItem>(belt.Weapons[1], "the gloves take the vacuum's place");
            MusketWeapon musket = prefab.GetComponentInChildren<MusketWeapon>(true);
            Assert.IsTrue(musket == null || !musket.gameObject.activeSelf, "the musket stays off the witch");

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
            (_, Health health, _) = CreateEnemy(new Vector3(0f, 0f, 6f), maxHealth: 10f);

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
