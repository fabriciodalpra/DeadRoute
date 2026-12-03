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
        private PlayerHealth _actorHealth;
        /// <summary>Identidade para dano/estatisticas (bot ajudante tem a sua; ver PlayerHealth.ActorId).</summary>
        private ulong Actor => (_actorHealth != null ? _actorHealth : (_actorHealth = GetComponent<PlayerHealth>())) is { } h ? h.ActorId : OwnerClientId;

        public const byte PrimarySlot = 0;
        public const byte SecondarySlot = 1;
        public const byte MeleeSlot = 2;
        private const int MaxMeleeHits = 24;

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
        private readonly NetworkVariable<byte> _meleeId = new();
        private readonly NetworkVariable<ushort> _meleeDurability = new();

        private readonly Collider[] _meleeHits = new Collider[MaxMeleeHits];
        private readonly Combat.IDamageable[] _meleeDone = new Combat.IDamageable[MaxMeleeHits];
        private int _serverCombo;
        private float _serverComboResetAt;

        private PlayerController _controller;
        private PlayerInputReader _input;
        private PlayerHealth _health;
        private PlayerRevive _revive;
        private PlayerInventory _inventory;
        private PlayerRestraint _restraint;

        // Dono
        private float _ownerNextFire;
        private bool _ownerReloadRequested;

        // Host
        private float _serverFireBudget;
        private float _serverReloadEndsAt;

        public byte EquippedSlot => _equippedSlot.Value;
        public bool Reloading => _reloading.Value;

        /// <summary>Golpe corpo a corpo (em todos os aparelhos): animacao.</summary>
        public event System.Action Swung;

        /// <summary>Disparo (em todos os aparelhos): animacao de tiro.</summary>
        public event System.Action Fired;
        public WeaponData Equipped => Lookup(SlotWeaponId(EquippedSlot));
        /// <summary>Balas no pente; no corpo a corpo, golpes restantes ate quebrar.</summary>
        public int Magazine => EquippedSlot switch
        {
            PrimarySlot => _primaryMagazine.Value,
            SecondarySlot => _secondaryMagazine.Value,
            _ => _meleeDurability.Value,
        };
        public int Reserve => EquippedSlot switch
        {
            PrimarySlot => _primaryReserve.Value,
            SecondarySlot => _secondaryReserve.Value,
            _ => 0,
        };

        public WeaponData SlotWeapon(byte slot) => Lookup(SlotWeaponId(slot));

        public int SlotMagazine(byte slot) => slot switch
        {
            PrimarySlot => _primaryMagazine.Value,
            SecondarySlot => _secondaryMagazine.Value,
            _ => _meleeDurability.Value,
        };

        public int SlotReserve(byte slot) => slot switch
        {
            PrimarySlot => _primaryReserve.Value,
            SecondarySlot => _secondaryReserve.Value,
            _ => 0,
        };

        /// <summary>Dono (barra de armas): equipa o slot; tocar na arma ja equipada recarrega.</summary>
        public void RequestEquip(byte slot)
        {
            if (!IsOwner) return;
            if (slot == EquippedSlot)
            {
                var weapon = Equipped;
                if (weapon != null && !weapon.IsMelee) RequestReload();
                return;
            }
            EquipSlotRpc(slot);
        }

        [Rpc(SendTo.Server)]
        private void EquipSlotRpc(byte slot, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || slot > MeleeSlot) return;
            if (_health != null && _health.State != LifeState.Alive) return; // caido fica na pistola
            if (SlotWeaponId(slot) == 0) return;
            _reloading.Value = false;
            _equippedSlot.Value = slot;
        }

        private byte SlotWeaponId(byte slot) => slot switch
        {
            PrimarySlot => _primaryId.Value,
            SecondarySlot => _secondaryId.Value,
            MeleeSlot => _meleeId.Value,
            _ => 0,
        };

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _input = GetComponent<PlayerInputReader>();
            TryGetComponent(out _health);
            TryGetComponent(out _revive);
            TryGetComponent(out _inventory);
            TryGetComponent(out _restraint);
        }

        public override void OnNetworkSpawn()
        {
            _reloading.OnValueChanged += OnReloadingChanged;
            if (!IsServer) return;

            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (rules == null) return;

            GiveWeapon(SecondarySlot, rules.StartingSecondaryWeaponId);
            GiveWeapon(PrimarySlot, rules.StartingPrimaryWeaponId);
            GiveWeapon(MeleeSlot, rules.StartingMeleeWeaponId);
            _equippedSlot.Value = _primaryId.Value != 0 ? PrimarySlot : SecondarySlot;
            _serverFireBudget = FireBudgetCap;
        }

        public override void OnNetworkDespawn()
        {
            _reloading.OnValueChanged -= OnReloadingChanged;
        }

        // Som de recarga em todos os aparelhos (o estado vem do host).
        private void OnReloadingChanged(bool previous, bool current)
        {
            if (current && !previous) Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Reload, transform.position, 0.8f);
        }

        private static void PlayFireSound(WeaponData weapon, Vector3 position)
        {
            if (weapon.FireClip != null)
            {
                Audio.GameAudio.Play(weapon.FireClip, Audio.AudioBus.Weapons, position);
                return;
            }
            var kind = weapon.Category switch
            {
                WeaponCategory.HeavyPistol => Audio.ProceduralSfx.Kind.HeavyPistol,
                WeaponCategory.Smg => Audio.ProceduralSfx.Kind.Smg,
                WeaponCategory.Shotgun => Audio.ProceduralSfx.Kind.Shotgun,
                WeaponCategory.AssaultRifle => Audio.ProceduralSfx.Kind.Rifle,
                WeaponCategory.PrecisionRifle => Audio.ProceduralSfx.Kind.Sniper,
                WeaponCategory.Melee => Audio.ProceduralSfx.Kind.Melee,
                _ => Audio.ProceduralSfx.Kind.Pistol,
            };
            Audio.GameAudio.Play(kind, position);
        }

        /// <summary>Host: volta ao equipamento inicial (nova tentativa).</summary>
        public void ServerResetLoadout()
        {
            if (!IsServer) return;
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (rules == null) return;
            _reloading.Value = false;
            GiveWeapon(SecondarySlot, rules.StartingSecondaryWeaponId);
            GiveWeapon(PrimarySlot, rules.StartingPrimaryWeaponId);
            GiveWeapon(MeleeSlot, rules.StartingMeleeWeaponId);
            _equippedSlot.Value = _primaryId.Value != 0 ? PrimarySlot : SecondarySlot;
            _serverFireBudget = FireBudgetCap;
            _serverCombo = 0;
        }

        private float _ownerSwingFxAt = -1f;
        private Vector3 _ownerSwingAim;
        private float _serverMeleeAt = -1f;
        private Vector3 _serverMeleeAim;
        private bool _serverMeleeFinisher;

        private void Update()
        {
            // Dono: efeito do golpe no impacto (a animacao comecou no toque).
            if (_ownerSwingFxAt >= 0f && Time.time >= _ownerSwingFxAt)
            {
                _ownerSwingFxAt = -1f;
                var swingWeapon = Equipped;
                if (swingWeapon != null && swingWeapon.IsMelee) DrawSwing(swingWeapon, ShotOrigin(), _ownerSwingAim);
            }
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
            if (_revive != null && _revive.HoldTarget is CoopInteractable { BlocksFire: true }) return;
            if (_restraint != null && _restraint.IsGrabbed) return;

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

            if (weapon.IsMelee)
            {
                Swung?.Invoke();
                PlayFireSound(weapon, origin);
                _ownerSwingFxAt = Time.time + weapon.MeleeImpactDelay;
                _ownerSwingAim = aim;
                MeleeRpc(aim);
                _ownerNextFire = Time.time + Mathf.Max(weapon.FireInterval, weapon.MeleeImpactDelay + 0.15f);
                return;
            }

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
            if (_health != null && CoopInteractable.IsBlockingFire(_health)) return;
            if (_restraint != null && _restraint.IsGrabbed) return;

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

            // Primaria -> secundaria -> corpo a corpo, pulando slots vazios.
            for (var step = 1; step <= 3; step++)
            {
                var target = (byte)((_equippedSlot.Value + step) % 3);
                if (SlotWeaponId(target) == 0) continue;
                _reloading.Value = false;
                _equippedSlot.Value = target;
                return;
            }
        }

        [Rpc(SendTo.Server)]
        private void MeleeRpc(Vector3 aim, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (_health != null && !_health.IsAlive) return;
            if (_revive != null && _revive.IsReviving) return;
            if (_inventory != null && _inventory.IsUsing) return;

            var weapon = Equipped;
            if (weapon == null || !weapon.IsMelee || _serverFireBudget < 1f) return;
            _serverFireBudget -= 1f;

            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f) aim = transform.forward;
            aim.Normalize();

            // Combo de 3 golpes (GDD): o ultimo empurra e atordoa.
            if (Time.time > _serverComboResetAt) _serverCombo = 0;
            _serverCombo = (_serverCombo % Mathf.Max(1, weapon.ComboHits)) + 1;
            _serverComboResetAt = Time.time + weapon.FireInterval * 2.5f;
            var finisher = _serverCombo == weapon.ComboHits;

            // Dano só no impacto da animacao; os outros aparelhos ja animam agora.
            _serverMeleeAt = Time.time + weapon.MeleeImpactDelay;
            _serverMeleeAim = aim;
            _serverMeleeFinisher = finisher;
            MeleeStartRpc();
        }

        private void ServerMeleeImpact()
        {
            _serverMeleeAt = -1f;
            if (_health != null && !_health.IsAlive) return;
            var weapon = Equipped;
            if (weapon == null || !weapon.IsMelee) return; // trocou de arma no meio do golpe
            var aim = _serverMeleeAim;
            var hits = ServerMeleeHits(weapon, aim, _serverMeleeFinisher);
            if (hits > 0 && weapon.Durability > 0)
            {
                _meleeDurability.Value = (ushort)Mathf.Max(0, _meleeDurability.Value - 1);
                if (_meleeDurability.Value == 0)
                {
                    Debug.Log($"[Dead Route] {weapon.DisplayName} do jogador {OwnerClientId} quebrou.");
                    _meleeId.Value = 0;
                    _equippedSlot.Value = _primaryId.Value != 0 ? PrimarySlot : SecondarySlot;
                }
            }
            MeleeFxRpc(aim);
        }

        private int ServerMeleeHits(WeaponData weapon, Vector3 aim, bool finisher)
        {
            var center = transform.position + Vector3.up;
            var count = Physics.OverlapSphereNonAlloc(center, weapon.Range, _meleeHits, hitMask, QueryTriggerInteraction.Ignore);
            var minDot = Mathf.Cos(weapon.SpreadDegrees * 0.5f * Mathf.Deg2Rad);
            var done = 0;
            var maxTargets = Mathf.Max(1, weapon.Penetration);

            for (var i = 0; i < count && done < maxTargets; i++)
            {
                var col = _meleeHits[i];
                if (col.transform.IsChildOf(transform)) continue;
                var target = col.GetComponentInParent<Combat.IDamageable>();
                if (target == null || !target.CanReceiveDamage || AlreadyHit(target, done)) continue;

                var targetPos = ((Component)target).transform.position;
                var to = targetPos - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f && Vector3.Dot(aim, to.normalized) < minDot) continue;

                _meleeDone[done++] = target;
                var dir = to.sqrMagnitude > 0.01f ? to.normalized : aim;
                var weak = col.TryGetComponent<WeakPoint>(out _)
                           || (target is IBackWeakPoint back && WeakPointRules.IsBackHit(dir, back.Forward, back.BackWeakPointAngle));
                var damage = weak ? weapon.Damage * weapon.WeakPointMultiplier : weapon.Damage;
                target.ApplyDamage(new DamageInfo(damage, DamageSource.Player, Actor, targetPos, dir, weak,
                    finisher ? weapon.Knockback : 0f, finisher ? WeaponStaggerSeconds() * 2f : 0f));
            }

            for (var i = 0; i < done; i++) _meleeDone[i] = null;
            return done;
        }

        private bool AlreadyHit(Combat.IDamageable target, int count)
        {
            for (var i = 0; i < count; i++)
            {
                if (ReferenceEquals(_meleeDone[i], target)) return true;
            }
            return false;
        }

        // Outros aparelhos: animacao e som do golpe no toque; efeito no impacto.
        [Rpc(SendTo.NotOwner)]
        private void MeleeStartRpc()
        {
            var weapon = Equipped;
            if (weapon == null || !weapon.IsMelee) return;
            Swung?.Invoke();
            PlayFireSound(weapon, ShotOrigin());
        }

        [Rpc(SendTo.NotOwner)]
        private void MeleeFxRpc(Vector3 aim)
        {
            var weapon = Equipped;
            if (weapon != null && weapon.IsMelee) DrawSwing(weapon, ShotOrigin(), aim);
        }

        // Greybox: o golpe aparece como um leque de traçantes curtos. No M3 vira animacao.
        private static void DrawSwing(WeaponData weapon, Vector3 origin, Vector3 aim)
        {
            Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Shove, origin, 0.8f); // pancada no impacto
            var tracers = TracerPool.Instance;
            if (tracers == null) return;
            for (var i = -2; i <= 2; i++)
            {
                var dir = Quaternion.Euler(0f, weapon.SpreadDegrees * 0.5f * i / 2f, 0f) * aim;
                tracers.Show(origin + dir * 0.4f, origin + dir * weapon.Range);
            }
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
            if (_serverMeleeAt >= 0f && Time.time >= _serverMeleeAt) ServerMeleeImpact();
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

            if (slot == MeleeSlot)
            {
                _meleeId.Value = id;
                _meleeDurability.Value = weapon != null ? (ushort)Mathf.Max(1, weapon.Durability) : (ushort)0;
                return;
            }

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

        private CharacterAnimator _presentation;

        private void DrawShot(WeaponData weapon, Vector3 origin, Vector3 aim, ushort seed)
        {
            PlayFireSound(weapon, origin);
            Fired?.Invoke();
            if (_presentation == null) TryGetComponent(out _presentation);
            // Traçante sai da ponta do cano visivel (o acerto continua do corpo, igual no host).
            var gunTip = Vector3.zero;
            var hasMuzzle = _presentation != null && _presentation.TryGetMuzzle(out gunTip);
            var tracers = TracerPool.Instance;
            for (var i = 0; i < weapon.Pellets; i++)
            {
                var direction = SpreadPattern.Direction(aim, weapon.SpreadDegrees, seed, i);
                var end = ResolvePellet(weapon, origin, aim, seed, i, applyDamage: false);
                if (tracers == null) continue;
                if (hasMuzzle)
                {
                    // Paralelo ao tiro real: sai reto do cano na direcao do disparo e anda a mesma distancia.
                    var along = Vector3.Dot(end - origin, direction);
                    tracers.Show(gunTip, gunTip + direction * Mathf.Max(0.5f, along));
                }
                else
                {
                    tracers.Show(origin + direction * Mathf.Min(MuzzleForward, Vector3.Distance(origin, end)), end);
                }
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
                AttackerClientId = Actor,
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
