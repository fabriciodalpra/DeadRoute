using DeadRoute.AI;
using DeadRoute.Data;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Presentation
{
    /// <summary>
    /// Anima o modelo do filho Visual (jogador ou zumbi) só lendo estado, em cada aparelho, sem rede extra:
    /// velocidade pelo deslocamento, caido/morto pela vida, arma equipada (mostra só o modelo da arma na mao),
    /// golpe corpo a corpo e zumbi "atacando" quando esta colado num jogador vivo.
    /// Jogadores têm varias aparencias (uma por jogador, pelo id do dono).
    /// </summary>
    public class CharacterAnimator : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int DeadHash = Animator.StringToHash("Dead");
        private static readonly int DownedHash = Animator.StringToHash("Downed");
        private static readonly int ArmedHash = Animator.StringToHash("Armed");
        private static readonly int AttackingHash = Animator.StringToHash("Attacking");
        private static readonly int SwingHash = Animator.StringToHash("Swing");

        [Tooltip("Aparencias possiveis (filhos do Visual). Jogador: uma por id do dono; zumbi: uma só.")]
        [SerializeField] private Animator[] variants;
        [Tooltip("Distancia a um jogador vivo para o zumbi animar o ataque.")]
        [SerializeField] private float attackDistance = 1.7f;

        private NetworkObject _network;
        private ZombieAgent _zombie;
        private PlayerHealth _health;
        private PlayerWeapons _weapons;
        private Animator _animator;
        private Vector3 _lastPosition;
        private float _speed;
        private byte _shownWeapon = byte.MaxValue;
        private Renderer[] _weaponRenderers;
        private float _nextAttackCheck;
        private bool _attacking;

        private void Awake()
        {
            TryGetComponent(out _network);
            TryGetComponent(out _zombie);
            TryGetComponent(out _health);
            TryGetComponent(out _weapons);
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _speed = 0f;
            if (_weapons != null) _weapons.Swung += OnSwung;
            if (_animator != null)
            {
                _animator.Rebind(); // zumbi saindo do pool: volta para a pose viva
                _animator.Update(0f);
            }
        }

        private void OnDisable()
        {
            if (_weapons != null) _weapons.Swung -= OnSwung;
        }

        private void OnSwung()
        {
            if (_animator != null) _animator.SetTrigger(SwingHash);
        }

        private bool SelectVariant()
        {
            if (variants == null || variants.Length == 0) return false;
            if (_network != null && !_network.IsSpawned && variants.Length > 1) return false;
            var index = variants.Length == 1 || _network == null ? 0 : (int)(_network.OwnerClientId % (ulong)variants.Length);
            for (var i = 0; i < variants.Length; i++)
            {
                if (variants[i] != null) variants[i].gameObject.SetActive(i == index);
            }
            _animator = variants[index];
            if (_animator == null) return false;
            _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _weaponRenderers = _weapons != null ? _animator.GetComponentsInChildren<Renderer>(true) : null;
            _shownWeapon = byte.MaxValue;
            return true;
        }

        private void Update()
        {
            if (_animator == null && !SelectVariant()) return;

            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var delta = transform.position - _lastPosition;
            delta.y = 0f;
            _lastPosition = transform.position;
            var instant = delta.magnitude / dt;
            if (instant > 20f) instant = 0f; // teleporte
            _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-dt * 10f));
            _animator.SetFloat(SpeedHash, _speed);

            if (_zombie != null)
            {
                _animator.SetBool(DeadHash, _zombie.IsDead);
                if (Time.time >= _nextAttackCheck)
                {
                    _nextAttackCheck = Time.time + 0.2f;
                    _attacking = !_zombie.IsDead && NearLivingPlayer();
                }
                _animator.SetBool(AttackingHash, _attacking);
            }

            if (_health != null)
            {
                _animator.SetBool(DeadHash, _health.State == LifeState.Dead);
                _animator.SetBool(DownedHash, _health.State == LifeState.Downed);
            }

            if (_weapons != null) UpdateWeapon();
        }

        private bool NearLivingPlayer()
        {
            var players = PlayerHealth.All;
            var sqr = attackDistance * attackDistance;
            var position = transform.position;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p.State == LifeState.Dead) continue;
                if ((p.transform.position - position).sqrMagnitude <= sqr) return true;
            }
            return false;
        }

        // Mostra só o modelo da arma equipada (o personagem vem com todas presas na mao).
        private void UpdateWeapon()
        {
            var weapon = _weapons.Equipped;
            var id = weapon != null ? weapon.Id : (byte)0;
            if (id == _shownWeapon || _weaponRenderers == null) return;
            _shownWeapon = id;
            var wanted = weapon != null ? WeaponModelName(weapon) : null;
            for (var i = 0; i < _weaponRenderers.Length; i++)
            {
                var r = _weaponRenderers[i];
                if (!IsWeaponName(r.name)) continue;
                r.enabled = r.name == wanted;
            }
            _animator.SetBool(ArmedHash, weapon != null && !weapon.IsMelee);
        }

        private static string WeaponModelName(WeaponData weapon) => weapon.Category switch
        {
            WeaponCategory.Smg => "SMG",
            WeaponCategory.Shotgun => "Shotgun",
            WeaponCategory.AssaultRifle or WeaponCategory.PrecisionRifle => "Rifle",
            WeaponCategory.Melee => weapon.DisplayName.ToLowerInvariant().Contains("faca") ? "Knife" : "WoodenBat_Barbed",
            _ => "Pistol",
        };

        private static bool IsWeaponName(string name) =>
            name == "Pistol" || name == "SMG" || name == "Shotgun" || name == "Rifle" || name == "Knife" || name == "Axe" ||
            name == "Guitar" || name == "Spear" || name == "WoodenBat_Barbed" || name == "WoodenBat_Saw";
    }
}
