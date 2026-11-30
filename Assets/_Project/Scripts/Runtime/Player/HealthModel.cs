using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Regras de vida do jogador sem dependencia de rede (GDD seções 4 e 5). Usado pelo host em
    /// <see cref="PlayerHealth"/> e testado em EditMode.
    /// - Vida permanente + temporaria; soma nunca passa do maximo.
    /// - Dano consome primeiro a temporaria.
    /// - Chegar a 0 derruba; depois de <c>downsBeforeDeath</c> quedas, a proxima mata.
    /// - Caido: sangra por <c>bleedOutSeconds</c>; dano encurta o sangramento.
    /// </summary>
    public sealed class HealthModel
    {
        public readonly struct Config
        {
            public readonly float MaxHealth;
            public readonly float TemporaryDecayPerSecond;
            public readonly float BleedOutSeconds;
            public readonly float DownedDamageCapacity;
            public readonly float ReviveTemporaryHealth;
            public readonly int DownsBeforeDeath;

            public Config(float maxHealth, float temporaryDecayPerSecond, float bleedOutSeconds,
                float downedDamageCapacity, float reviveTemporaryHealth, int downsBeforeDeath)
            {
                MaxHealth = maxHealth;
                TemporaryDecayPerSecond = temporaryDecayPerSecond;
                BleedOutSeconds = bleedOutSeconds;
                DownedDamageCapacity = downedDamageCapacity;
                ReviveTemporaryHealth = reviveTemporaryHealth;
                DownsBeforeDeath = downsBeforeDeath;
            }

            public static Config From(Data.PlayerData data) => new Config(
                data.MaxHealth, data.TemporaryDecayPerSecond, data.BleedOutSeconds,
                data.DownedDamageCapacity, data.ReviveTemporaryHealth, data.DownsBeforeDeath);
        }

        private readonly Config _config;

        public float Health { get; private set; }
        public float TemporaryHealth { get; private set; }
        public LifeState State { get; private set; }
        public int Downs { get; private set; }
        public float BleedOutRemaining { get; private set; }

        public float Total => Health + TemporaryHealth;
        public float MaxHealth => _config.MaxHealth;
        /// <summary>Ultima chance: a proxima queda mata (tela em preto e branco).</summary>
        public bool OnLastLife => State == LifeState.Alive && Downs >= _config.DownsBeforeDeath;

        public HealthModel(Config config)
        {
            _config = config;
            Reset();
        }

        public void Reset()
        {
            Health = _config.MaxHealth;
            TemporaryHealth = 0f;
            State = LifeState.Alive;
            Downs = 0;
            BleedOutRemaining = 0f;
        }

        /// <summary>Aplica dano ja escalado. Retorna true se o estado mudou (caiu ou morreu).</summary>
        public bool TakeDamage(float amount)
        {
            if (amount <= 0f || State == LifeState.Dead) return false;

            if (State == LifeState.Downed)
            {
                BleedOutRemaining -= amount * _config.BleedOutSeconds / _config.DownedDamageCapacity;
                if (BleedOutRemaining > 0f) return false;
                Die();
                return true;
            }

            var fromTemporary = Mathf.Min(TemporaryHealth, amount);
            TemporaryHealth -= fromTemporary;
            Health -= amount - fromTemporary;

            if (Health > 0f) return false;

            Health = 0f;
            TemporaryHealth = 0f;
            if (Downs >= _config.DownsBeforeDeath)
            {
                Die();
            }
            else
            {
                Downs++;
                State = LifeState.Downed;
                BleedOutRemaining = _config.BleedOutSeconds;
            }
            return true;
        }

        /// <summary>Avanca o tempo: decai a vida temporaria ou o sangramento. Retorna true se morreu.</summary>
        public bool Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return false;

            switch (State)
            {
                case LifeState.Alive:
                    if (TemporaryHealth > 0f)
                    {
                        TemporaryHealth = Mathf.Max(0f, TemporaryHealth - _config.TemporaryDecayPerSecond * deltaTime);
                    }
                    return false;

                case LifeState.Downed:
                    BleedOutRemaining -= deltaTime;
                    if (BleedOutRemaining > 0f) return false;
                    Die();
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>Cura permanente (atadura). Zera as quedas: a atadura tira o jogador da ultima chance.</summary>
        public void HealPermanent(float amount, bool resetDowns = true)
        {
            if (State != LifeState.Alive || amount <= 0f) return;
            Health = Mathf.Min(_config.MaxHealth, Health + amount);
            TemporaryHealth = Mathf.Min(TemporaryHealth, _config.MaxHealth - Health);
            if (resetDowns) Downs = 0;
        }

        /// <summary>Tira o jogador da ultima chance (atadura).</summary>
        public void ResetDowns()
        {
            if (State == LifeState.Alive) Downs = 0;
        }

        /// <summary>Cura temporaria (pilula), limitada ao que falta para o maximo.</summary>
        public void AddTemporary(float amount)
        {
            if (State != LifeState.Alive || amount <= 0f) return;
            TemporaryHealth = Mathf.Min(TemporaryHealth + amount, _config.MaxHealth - Health);
        }

        /// <summary>Levanta um jogador caido com 1 HP permanente e o resto temporario.</summary>
        public bool Revive()
        {
            if (State != LifeState.Downed) return false;
            State = LifeState.Alive;
            BleedOutRemaining = 0f;
            Health = 1f;
            TemporaryHealth = Mathf.Max(0f, _config.ReviveTemporaryHealth - 1f);
            return true;
        }

        /// <summary>Volta um morto (armario de resgate) com vida permanente reduzida e sem quedas.</summary>
        public bool Respawn(float health)
        {
            if (State != LifeState.Dead) return false;
            State = LifeState.Alive;
            Health = Mathf.Clamp(health, 1f, _config.MaxHealth);
            TemporaryHealth = 0f;
            Downs = 0;
            BleedOutRemaining = 0f;
            return true;
        }

        private void Die()
        {
            State = LifeState.Dead;
            Health = 0f;
            TemporaryHealth = 0f;
            BleedOutRemaining = 0f;
        }
    }
}
