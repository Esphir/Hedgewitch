using System;
using UnityEngine;

namespace RitualGridSystem
{
    [Serializable]
    public struct AbilitySettings
    {
        [Header("Passive bonuses")]
        [Min(0f)] public float bonusHealth;
        [Min(0f)] public float healthRegeneration;
        [Min(0f)] public float manaRegeneration;

        [Header("Active use")]
        [Min(0f)] public float cooldown;
        [Min(0f)] public float manaCost;

        [Header("General ability values, used by actions that need them")]
        [Min(0f)] public float damage;
        [Min(0f)] public float radius;
        [Min(0f)] public float duration;
        [Min(0f)] public float projectileSpeed;

        [Header("Dash example")]
        [Min(0f)] public float dashDistance;
        [Min(0.01f)] public float dashDuration;
        public bool teleport;
        [Min(0f)] public float invulnerabilityDuration;
    }
}
