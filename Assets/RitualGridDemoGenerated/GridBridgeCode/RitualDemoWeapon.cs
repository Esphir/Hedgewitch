using System.Collections;
using UnityEngine;

namespace RitualGridSystem
{
    // Put this in COMBAT. It reads the saved output, not a grid manager.
    // Your existing attack input can call FireSequence().
    public sealed class RitualDemoWeapon : MonoBehaviour
    {
        public Transform firePoint;
        public Transform ownerRoot;
        public ManaPool mana;
        public float fanAngle = 12f;
        [Min(0.01f)] public float minimumShotDelay = 0.06f;
        public int RowIndex { get; private set; } = 1;
        public bool IsFiring { get; private set; }
        public string Status { get; private set; } = "Ready";
        private float recoveryUntil;

        private void Start()
        {
            if (ownerRoot == null) ownerRoot = transform;
            if (mana == null) mana = GetComponent<ManaPool>();
            SelectRow(RitualDemoBuildData.StartingRow);
            if (!RitualDemoBuildData.HasBuild)
                Status = "No saved build. Start from the grid scene.";
        }

        private void Update()
        {
            if (mana == null || !TryGetRow(out RowCompilation row)) return;
            mana.SetRegeneration(row.manaRegeneration);
            float bonusMana = RitualDemoBuildData.PassiveManaByRow == null ? 0f :
                RitualDemoBuildData.PassiveManaByRow[RowIndex];
            mana.SetPassiveRegeneration(bonusMana);
        }

        public void SelectRow(int row)
        {
            if (row < 0 || row > 1 || RitualDemoBuildData.Rows == null ||
                row >= RitualDemoBuildData.Rows.Length) return;
            if (row != RowIndex)
            {
                StopAllCoroutines();
                IsFiring = false;
                RowIndex = row;
                // Do not reset recovery when switching weapons.
            }
            Status = RitualDemoBuildData.HasShots(RitualDemoBuildData.Rows[row]) ?
                "Ready" : "This row has no spells. Select the other weapon.";
        }

        public bool TryGetRow(out RowCompilation row)
        {
            row = default(RowCompilation);
            if (!RitualDemoBuildData.HasBuild || RowIndex < 0 ||
                RowIndex >= RitualDemoBuildData.Rows.Length) return false;
            row = RitualDemoBuildData.Rows[RowIndex];
            return true;
        }

        public void FireSequence()
        {
            if (!isActiveAndEnabled || IsFiring || Time.time < recoveryUntil) return;
            if (firePoint == null)
            {
                Status = "Assign the weapon's Fire Point.";
                return;
            }
            if (!TryGetRow(out RowCompilation row) || !RitualDemoBuildData.HasShots(row))
            {
                Status = "No spells in this row. Use 1 or 2 to switch weapons.";
                return;
            }
            IsFiring = true;
            StartCoroutine(FireRoutine(RitualDemoBuildData.CopyRow(row)));
        }

        private IEnumerator FireRoutine(RowCompilation row)
        {
            foreach (CompiledCast shot in row.casts)
            {
                if (firePoint == null || shot.projectiles == null || shot.projectiles.Length == 0) break;
                bool valid = true;
                foreach (CompiledProjectile spell in shot.projectiles)
                    if (spell.prefab == null || !spell.prefab.activeSelf ||
                        spell.prefab.GetComponent<RitualProjectile>() == null ||
                        !spell.prefab.GetComponent<RitualProjectile>().enabled) valid = false;
                if (!valid)
                {
                    Status = "A projectile prefab is missing RitualProjectile.";
                    break;
                }
                if (mana != null && !mana.TrySpend(shot.manaCost))
                {
                    Status = "Not enough mana.";
                    break;
                }

                for (int i = 0; i < shot.projectiles.Length; i++)
                    Spawn(shot.projectiles[i], i, shot.projectiles.Length);

                // Keep a small lower limit so repeated Haste items remain manageable.
                float delay = Mathf.Max(minimumShotDelay, shot.castDelay);
                recoveryUntil = Time.time + delay;
                Status = "Firing saved grid sequence";
                yield return new WaitForSeconds(delay);
            }
            IsFiring = false;
            if (Status == "Firing saved grid sequence") Status = "Ready";
        }

        [System.Obsolete]
        private void Spawn(CompiledProjectile spell, int index, int count)
        {
            float angle = (index - (count - 1) * 0.5f) * fanAngle;
            Quaternion rotation = firePoint.rotation * Quaternion.Euler(0f, angle, 0f);
            RitualProjectile instance = Instantiate(spell.prefab.GetComponent<RitualProjectile>(),
                firePoint.position, rotation);

            // Avoid changing your project's collision layers for this demo.
            Collider ownCollider = instance.GetComponent<Collider>();
            foreach (RitualProjectile other in FindObjectsByType<RitualProjectile>(FindObjectsSortMode.None))
            {
                if (other == instance) continue;
                Collider otherCollider = other.GetComponent<Collider>();
                if (ownCollider != null && otherCollider != null)
                    Physics.IgnoreCollision(ownCollider, otherCollider);
            }
            instance.Initialise(spell, ownerRoot == null ? transform : ownerRoot);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            IsFiring = false;
        }
    }
}
