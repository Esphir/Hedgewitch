using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class GridInvestmentResolver
    {
        private void ApplyInvestmentEffects(RitualGrid grid, GridInvestmentResult result,
            float[] rowThresholds, float[] rowCaps, float[] columnThresholds, float[] columnCaps)
        {
            foreach (ItemStatus status in result.items)
            {
                if (!status.eligible || status.item.Definition.effects == null)
                    continue;

                foreach (ItemEffect effect in status.item.Definition.effects)
                {
                    InvestmentBonusEffect bonus = effect as InvestmentBonusEffect;
                    InvestmentLimitEffect limit = effect as InvestmentLimitEffect;
                    EffectTargeting targeting = null;
                    if (bonus != null) targeting = bonus.targeting;
                    if (limit != null) targeting = limit.targeting;
                    if (targeting == null) continue;

                    bool[,] mask = targeting.BuildMask(grid, status.item);
                    bool reachesAnyLine = false;

                    for (int y = 0; y < grid.Height; y++)
                    {
                        if (!EffectTargeting.TouchesRow(mask, y) ||
                            !result.CanAffectRow(status.item, effect, y))
                            continue;

                        reachesAnyLine = true;
                        if (bonus != null) result.rows[y].baseInvestment += bonus.offence;
                        if (limit != null && limit.axis != InvestmentAxis.Rite)
                        {
                            rowThresholds[y] += limit.firstBandBonus;
                            rowCaps[y] += limit.maximumPowerBonus;
                        }
                    }

                    for (int x = 0; x < grid.Width; x++)
                    {
                        if (!EffectTargeting.TouchesColumn(mask, x)) continue;
                        reachesAnyLine = true;
                        if (bonus != null) result.columns[x].baseInvestment += bonus.rite;
                        if (limit != null && limit.axis != InvestmentAxis.Offence)
                        {
                            columnThresholds[x] += limit.firstBandBonus;
                            columnCaps[x] += limit.maximumPowerBonus;
                        }
                    }

                    if (limit != null && reachesAnyLine)
                        result.balanceToleranceBonus += limit.balanceToleranceBonus;
                }
            }
        }

        private AbilitySettings ApplyAbilityEffects(RitualGrid grid,
            GridInvestmentResult result, int columnIndex, AbilitySettings settings)
        {
            var additions = new float[12];
            var multipliers = new float[12];
            for (int i = 0; i < multipliers.Length; i++) multipliers[i] = 1f;
            ColumnAbilityDefinition definition = result.columns[columnIndex].definition;

            foreach (ItemStatus status in result.items)
            {
                if (!status.eligible || status.item.Definition.effects == null) continue;
                foreach (ItemEffect effect in status.item.Definition.effects)
                {
                    AbilityModifierEffect modifier = effect as AbilityModifierEffect;
                    if (modifier == null || modifier.targeting == null) continue;
                    if (modifier.requiredAbility != null &&
                        !definition.IsSameAbility(modifier.requiredAbility)) continue;
                    if (modifier.requiredTier != 0 && modifier.requiredTier != definition.tier) continue;
                    if (!EffectTargeting.TouchesColumn(
                        modifier.targeting.BuildMask(grid, status.item), columnIndex)) continue;

                    int index = (int)modifier.stat;
                    if (modifier.operation == ModifierOperation.Add) additions[index] += modifier.amount;
                    else multipliers[index] *= Mathf.Max(0f, modifier.amount);
                }
            }

            settings.damage = Apply(settings.damage, AbilityStat.Damage, additions, multipliers);
            settings.radius = Apply(settings.radius, AbilityStat.Radius, additions, multipliers);
            settings.duration = Apply(settings.duration, AbilityStat.Duration, additions, multipliers);
            settings.projectileSpeed = Apply(settings.projectileSpeed, AbilityStat.ProjectileSpeed, additions, multipliers);
            settings.bonusHealth = Apply(settings.bonusHealth, AbilityStat.BonusHealth, additions, multipliers);
            settings.healthRegeneration = Apply(settings.healthRegeneration, AbilityStat.HealthRegeneration, additions, multipliers);
            settings.manaRegeneration = Apply(settings.manaRegeneration, AbilityStat.ManaRegeneration, additions, multipliers);
            settings.manaCost = Apply(settings.manaCost, AbilityStat.ManaCost, additions, multipliers);
            settings.cooldown = Apply(settings.cooldown, AbilityStat.Cooldown, additions, multipliers);
            settings.dashDistance = Apply(settings.dashDistance, AbilityStat.DashDistance, additions, multipliers);
            settings.dashDuration = Mathf.Max(0.01f, Apply(settings.dashDuration, AbilityStat.DashDuration, additions, multipliers));
            settings.invulnerabilityDuration = Apply(settings.invulnerabilityDuration, AbilityStat.InvulnerabilityDuration, additions, multipliers);

            if (definition.scaling != null)
            {
                settings.cooldown = Mathf.Max(definition.scaling.minimumCooldown, settings.cooldown);
                settings.invulnerabilityDuration = Mathf.Min(
                    definition.scaling.maximumInvulnerability, settings.invulnerabilityDuration);
            }
            return settings;
        }

        private float Apply(float value, AbilityStat stat, float[] additions, float[] multipliers)
        {
            int index = (int)stat;
            return Mathf.Max(0f, (value + additions[index]) * multipliers[index]);
        }
    }
}
