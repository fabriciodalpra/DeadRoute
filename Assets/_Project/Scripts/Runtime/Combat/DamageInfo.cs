using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>Um golpe de dano. Montado e aplicado só no host.</summary>
    public readonly struct DamageInfo
    {
        /// <summary>Id de cliente de quem causou, ou <see cref="NoAttacker"/> para inimigos e ambiente.</summary>
        public const ulong NoAttacker = ulong.MaxValue;

        public readonly float Amount;
        public readonly ulong AttackerClientId;
        public readonly DamageSource Source;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly bool WeakPoint;
        /// <summary>Empurrao em metros na direcao do golpe (espingarda, empurrao do jogador).</summary>
        public readonly float Knockback;
        /// <summary>Segundos de atordoamento junto com o empurrao.</summary>
        public readonly float StaggerSeconds;

        public DamageInfo(float amount, DamageSource source, ulong attackerClientId = NoAttacker,
            Vector3 point = default, Vector3 direction = default, bool weakPoint = false,
            float knockback = 0f, float staggerSeconds = 0f)
        {
            Knockback = knockback;
            StaggerSeconds = staggerSeconds;
            Amount = amount;
            Source = source;
            AttackerClientId = attackerClientId;
            Point = point;
            Direction = direction;
            WeakPoint = weakPoint;
        }

        public bool FromPlayer => Source == DamageSource.Player && AttackerClientId != NoAttacker;
    }
}
