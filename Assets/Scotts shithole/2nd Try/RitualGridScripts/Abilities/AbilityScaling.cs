using System;
using UnityEngine;

namespace RitualGridSystem
{
    [Serializable]
    public sealed class AbilityScaling
    {
        [Header("Added per effective investment point; zero disables scaling")]
        public float bonusHealth;
        public float healthRegeneration;
        public float manaRegeneration;
        public float manaCost;
        public float cooldown;
        public float damage;
        public float radius;
        public float duration;
        public float projectileSpeed;
        public float dashDistance;
        public float dashDuration;
        public float invulnerabilityDuration;

        [Min(0f)] public float minimumCooldown = 0.1f;
        [Min(0f)] public float maximumInvulnerability = 1f;

        public AbilitySettings Apply(AbilitySettings settings, float power)
        {
            settings.bonusHealth = Mathf.Max(0f, settings.bonusHealth + power * bonusHealth);
            settings.healthRegeneration = Mathf.Max(0f, settings.healthRegeneration + power * healthRegeneration);
            settings.manaRegeneration = Mathf.Max(0f, settings.manaRegeneration + power * manaRegeneration);
            settings.manaCost = Mathf.Max(0f, settings.manaCost + power * manaCost);
            settings.cooldown = Mathf.Max(minimumCooldown, settings.cooldown + power * cooldown);
            settings.damage = Mathf.Max(0f, settings.damage + power * damage);
            settings.radius = Mathf.Max(0f, settings.radius + power * radius);
            settings.duration = Mathf.Max(0f, settings.duration + power * duration);
            settings.projectileSpeed = Mathf.Max(0f, settings.projectileSpeed + power * projectileSpeed);
            settings.dashDistance = Mathf.Max(0f, settings.dashDistance + power * dashDistance);
            settings.dashDuration = Mathf.Max(0.01f, settings.dashDuration + power * dashDuration);
            settings.invulnerabilityDuration = Mathf.Clamp(
                settings.invulnerabilityDuration + power * invulnerabilityDuration,
                0f, maximumInvulnerability);
            return settings;
        }
    }
}
