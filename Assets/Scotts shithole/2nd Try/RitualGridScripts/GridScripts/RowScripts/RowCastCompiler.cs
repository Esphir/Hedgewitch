using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed class RowCastCompiler
    {
        private GridInvestmentResult investment;
        private sealed class EffectEntry
        {
            public GridItem source;
            public ItemEffect effect;
            public bool[,] mask;
        }

        private sealed class SpellEntry
        {
            public GridItem item;
            public int firstColumn;
            public bool assigned;
            public readonly List<CompiledProjectile> projectiles =
                new List<CompiledProjectile>();
        }

        public RowCompilation[] Compile(RitualGrid grid, float baseManaRegeneration,
            GridInvestmentResult investment = null)
        {
            this.investment = investment;
            // Collect from the whole board so remote sources can affect a row.
            List<EffectEntry> effects = CollectEffects(grid);
            var rows = new RowCompilation[grid.Height];

            for (int y = 0; y < grid.Height; y++)
            {
                List<SpellEntry> spells = BuildSpells(grid.Rows[y], effects);

                rows[y] = new RowCompilation
                {
                    manaRegeneration = CalculateStat(
                        ModifiedStat.ManaRegeneration,
                        baseManaRegeneration, null, y, effects),

                    casts = BuildCasts(spells, effects, y, grid.Width)
                };
            }

            return rows;
        }

        private List<EffectEntry> CollectEffects(RitualGrid grid)
        {
            var sources = new List<GridItem>();
            var entries = new List<EffectEntry>();

            // Stable source order: bottom row first, then left to right.
            for (int y = 0; y < grid.Height; y++)
            {
                foreach (GridItem item in grid.Rows[y].GetItemsInOrder())
                {
                    if (sources.Contains(item))
                        continue;

                    sources.Add(item);

                    if (investment != null && !investment.IsEligible(item))
                        continue;

                    if (item.Definition.effects == null)
                        continue;

                    foreach (ItemEffect effect in item.Definition.effects)
                    {
                        EffectTargeting targeting;

                        if (effect is StatModifierEffect modifier)
                            targeting = modifier.targeting;
                        else if (effect is MulticastEffect multicast)
                            targeting = multicast.targeting;
                        else
                            continue;

                        if (targeting == null)
                            continue;

                        entries.Add(new EffectEntry
                        {
                            source = item,
                            effect = effect,
                            mask = targeting.BuildMask(grid, item)
                        });
                    }
                }
            }

            return entries;
        }

        private List<SpellEntry> BuildSpells(
            RowLine row, List<EffectEntry> effects)
        {
            var spells = new List<SpellEntry>();
            if (investment != null && investment.rows[row.Index].kind == EquipmentKind.Gloves)
                return spells;

            foreach (GridItem item in row.GetItemsInOrder())
            {
                if (item.Definition.effects == null)
                    continue;

                var spell = new SpellEntry
                {
                    item = item,
                    firstColumn = EffectTargeting.FirstColumn(item, row.Index)
                };

                foreach (ItemEffect effect in item.Definition.effects)
                {
                    ProjectileEffect projectileEffect = effect as ProjectileEffect;

                    if (projectileEffect == null || projectileEffect.projectile == null ||
                        (investment != null && !investment.CanCastInRow(item, effect, row.Index)))
                        continue;

                    ProjectileDefinition definition = projectileEffect.projectile;

                    EquipmentStats stats = investment == null ? EquipmentStats.Default() :
                        investment.rows[row.Index].stats;
                    var projectile = new CompiledProjectile
                    {
                        name = definition.displayName,
                        prefab = definition.prefab,
                        damage = CalculateStat(ModifiedStat.Damage,
                            definition.damage, item, row.Index, effects),
                        speed = CalculateStat(ModifiedStat.ProjectileSpeed,
                            definition.speed, item, row.Index, effects),
                        manaCost = CalculateStat(ModifiedStat.ManaCost,
                            definition.manaCost, item, row.Index, effects),
                        castDelay = CalculateStat(ModifiedStat.CastDelay,
                            definition.castDelay, item, row.Index, effects),
                        criticalChance = Mathf.Clamp(stats.criticalChance, 0f, 100f),
                        criticalMultiplier = Mathf.Max(1f, stats.criticalMultiplier),
                        useDamageFalloff = stats.useDamageFalloff,
                        falloffStart = Mathf.Max(0f, stats.falloffStart),
                        falloffEnd = Mathf.Max(stats.falloffStart + 0.01f, stats.falloffEnd),
                        minimumDamageFraction = Mathf.Clamp01(stats.minimumDamageFraction)
                    };

                    for (int copy = 0; copy < Mathf.Max(1, projectileEffect.count); copy++)
                        spell.projectiles.Add(projectile);
                }

                if (spell.projectiles.Count > 0)
                    spells.Add(spell);
            }

            return spells;
        }

        private float CalculateStat(
            ModifiedStat stat,
            float baseValue,
            GridItem target,
            int rowIndex,
            List<EffectEntry> effects)
        {
            float additions = 0f;
            float multiplier = 1f;

            foreach (EffectEntry entry in effects)
            {
                StatModifierEffect modifier = entry.effect as StatModifierEffect;

                if (modifier == null || modifier.stat != stat ||
                    (investment != null && !investment.CanAffectRow(entry.source, entry.effect, rowIndex)))
                    continue;

                bool affectsTarget;

                if (stat == ModifiedStat.ManaRegeneration)
                    affectsTarget = EffectTargeting.TouchesRow(entry.mask, rowIndex);
                else
                    affectsTarget = EffectTargeting.TouchesItem(entry.mask, target, rowIndex);

                if (!affectsTarget)
                    continue;

                // One entry per source effect, regardless of overlapping cells.
                if (modifier.operation == ModifierOperation.Add)
                    additions += modifier.amount;
                else
                    multiplier *= Mathf.Max(0f, modifier.amount);
            }

            float weaponMultiplier = 1f;
            if (investment != null)
            {
                EquipmentStats stats = investment.rows[rowIndex].stats;
                if (stat == ModifiedStat.Damage)
                    weaponMultiplier = Mathf.Max(0f, 1f + stats.damagePercent / 100f);
                else if (stat == ModifiedStat.ProjectileSpeed)
                    weaponMultiplier = Mathf.Max(0f, 1f + stats.projectileSpeedPercent / 100f);
                else if (stat == ModifiedStat.ManaCost)
                    weaponMultiplier = Mathf.Max(0f, 1f - stats.manaCostReductionPercent / 100f);
                else if (stat == ModifiedStat.CastDelay)
                    weaponMultiplier = 1f / Mathf.Max(0.01f, 1f + stats.attackSpeedPercent / 100f);
            }

            return Mathf.Max(0f, (baseValue + additions) * weaponMultiplier * multiplier);
        }

        private CompiledCast[] BuildCasts(
            List<SpellEntry> spells,
            List<EffectEntry> effects,
            int rowIndex,
            int width)
        {
            var casts = new List<CompiledCast>();

            for (int x = 0; x < width; x++)
            {
                // Process multicast markers before ordinary shots at this column.
                foreach (EffectEntry entry in effects)
                {
                    MulticastEffect multicast = entry.effect as MulticastEffect;

                    if (multicast == null ||
                        (investment != null && !investment.CanCastInRow(entry.source, entry.effect, rowIndex)) ||
                        !EffectTargeting.TouchesRow(entry.mask, rowIndex) ||
                        EffectTargeting.FirstColumn(entry.source, rowIndex) != x)
                    {
                        continue;
                    }

                    var group = new List<CompiledProjectile>();
                    int drawnItems = 0;

                    foreach (SpellEntry spell in spells)
                    {
                        if (spell.assigned || spell.firstColumn < x ||
                            !EffectTargeting.TouchesItem(entry.mask, spell.item, rowIndex))
                        {
                            continue;
                        }

                        spell.assigned = true;
                        group.AddRange(spell.projectiles);
                        drawnItems++;

                        if (drawnItems >= Mathf.Max(1, multicast.drawCount))
                            break;
                    }

                    if (group.Count > 0)
                        casts.Add(BuildCast(group));
                }

                foreach (SpellEntry spell in spells)
                {
                    if (spell.assigned || spell.firstColumn != x)
                        continue;

                    spell.assigned = true;
                    casts.Add(BuildCast(spell.projectiles));
                }
            }

            return casts.ToArray();
        }

        private CompiledCast BuildCast(List<CompiledProjectile> projectiles)
        {
            float manaCost = 0f;
            float castDelay = 0f;

            foreach (CompiledProjectile projectile in projectiles)
            {
                manaCost += projectile.manaCost;
                castDelay = Mathf.Max(castDelay, projectile.castDelay);
            }

            return new CompiledCast
            {
                projectiles = projectiles.ToArray(),
                manaCost = manaCost,
                castDelay = castDelay
            };
        }
    }
}
