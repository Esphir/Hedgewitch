using UnityEngine;

namespace RitualGridSystem
{
    // A test action for checking equipment/ability scaling before adding effects.
    public sealed class LogAbilityAction : ActiveAbilityAction
    {
        public override bool TryUse(AbilitySettings settings)
        {
            Debug.Log($"{name}: damage {settings.damage:0.##}, radius {settings.radius:0.##}, " +
                      $"duration {settings.duration:0.##}, cooldown {settings.cooldown:0.##}, " +
                      $"mana {settings.manaCost:0.##}", this);
            return true;
        }
    }
}
