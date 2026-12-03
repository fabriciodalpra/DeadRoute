using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>Inimigo comum ou especial (GDD seção 8). HP base para 2 jogadores; escala em <see cref="DifficultyData"/>.</summary>
    [CreateAssetMenu(menuName = "Dead Route/Inimigo", fileName = "Enemy_")]
    public class EnemyData : ScriptableObject
    {
        [Tooltip("Id curto enviado pela rede. Unico entre os inimigos do DataRegistry.")]
        [SerializeField] private byte id;
        [SerializeField] private string displayName = "Inimigo";
        [SerializeField] private EnemyKind kind;
        [Tooltip("Especiais tem silhueta, cor e som de aviso proprios e sempre dropam algo.")]
        [SerializeField] private bool isSpecial;
        [Tooltip("Boss: vida escala por DifficultyData.BossHealthMultiplier e aparece na barra do HUD.")]
        [SerializeField] private bool isBoss;

        [Header("Vida e movimento")]
        [Min(1)] [SerializeField] private float maxHealth = 50f;
        [Min(0)] [SerializeField] private float moveSpeed = 1.6f;
        [Tooltip("Velocidade ao perseguir um jogador.")]
        [Min(0)] [SerializeField] private float chaseSpeed = 3f;
        [Tooltip("Distancia em que percebe um jogador sem barulho.")]
        [Min(0)] [SerializeField] private float detectionRange = 12f;

        [Tooltip("Cone nas costas que conta como ponto fraco, em graus (0 = nenhum). Decisao D13.")]
        [Range(0, 360)] [SerializeField] private float backWeakPointAngle = 120f;

        [Header("Ataque")]
        [Min(0)] [SerializeField] private float attackDamage = 8f;
        [Min(0.1f)] [SerializeField] private float attackRange = 1.4f;
        [Tooltip("Segundos entre ataques.")]
        [Min(0.1f)] [SerializeField] private float attackInterval = 1.2f;

        [Header("Habilidade especial (0 = nao usa)")]
        [Tooltip("Alcance para comecar a habilidade (investida, cuspe, puxao, grito) ou raio de atracao (Inchado).")]
        [Min(0)] [SerializeField] private float abilityRange;
        [Tooltip("Segundos entre usos.")]
        [Min(0)] [SerializeField] private float abilityCooldown;
        [Tooltip("Segundos de aviso antes de agir (telegraph).")]
        [Min(0)] [SerializeField] private float abilityWindup;
        [Tooltip("Dano (investida, explosao) ou dano por segundo (acido, puxao).")]
        [Min(0)] [SerializeField] private float abilityPower;
        [Tooltip("Raio do efeito (acido, explosao, impacto da investida).")]
        [Min(0)] [SerializeField] private float abilityRadius;
        [Tooltip("Duracao (investida, poca de acido, atracao).")]
        [Min(0)] [SerializeField] private float abilityDuration;
        [Tooltip("Quantidade (zumbis chamados pelo grito).")]
        [Min(0)] [SerializeField] private int abilityCount;

        [Header("Segunda habilidade (0 = nao usa): pedra do Brutamontes, vomito do Inchado")]
        [Min(0)] [SerializeField] private float secondaryRange;
        [Min(0)] [SerializeField] private float secondaryCooldown;
        [Min(0)] [SerializeField] private float secondaryWindup;
        [Tooltip("Dano (pedra) ou nada (vomito).")]
        [Min(0)] [SerializeField] private float secondaryPower;
        [Tooltip("Raio do impacto (pedra) ou meia abertura do cone em graus (vomito).")]
        [Min(0)] [SerializeField] private float secondaryRadius;
        [Tooltip("Duracao do efeito (cegueira do vomito).")]
        [Min(0)] [SerializeField] private float secondaryDuration;
        [Tooltip("Quantidade (zumbis chamados pelo vomito).")]
        [Min(0)] [SerializeField] private int secondaryCount;

        [Header("Drop")]
        [Range(0, 1)] [SerializeField] private float dropChance = 0.03f;

        public byte Id => id;
        public string DisplayName => displayName;
        public EnemyKind Kind => kind;
        public bool IsSpecial => isSpecial;
        public bool IsBoss => isBoss;
        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float ChaseSpeed => chaseSpeed;
        public float DetectionRange => detectionRange;
        public float BackWeakPointAngle => backWeakPointAngle;
        public float AttackDamage => attackDamage;
        public float AttackRange => attackRange;
        public float AttackInterval => attackInterval;
        public float DropChance => dropChance;
        public float AbilityRange => abilityRange;
        public float AbilityCooldown => abilityCooldown;
        public float AbilityWindup => abilityWindup;
        public float AbilityPower => abilityPower;
        public float AbilityRadius => abilityRadius;
        public float AbilityDuration => abilityDuration;
        public int AbilityCount => abilityCount;
        public float SecondaryRange => secondaryRange;
        public float SecondaryCooldown => secondaryCooldown;
        public float SecondaryWindup => secondaryWindup;
        public float SecondaryPower => secondaryPower;
        public float SecondaryRadius => secondaryRadius;
        public float SecondaryDuration => secondaryDuration;
        public int SecondaryCount => secondaryCount;

#if UNITY_EDITOR
        public void EditorSetBoss(bool boss)
        {
            isBoss = boss;
            if (boss) backWeakPointAngle = 140f; // costas largas: flanquear vale a pena
        }

        public void EditorSetupAbility(float range, float cooldown, float windup, float power, float radius, float duration, int count)
        {
            abilityRange = range; abilityCooldown = cooldown; abilityWindup = windup; abilityPower = power;
            abilityRadius = radius; abilityDuration = duration; abilityCount = count;
        }

        public void EditorSetupSecondary(float range, float cooldown, float windup, float power, float radius, float duration, int count)
        {
            secondaryRange = range; secondaryCooldown = cooldown; secondaryWindup = windup; secondaryPower = power;
            secondaryRadius = radius; secondaryDuration = duration; secondaryCount = count;
        }

        public void EditorSetup(byte newId, string name, EnemyKind newKind, bool special,
            float hp, float speed, float chase, float detect,
            float dmg, float atkRange, float atkInterval, float drop)
        {
            id = newId; displayName = name; kind = newKind; isSpecial = special;
            maxHealth = hp; moveSpeed = speed; chaseSpeed = chase; detectionRange = detect;
            attackDamage = dmg; attackRange = atkRange; attackInterval = atkInterval; dropChance = drop;
        }
#endif
    }
}
