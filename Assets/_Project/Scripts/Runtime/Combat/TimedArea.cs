using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>
    /// Area temporaria de arremessavel (fogo do molotov, bomba de barulho). NetworkObject de pool: o host configura,
    /// aplica dano por segundo (DamageVolume) e/ou atrai zumbis, e despawna ao fim. Clientes so veem o visual.
    /// </summary>
    [RequireComponent(typeof(DamageVolume))]
    public class TimedArea : NetworkBehaviour
    {
        private const float LureInterval = 0.5f;

        [SerializeField] private Transform visual;

        private readonly NetworkVariable<float> _radius = new(1f);

        private static readonly System.Collections.Generic.List<TimedArea> AllAreas = new();
        public static System.Collections.Generic.IReadOnlyList<TimedArea> All => AllAreas;

        private DamageVolume _volume;
        private float _endsAt;
        private float _lureRadius;
        private float _nextLure;

        private void Awake()
        {
            _volume = GetComponent<DamageVolume>();
            if (visual == null) visual = transform.Find("Visual");
        }

        public override void OnNetworkSpawn()
        {
            AllAreas.Add(this);
            _radius.OnValueChanged += OnRadiusChanged;
            ApplyRadius(_radius.Value);
        }

        public override void OnNetworkDespawn()
        {
            AllAreas.Remove(this);
            _radius.OnValueChanged -= OnRadiusChanged;
        }

        /// <summary>Host, logo apos o spawn.</summary>
        public void Configure(float radius, float damagePerSecond, float seconds, ulong attackerClientId, float lureRadius,
            DamageSource source = DamageSource.Player)
        {
            if (!IsServer) return;
            _radius.Value = radius;
            _volume.Configure(damagePerSecond, new Vector3(radius * 2f, 2f, radius * 2f), source, attackerClientId);
            _endsAt = Time.time + seconds;
            _lureRadius = lureRadius;
            _nextLure = 0f;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;

            if (_lureRadius > 0f && Time.time >= _nextLure)
            {
                _nextLure = Time.time + LureInterval;
                AreaEffects.LureZombies(transform.position, _lureRadius, Mathf.Max(LureInterval * 2f, _endsAt - Time.time));
            }

            if (Time.time >= _endsAt) NetworkObject.Despawn();
        }

        private void OnRadiusChanged(float previous, float current) => ApplyRadius(current);

        private void ApplyRadius(float radius)
        {
            if (visual != null) visual.localScale = new Vector3(radius * 2f, visual.localScale.y, radius * 2f);
        }
    }
}
