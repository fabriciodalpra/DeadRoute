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
        private static readonly int AttackVariantHash = Animator.StringToHash("AttackVariant");
        private static readonly int ActionHash = Animator.StringToHash("Action");
        private static readonly int PickUpHash = Animator.StringToHash("PickUp");
        private Interaction.PlayerRevive _revive;
        private readonly System.Collections.Generic.Dictionary<int, bool> _params = new();

        private bool HasParameter(int hash)
        {
            if (_params.TryGetValue(hash, out var has)) return has;
            has = false;
            foreach (var p in _animator.parameters) if (p.nameHash == hash) has = true;
            _params[hash] = has;
            return has;
        }

        /// <summary>Animacao rapida de pegar item (tronco), em todos os aparelhos.</summary>
        public void PlayPickUp()
        {
            if (_animator != null && HasParameter(PickUpHash)) _animator.SetTrigger(PickUpHash);
        }
        private static readonly int SwingHash = Animator.StringToHash("Swing");
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
        private static readonly int FireHash = Animator.StringToHash("Fire");
        private static readonly int ReloadingHash = Animator.StringToHash("Reloading");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int TurnHash = Animator.StringToHash("Turn");

        [Tooltip("Zumbi: camada da silhueta usada só enquanto ha cenario entre a camera e ele (-1 = nunca).")]
        [SerializeField] private int occludedLayer = -1;

        [Tooltip("Giro maximo do tronco em relacao as pernas (graus).")]
        [SerializeField] private float maxSpineTwist = 110f;

        [Tooltip("Velocidade que corresponde à corrida (blend 8 direcoes).")]
        [SerializeField] private float runSpeed = 4f;

        [Tooltip("Aparencias possiveis (filhos do Visual). Jogador: uma por id do dono; zumbi: uma só.")]
        [SerializeField] private Animator[] variants;
        [Tooltip("Distancia a um jogador vivo para o zumbi animar o ataque.")]
        [SerializeField] private float attackDistance = 1.7f;

        private NetworkObject _network;
        private ZombieAgent _zombie;
        private SpecialAbility _special;
        private PlayerHealth _health;
        private PlayerWeapons _weapons;
        private Animator _animator;
        private Vector3 _lastPosition;
        private float _speed;
        private byte _shownWeapon = byte.MaxValue;
        private Renderer[] _weaponRenderers;
        private float _nextAttackCheck;
        private bool _attacking;
        private int _hasAttackVariants = -1;

        private bool HasAttackVariants()
        {
            if (_hasAttackVariants < 0)
            {
                _hasAttackVariants = 0;
                foreach (var p in _animator.parameters) if (p.nameHash == AttackVariantHash) _hasAttackVariants = 1;
            }
            return _hasAttackVariants == 1;
        }
        private bool _humanoid;
        private Vector3 _localMove;
        private Transform _socket;
        private float _lastHealth = -1f;
        private float _nextHit;
        private PlayerController _player;
        private Transform[] _spine;
        private float _lastYaw;
        private float _turnRate;
        private Renderer[] _bodyRenderers;
        private int _aliveLayer = -1;
        private bool _shownDead;
        private bool _occluded;
        private float _nextOcclusionCheck;
        private static readonly RaycastHit[] OcclusionHits = new RaycastHit[8];

        private void Awake()
        {
            TryGetComponent(out _network);
            TryGetComponent(out _zombie);
            TryGetComponent(out _special);
            TryGetComponent(out _health);
            TryGetComponent(out _weapons);
            TryGetComponent(out _player);
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _speed = 0f;
            if (_weapons != null)
            {
                _weapons.Swung += OnSwung;
                _weapons.Fired += OnFired;
            }
            if (_animator != null)
            {
                _animator.Rebind(); // zumbi saindo do pool: volta para a pose viva
                _animator.Update(0f);
            }
        }

        private void OnDisable()
        {
            if (_weapons != null)
            {
                _weapons.Swung -= OnSwung;
                _weapons.Fired -= OnFired;
            }
        }

        /// <summary>Ponta do cano da arma visivel (só apresentacao: o acerto é calculado pelo host a partir do corpo).</summary>
        public bool TryGetMuzzle(out Vector3 position)
        {
            position = default;
            if (_socket == null) return false;
            for (var i = 0; i < _socket.childCount; i++)
            {
                var weapon = _socket.GetChild(i);
                if (!weapon.gameObject.activeSelf) continue;
                var muzzle = weapon.Find("Muzzle");
                if (muzzle == null) return false;
                position = muzzle.position;
                return true;
            }
            return false;
        }

        private void OnFired()
        {
            if (_animator != null && _humanoid) _animator.SetTrigger(FireHash);
        }

        private void OnSwung()
        {
            if (_animator != null) _animator.SetTrigger(SwingHash);
        }

        private bool SelectVariant()
        {
            if (variants == null || variants.Length == 0) return false;
            if (_network != null && !_network.IsSpawned && variants.Length > 1) return false;
            var index = variants.Length == 1 || _network == null ? 0 : (int)((TryGetComponent<PlayerHealth>(out var actorHealth) ? actorHealth.ActorId : _network.OwnerClientId) % (ulong)variants.Length);
            for (var i = 0; i < variants.Length; i++)
            {
                if (variants[i] != null) variants[i].gameObject.SetActive(i == index);
            }
            _animator = variants[index];
            if (_animator == null) return false;
            // Jogador: sempre anima (o giro do tronco no LateUpdate precisa da pose nova a cada quadro).
            _animator.cullingMode = _player != null ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            _weaponRenderers = _weapons != null ? _animator.GetComponentsInChildren<Renderer>(true) : null;
            _socket = FindDeep(_animator.transform, "WeaponSocket");
            _humanoid = _animator.isHuman;
            _bodyRenderers = _animator.GetComponentsInChildren<Renderer>(true);
            _aliveLayer = _bodyRenderers.Length > 0 ? _bodyRenderers[0].gameObject.layer : -1;
            _shownDead = false;
            if (_humanoid && _player != null)
            {
                var list = new System.Collections.Generic.List<Transform>();
                foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
                {
                    var t = _animator.GetBoneTransform(bone);
                    if (t != null) list.Add(t);
                }
                _spine = list.ToArray();
            }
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
            if (_humanoid && _health != null)
            {
                // Pernas em 8 direcoes: velocidade no espaco do personagem (corre para tras atirando para frente).
                var local = transform.InverseTransformDirection(delta / dt) / Mathf.Max(0.1f, runSpeed);
                if (local.sqrMagnitude > 1f) local.Normalize();
                if (instant > 20f) local = Vector3.zero;
                _localMove = Vector3.Lerp(_localMove, local, 1f - Mathf.Exp(-dt * 10f));
                _animator.SetFloat(MoveXHash, _localMove.x);
                _animator.SetFloat(MoveZHash, _localMove.z);

                // Giro no lugar: pernas girando parado (velocidade angular da raiz).
                var yawNow = transform.eulerAngles.y;
                var rate = Mathf.DeltaAngle(_lastYaw, yawNow) / dt;
                _lastYaw = yawNow;
                _turnRate = Mathf.Lerp(_turnRate, rate, 1f - Mathf.Exp(-dt * 12f));
                var turning = _speed < 0.4f && Mathf.Abs(_turnRate) > 90f;
                _animator.SetFloat(TurnHash, turning ? Mathf.Sign(_turnRate) : 0f);
            }

            if (_zombie != null)
            {
                _animator.SetBool(DeadHash, _zombie.IsDead);
                // Chorona chorando no chao / Saltador agachado para o pulo: usa a pose "caido".
                var crouching = _special != null && !_zombie.IsDead && _special.IsCrouching;
                _animator.SetBool(DownedHash, crouching);
                UpdateOcclusion();
                if (Time.time >= _nextAttackCheck)
                {
                    _nextAttackCheck = Time.time + 0.2f;
                    var wasAttacking = _attacking;
                    _attacking = !_zombie.IsDead && !crouching && NearLivingPlayer();
                    // Zumbi nao soca: sorteia garra D/E, agarrar e morder ou pancada a cada novo ataque.
                    if (_attacking && !wasAttacking && HasAttackVariants()) _animator.SetFloat(AttackVariantHash, Random.Range(0, 4));
                }
                _animator.SetBool(AttackingHash, _attacking);
            }

            if (_health != null)
            {
                UpdateOcclusion();
                _animator.SetBool(DeadHash, _health.State == LifeState.Dead);
                _animator.SetBool(DownedHash, _health.State == LifeState.Downed);
                if (_revive == null) TryGetComponent(out _revive);
                if (_revive != null && HasParameter(ActionHash)) _animator.SetInteger(ActionHash, _revive.Action);
                // Reacao a dano (pela vida que chega da rede).
                var hp = _health.Health;
                if (_lastHealth >= 0f && hp < _lastHealth - 2f && Time.time >= _nextHit && _health.State == LifeState.Alive)
                {
                    _nextHit = Time.time + 0.6f;
                    _animator.SetTrigger(HitHash);
                }
                _lastHealth = hp;
            }

            if (_weapons != null)
            {
                UpdateWeapon();
                _animator.SetBool(ReloadingHash, _weapons.Reloading);
            }
        }

        // Depois do Animator: gira coluna/peito para a mira (as pernas seguem a raiz). A arma na mao acompanha.
        private void LateUpdate()
        {
            if (_spine == null || _spine.Length == 0 || _player == null || _animator == null || !_animator.isActiveAndEnabled) return;
            if (_health != null && _health.State != LifeState.Alive) return;
            var twist = Mathf.Clamp(Mathf.DeltaAngle(transform.eulerAngles.y, _player.AimYaw), -maxSpineTwist, maxSpineTwist);
            var part = twist / _spine.Length;
            for (var i = 0; i < _spine.Length; i++)
            {
                _spine[i].rotation = Quaternion.AngleAxis(part, Vector3.up) * _spine[i].rotation;
            }
        }

        // Silhueta só para zumbi vivo com cenario entre a camera e ele (checado a cada 0,25 s, defasado por zumbi).
        private void UpdateOcclusion()
        {
            if (occludedLayer < 0 || _bodyRenderers == null) return;
            var dead = _zombie != null ? _zombie.IsDead : _health != null && _health.State == LifeState.Dead;
            var occluded = _occluded;
            if (dead) occluded = false;
            else if (Time.time >= _nextOcclusionCheck)
            {
                _nextOcclusionCheck = Time.time + 0.25f + Random.value * 0.05f;
                occluded = IsBehindScenery();
            }
            if (occluded == _occluded && _shownDead == dead) return;
            _occluded = occluded;
            _shownDead = dead;
            var layer = occluded ? occludedLayer : _aliveLayer;
            for (var i = 0; i < _bodyRenderers.Length; i++) _bodyRenderers[i].gameObject.layer = layer;
        }

        private bool IsBehindScenery()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var target = transform.position + Vector3.up * 1.1f;
            var from = cam.transform.position;
            var delta = target - from;
            var count = Physics.RaycastNonAlloc(from, delta.normalized, OcclusionHits, delta.magnitude - 0.4f, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var col = OcclusionHits[i].collider;
                // Outros personagens nao contam como cenario.
                if (col.GetComponentInParent<ZombieAgent>() != null || col.GetComponentInParent<PlayerHealth>() != null) continue;
                return true;
            }
            return false;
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
            _animator.SetBool(ArmedHash, weapon != null && !weapon.IsMelee);
            if (_socket != null)
            {
                // Personagem Synty: um filho por categoria no encaixe da mao.
                var category = weapon != null ? weapon.Category.ToString() : null;
                for (var i = 0; i < _socket.childCount; i++)
                {
                    var child = _socket.GetChild(i);
                    child.gameObject.SetActive(child.name == category);
                }
                return;
            }
            var wanted = weapon != null ? WeaponModelName(weapon) : null;
            for (var i = 0; i < _weaponRenderers.Length; i++)
            {
                var r = _weaponRenderers[i];
                if (!IsWeaponName(r.name)) continue;
                r.enabled = r.name == wanted;
            }
            _animator.SetBool(ArmedHash, weapon != null && !weapon.IsMelee);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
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
