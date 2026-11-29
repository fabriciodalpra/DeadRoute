using DeadRoute.Data;

namespace DeadRoute.Combat
{
    /// <summary>Regras puras de escala de dano (testadas em EditMode).</summary>
    public static class DamageRules
    {
        /// <summary>
        /// Dano final que um jogador recebe: inimigos escalam pela dificuldade; jogadores (aliado ou o proprio,
        /// ex.: granada) pelo fogo amigo, que e zero no Facil.
        /// </summary>
        public static float ScaleDamageToPlayer(float amount, DamageSource source, DifficultyData difficulty)
        {
            if (amount <= 0f) return 0f;
            if (difficulty == null) return amount;

            switch (source)
            {
                case DamageSource.Enemy:
                    return amount * difficulty.DamageTakenMultiplier;
                case DamageSource.Player:
                    return amount * difficulty.FriendlyFireMultiplier;
                default:
                    return amount;
            }
        }

        /// <summary>Dano de uma arma num alvo, com ponto fraco.</summary>
        public static float WeaponDamage(WeaponData weapon, bool weakPoint)
        {
            if (weapon == null) return 0f;
            return weakPoint ? weapon.Damage * weapon.WeakPointMultiplier : weapon.Damage;
        }
    }
}
