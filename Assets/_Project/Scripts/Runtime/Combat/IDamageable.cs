namespace DeadRoute.Combat
{
    /// <summary>Qualquer coisa que recebe dano. Implementacoes so mudam estado quando chamadas no host.</summary>
    public interface IDamageable
    {
        bool CanReceiveDamage { get; }
        void ApplyDamage(in DamageInfo damage);
    }
}
