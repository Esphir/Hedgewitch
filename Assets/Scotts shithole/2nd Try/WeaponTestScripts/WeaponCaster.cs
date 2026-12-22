using System.Collections;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed class WeaponCaster : MonoBehaviour
    {
        [Header("Grid and weapon")]
        [SerializeField] private RitualGridManager manager;
        [SerializeField, Min(0)] private int rowIndex;
        [SerializeField] private Transform firePoint;
        [SerializeField] private Transform ownerRoot;
        [SerializeField] private ManaPool manaPool;

        [Header("Multicast presentation")]
        [SerializeField, Range(0f, 45f)] private float angleBetweenProjectiles = 12f;

        private float recoveryUntil;

        public bool IsFiring { get; private set; }
        public int CurrentShot { get; private set; }
        public int ShotCount { get; private set; }
        public string Status { get; private set; } = "Ready";
        public int RowIndex { get { return rowIndex; } }
        public ManaPool Mana { get { return manaPool; } }

        private void OnEnable()
        {
            Status = "Ready";
            if (manager != null) manager.WeaponSelected += HandleWeaponSelected;
        }

        private void HandleWeaponSelected(EquipmentKind kind)
        {
            if (IsFiring && manager != null && !manager.IsWeaponRowSelected(rowIndex))
                CancelSequence();
        }

        private void Update()
        {
            if (IsFiring && manager != null && !manager.IsWeaponRowSelected(rowIndex))
                CancelSequence();
        }

        public void CancelSequence()
        {
            StopAllCoroutines();
            IsFiring = false;
            Status = "Uncast shots cancelled. Recovery and spent mana retained.";
        }

        public void FireSequence()
        {
            if (!isActiveAndEnabled || IsFiring)
                return;

            if (manager != null && !manager.IsWeaponRowSelected(rowIndex))
            {
                Status = "Select this weapon before firing.";
                return;
            }
            if (Time.time < recoveryUntil)
            {
                Status = "Weapon is recovering.";
                return;
            }

            if (firePoint == null || manaPool == null)
            {
                Status = "Assign a fire point and mana pool.";
                Debug.LogWarning(Status, this);
                return;
            }

            if (!TryGetCompilation(out RowCompilation compilation))
            {
                Status = "The selected grid row is unavailable.";
                return;
            }

            if (compilation.casts == null || compilation.casts.Length == 0)
            {
                Status = "This row has no compiled shots.";
                return;
            }

            RowCompilation snapshot = CaptureSequence(compilation);

            foreach (CompiledCast cast in snapshot.casts)
            {
                if (!ValidateShot(cast))
                    return;
            }

            ShotCount = snapshot.casts.Length;
            CurrentShot = 0;
            IsFiring = true;

            StartCoroutine(FireRoutine(snapshot));
        }

        private bool TryGetCompilation(out RowCompilation compilation)
        {
            compilation = default(RowCompilation);

            if (manager == null || manager.CurrentResult == null)
                return false;

            RowResult[] rows = manager.CurrentResult.Rows;

            if (rowIndex < 0 || rowIndex >= rows.Length)
                return false;

            compilation = rows[rowIndex].compilation;
            return true;
        }

        private RowCompilation CaptureSequence(RowCompilation source)
        {
            var casts = new CompiledCast[source.casts.Length];

            for (int i = 0; i < casts.Length; i++)
            {
                casts[i] = source.casts[i];

                // Copy the nested array so subsequent result edits cannot alter it.
                if (source.casts[i].projectiles != null)
                {
                    casts[i].projectiles =
                        (CompiledProjectile[])source.casts[i].projectiles.Clone();
                }
            }

            return new RowCompilation
            {
                manaRegeneration = source.manaRegeneration,
                casts = casts
            };
        }

        private bool ValidateShot(CompiledCast cast)
        {
            if (cast.projectiles == null || cast.projectiles.Length == 0)
            {
                Status = "A compiled shot contains no projectiles.";
                return false;
            }

            foreach (CompiledProjectile projectile in cast.projectiles)
            {
                RitualProjectile behaviour = null;

                if (projectile.prefab != null)
                    behaviour = projectile.prefab.GetComponent<RitualProjectile>();

                if (projectile.prefab == null ||
                    !projectile.prefab.activeSelf ||
                    behaviour == null || !behaviour.enabled)
                {
                    Status = $"{projectile.name} needs an active prefab with " +
                             "an enabled RitualProjectile component on its root.";

                    Debug.LogWarning(Status, this);
                    return false;
                }
            }

            return true;
        }

        private IEnumerator FireRoutine(RowCompilation snapshot)
        {
            foreach (CompiledCast cast in snapshot.casts)
            {
                if (manager != null && !manager.IsWeaponRowSelected(rowIndex))
                {
                    Status = "Weapon switched. Remaining shots cancelled.";
                    break;
                }

                if (firePoint == null || manaPool == null)
                {
                    Status = "The fire point or mana pool was removed.";
                    break;
                }

                if (!ValidateShot(cast))
                    break;

                // Spend the complete shot cost before spawning its projectiles.
                if (!manaPool.TrySpend(cast.manaCost))
                {
                    Status = "Not enough mana. Sequence stopped.";
                    break;
                }

                CurrentShot++;
                Status = $"Firing shot {CurrentShot}/{ShotCount}";

                for (int i = 0; i < cast.projectiles.Length; i++)
                    SpawnProjectile(cast.projectiles[i], i, cast.projectiles.Length);

                // This also gives a zero-delay shot one frame before continuing.
                recoveryUntil = Time.time + Mathf.Max(0f, cast.castDelay);
                yield return new WaitForSeconds(Mathf.Max(0f, cast.castDelay));
            }

            if (CurrentShot == ShotCount)
                Status = "Sequence complete.";

            IsFiring = false;
        }

        private void SpawnProjectile(
            CompiledProjectile projectile, int index, int projectileCount)
        {
            float offset = index - (projectileCount - 1) * 0.5f;
            float angle = offset * angleBetweenProjectiles;

            // Apply the fan around the fire point's local up axis.
            Quaternion rotation = firePoint.rotation * Quaternion.Euler(0f, angle, 0f);

            RitualProjectile prefab = projectile.prefab.GetComponent<RitualProjectile>();

            RitualProjectile instance = Instantiate(
                prefab,
                firePoint.position,
                rotation);

            Transform owner = ownerRoot;

            if (owner == null)
                owner = transform;

            instance.Initialise(projectile, owner);
        }

        private void OnDisable()
        {
            if (manager != null) manager.WeaponSelected -= HandleWeaponSelected;
            StopAllCoroutines();
            IsFiring = false;
            CurrentShot = 0;
            Status = "Disabled";

        }
    }
}
