using DeadRoute.Combat;
using DeadRoute.Core;
using DeadRoute.Data;
using DeadRoute.Interaction;
using DeadRoute.Presentation;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Armas de fogo do jogador (primaria e secundaria). O dono le o input, desenha o traçante na hora e pede o tiro;
    /// o host valida cadencia, municao e posicao, faz o raycast e aplica o dano (docs/TECH.md, autoridade de rede).
    /// Corpo a corpo e arremessaveis entram depois.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerWeapons : NetworkBehaviour
    {
        public const byte PrimarySlot = 0;
        public const byte SecondarySlot = 1;

        private const float MuzzleHeight = 1.2f;
        // Só visual: o raio sai do centro do corpo, senao um zumbi colado (dentro do raio da arma) nao seria atingido.
        private const float MuzzleForward = 0.55f;
        // Folga para a posicao do dono (movimento é do dono e chega com atraso ao host).
        private const float OriginTolerance = 2.5f;
        // Tiros acumulaveis pelo host, para jitter de rede nao descartar tiros legitimos.
        private const float FireBudgetCap = 2f;

        [Tooltip("Camadas atingidas pelas balas.")]
        [SerializeField] private LayerMask hitMask = ~0;

        private readonly NetworkVariable<byte> _primaryId = new();
        private readonly NetworkVariable<byte> _secondaryId = new();
        private readonly NetworkVariable<byte> _equippedSlot = new(SecondarySlot);
        private readonly NetworkVariable<ushort> _primaryMagazine = new();
        private readonly NetworkVariable<ushort> _primaryReserve = new();
        private readonly NetworkVariable<ushort> _secondaryMagazine = new();
        private readonly NetworkVariable<ushort> _secondaryReserve = new();
        private readonly NetworkVariable<bool> _reloading = new();

        private PlayerController _controller;
        private PlayerInputReader _input;
        private PlayerHealth _health;
        private PlayerRevive _revive;
        private PlayerInventory _inventory;

        // Dono
        private float _ownerNextFire;
        private bool _ownerReloadRequested;

        // Host
        private float _serverFireBudget;
        private float _serverReloadEndsAt;

        public byte EquippedSlot => _equippedSlot.Value;
        public bool Reloading => _reloading.Value;
        public WeaponData Equipped => Lookup(EquippedSlot == PrimarySlot ? _primaryId.Value : _secondaryId.Value);
        public int Magazine => EquippedSlot == PrimarySlot ? _primaryMagazine.Value : _secondaryMagazine.Value;
        public int Reserve => EquippedSlot == PrimarySlot ? _primaryReserve.Value : _secondaryReserve.Value;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _input = GetComponent<PlayerInputReader>();
            TryGetComponent(out _health);
            TryGetComponent(out _revive);
            TryGetComponent(out _inventory);
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;

            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (rules == null) return;

            GiveWeapon(SecondarySlot, rules.StartingSecondaryWeaponId);
            GiveWeapon(PrimarySlot, rules.StartingPrimaryWeaponId);
            _equippedSlot.Value = _primaryId.Value != 0 ? PrimarySlot : SecondarySlot;
            _serverFireBudget = FireBudgetCap;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerUpdate();
            if (IsOwner) OwnerUpdate();
        }

        // ---------- Dono ----------

        private void OwnerUpdate()
        {
            if (_health != null && _health.State == LifeState.Dead) return;
            if (_revive != null && _revive.IsReviving) return;
            if (_inventory != null && _inventory.IsUsing) return;

            var weapon = Equipped;
            if (weapon == null) return;

            if (_input.SwitchWeaponPressed) SwitchWeaponRpc();
            if (_input.ReloadPressed) RequestReload();

            if (!_reloading.Value) _ownerReloadRequested = false;
            if (!_input.FireHeld || _reloading.Value || Time.time < _ownerNextFire) return;

            if (Magazine <= 0)
            {
                RequestReload();
                return;
            }

            var aim = _controller.AimDirection;
            var origin = ShotOrigin();
            var seed = (ushort)Random.Range(0, ushort.MaxValue);

            DrawShot(weapon, origin, aim, seed);
            FireRpc(origin, aim, seed);
            _ownerNextFire = Time.time + weapon.FireInterval;
        }

        private void RequestReload()
        {
            if (_ownerReloadRequested || _reloading.Value) return;
            _ownerReloadRequested = true;
            ReloadRpc();
        }

        private Vector3 ShotOrigin()
        {
            return transform.position + Vector3.up * MuzzleHeight;
        }

        // ---------- Pedidos ao host ----------

        [Rpc(SendTo.Server)]
        private void FireRpc(Vector3 origin, Vector3 aim, ushort seed, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (_health != null && !CanShoot()) return;
            if (_reloading.Value) return;
            if (_revive != null && _revive.IsReviving) return;
            if (_inventory != null && _inventory.IsUsing) return;

            var weapon = Equipped;
            if (weapon == null) return;

            if (_serverFireBudget < 1f) return;
            if ((origin - ShotOrigin()).sqrMagnitude > OriginTolerance * OriginTolerance) return;
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f) return;
            aim.Normalize();

            if (!ConsumeRound()) return;
            _serverFireBudget -= 1f;

            ResolveShot(weapon, origin, aim, seed, applyDamage: true);
            ShotFxRpc(origin, aim, seed);
        }

        [Rpc(SendTo.Server)]
        private void ReloadRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            ServerStartReload();
        }

        [Rpc(SendTo.Server)]
        private void SwitchWeaponRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (_health != null && _health.State != LifeState.Alive) return; // caido fica na pistola

            var target = _equippedSlot.Value == PrimarySlot ? SecondarySlot : PrimarySlot;
            var targetId = target == PrimarySlot ? _primaryId.Value : _secondaryId.Value;
            if (targetId == 0) return;

            _reloading.Value = false;
            _equippedSlot.Value = target;
        }

        // ---------- Efeitos para os outros clientes ----------

        [Rpc(SendTo.NotOwner)]
        private void ShotFxRpc(Vector3 origin, Vector3 aim, ushort seed)
        {
            var weapon = Equipped;
            if (weapon != null) DrawShot(weapon, origin, aim, seed);
        }

        // ---------- Host ----------

        private void ServerUpdate()
        {
            var weapon = Equipped;
            if (weapon != null)
            {
                _serverFireBudget = Mathf.Min(FireBudgetCap, _serverFireBudget + weapon.FireRate * Time.deltaTime);
            }

            // Caido: forca a pistola (GDD seção 5).
            if (_health != null && _health.State == LifeState.Downed && _equippedSlot.Value != SecondarySlot)
            {
                _reloading.Value = false;
                _equippedSlot.Value = SecondarySlot;
            }

            if (_reloading.Value && Time.time >= _serverReloadEndsAt) ServerFinishReload();
        }

        private bool CanShoot()
        {
            switch (_health.State)
            {
                case LifeState.Alive: return true;
                case LifeState.Downed: return _equippedSlot.Value == SecondarySlot;
                default: return false;
            }
        }

        private void GiveWeapon(byte slot, byte weaponId)
        {
            var weapon = Lookup(weaponId);
            var id = weapon != null ? weaponId : (byte)0;
            var magazine = weapon != null ? (ushort)weapon.MagazineSize : (ushort)0;
            var reserve = weapon != null && !weapon.InfiniteAmmo ? (ushort)weapon.MaxReserveAmmo : (ushort)0;

            if (slot == PrimarySlot)
            {
                _primaryId.Value = id;
                _primaryMagazine.Value = magazine;
                _primaryReserve.Value = reserve;
            }
            else
            {
                _secondaryId.Value = id;
                _secondaryMagazine.Value = magazine;
                _secondaryReserve.Value = reserve;
            }
        }

        private bool ConsumeRound()
        {
            var magazine = EquippedSlot == PrimarySlot ? _primaryMagazine : _secondaryMagazine;
            if (magazine.Value == 0) return false;
            magazine.Value--;
            return true;
        }

        /// <summary>Host: repoe a reserva das armas (pilha de municao). Retorna true se precisava.</summary>
        public bool RefillReserve(float fraction)
        {
            if (!IsServer) return false;
            var changed = Refill(_primaryId.Value, _primaryReserve, fraction);
            changed |= Refill(_secondaryId.Value, _secondaryReserve, fraction);
            return changed;
        }

        /// <summary>Alguma arma com reserva abaixo do maximo.</summary>
        public bool NeedsAmmo => NeedsRefill(_primaryId.Value, _primaryReserve.Value) || NeedsRefill(_secondaryId.Value, _secondaryReserve.Value);

        private static bool NeedsRefill(byte weaponId, int reserve)
        {
            var weapon = Lookup(weaponId);
            return weapon != null && !weapon.InfiniteAmmo && reserve < weapon.MaxReserveAmmo;
        }

        private static bool Refill(byte weaponId, NetworkVariable<ushort> reserve, float fraction)
        {
            var weapon = Lookup(weaponId);
            if (weapon == null || weapon.InfiniteAmmo || reserve.Value >= weapon.MaxReserveAmmo) return false;
            var amount = Mathf.CeilToInt(weapon.MaxReserveAmmo * Mathf.Clamp01(fraction));
            reserve.Value = (ushort)Mathf.Min(weapon.MaxReserveAmmo, reserve.Value + amount);
            return true;
        }

        private void ServerStartReload()
        {
            var weapon = Equipped;
            if (weapon == null || _reloading.Value || weapon.IsMelee) return;
            if (Magazine >= weapon.MagazineSize) return;
            if (!weapon.InfiniteAmmo && Reserve <= 0) return;
            if (_health != null && _health.State == LifeState.Dead) return;

            _reloading.Value = true;
            _serverReloadEndsAt = Time.time + weapon.ReloadTime;
        }

        private void ServerFinishReload()
        {
            _reloading.Value = false;
            var weapon = Equipped;
            if (weapon == null) return;

            var primary = EquippedSlot == PrimarySlot;
            var magazine = primary ? _primaryMagazine : _secondaryMagazine;
            var reserve = primary ? _primaryReserve : _secondaryReserve;

            var needed = weapon.MagazineSize - magazine.Value;
            var taken = weapon.InfiniteAmmo ? needed : Mathf.Min(needed, reserve.Value);
            magazine.Value = (ushort)(magazine.Value + taken);
            if (!weapon.InfiniteAmmo) reserve.Value = (ushort)(reserve.Value - taken);
        }

        // ---------- Comum ----------

        private void DrawShot(WeaponData weapon, Vector3 origin, Vector3 aim, ushort seed)
        {
            var tracers = TracerPool.Instance;
            for (var i = 0; i < weapon.Pellets; i++)
            {
                var direction = SpreadPattern.Direction(aim, weapon.SpreadDegrees, seed, i);
                var end = ResolvePellet(weapon, origin, aim, seed, i, applyDamage: false);
                var muzzle = origin + direction * Mathf.Min(MuzzleForward, Vector3.Distance(origin, end));
                if (tracers != null) tracers.Show(muzzle, end);
            }
        }

        private void ResolveShot(WeaponData weapon, Vector3 origin, Vector3 aim, ushort seed, bool applyDamage)
        {
            for (var i = 0; i < weapon.Pellets; i++)
            {
                ResolvePellet(weapon, origin, aim, seed, i, applyDamage);
            }
        }

        private Vector3 ResolvePellet(WeaponData weapon, Vector3 origin, Vector3 aim, ushort seed, int pellet, bool applyDamage)
        {
            var shot = new HitscanResolver.Shot
            {
                Origin = origin,
                Direction = SpreadPattern.Direction(aim, weapon.SpreadDegrees, seed, pellet),
                Range = weapon.Range,
                Penetration = weapon.Penetration,
                Damage = weapon.Damage,
                WeakPointMultiplier = weapon.WeakPointMultiplier,
                AttackerClientId = OwnerClientId,
                IgnoreRoot = transform,
                Knockback = weapon.Knockback,
                StaggerSeconds = WeaponStaggerSeconds(),
            };
            return HitscanResolver.Resolve(shot, hitMask, applyDamage);
        }

        private static float WeaponStaggerSeconds()
        {
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            return rules != null ? rules.WeaponStaggerSeconds : 0.35f;
        }

        private static WeaponData Lookup(byte id)
        {
            if (id == 0) return null;
            var registry = GameRules.Instance != null ? GameRules.Instance.Registry : null;
            return registry != null && registry.TryGetWeapon(id, out var weapon) ? weapon : null;
        }
    }
}
