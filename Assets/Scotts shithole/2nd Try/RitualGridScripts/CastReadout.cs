namespace RitualGridSystem
{
    public static class CastReadout
    {
        public static string Build(RowCompilation compilation)
        {
            string text = $"Mana regen {compilation.manaRegeneration:0.##}\n";

            if (compilation.casts == null || compilation.casts.Length == 0)
                return text + "Shots: none\n";

            for (int i = 0; i < compilation.casts.Length; i++)
            {
                CompiledCast cast = compilation.casts[i];
                text += $"Shot {i + 1}: ";

                for (int p = 0; p < cast.projectiles.Length; p++)
                {
                    if (p > 0)
                        text += " + ";

                    CompiledProjectile projectile = cast.projectiles[p];
                    text += $"{projectile.name} (damage {projectile.damage:0.##}, " +
                            $"speed {projectile.speed:0.##})";
                }

                text += $"\nMana {cast.manaCost:0.##}, delay {cast.castDelay:0.##}s\n";
            }

            return text;
        }
    }
}
