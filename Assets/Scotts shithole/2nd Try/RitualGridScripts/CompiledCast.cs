namespace RitualGridSystem
{
    public struct CompiledProjectile
    {
        public string name;
        public UnityEngine.GameObject prefab;
        public float damage;
        public float speed;
        public float manaCost;
        public float castDelay;
        public float criticalChance;
        public float criticalMultiplier;
        public bool useDamageFalloff;
        public float falloffStart;
        public float falloffEnd;
        public float minimumDamageFraction;
    }

    public struct CompiledCast
    {
        public CompiledProjectile[] projectiles;
        public float manaCost;
        public float castDelay;
    }

    public struct RowCompilation
    {
        public float manaRegeneration;
        public CompiledCast[] casts;
    }
}
