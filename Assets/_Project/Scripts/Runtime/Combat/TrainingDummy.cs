using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>
    /// Alvo de treino no greybox para testar armas antes dos zumbis. Vida no host; volta apos alguns segundos.
    /// O filho Visual encolhe conforme a vida (só le estado).
    /// </summary>
    public class TrainingDummy : NetworkBehaviour, IDamageable, IBackWeakPoint
    {
        [Min(1)] [SerializeField] private float maxHealth = 200f;
        [Min(0.5f)] [SerializeField] private float respawnSeconds = 3f;
        [SerializeField] private Transform visual;
        [Tooltip("Cone das costas que conta como ponto fraco (o alvo olha para +Z local).")]
        [Range(0, 360)] [SerializeField] private float backWeakPointAngle = 120f;

        private readonly NetworkVariable<float> _health = new();
        private float _respawnAt;
        private Vector3 _visualScale;

        public float Health => _health.Value;
        public bool CanReceiveDamage => IsSpawned && _health.Value > 0f;
        public float BackWeakPointAngle => backWeakPointAngle;
        public Vector3 Forward => transform.forward;

        private void Awake()
        {
            if (visual == null) visual = transform.Find("Visual");
            if (visual != null) _visualScale = visual.localScale;
        }

        public override void OnNetworkSpawn()
        {
            _health.OnValueChanged += OnHealthChanged;
            if (IsServer) _health.Value = maxHealth;
            OnHealthChanged(0f, _health.Value);
        }

        public override void OnNetworkDespawn()
        {
            _health.OnValueChanged -= OnHealthChanged;
        }

        public void ApplyDamage(in DamageInfo damage)
        {
            if (!IsServer || !CanReceiveDamage) return;
            _health.Value = Mathf.Max(0f, _health.Value - damage.Amount);
            if (damage.WeakPoint) Debug.Log($"[Dead Route] Ponto fraco: {damage.Amount:0} de dano em {name}.");
            if (_health.Value <= 0f)
            {
                _respawnAt = Time.time + respawnSeconds;
                Debug.Log($"[Dead Route] Alvo derrubado pelo jogador {damage.AttackerClientId}.");
            }
        }

        private void Update()
        {
            if (IsServer && _health.Value <= 0f && Time.time >= _respawnAt) _health.Value = maxHealth;
        }

        private void OnHealthChanged(float previous, float current)
        {
            if (visual == null) return;
            visual.gameObject.SetActive(current > 0f);
            var t = Mathf.Lerp(0.35f, 1f, current / maxHealth);
            visual.localScale = new Vector3(_visualScale.x, _visualScale.y * t, _visualScale.z);
        }
    }
}
