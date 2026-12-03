using DeadRoute.CameraRig;
using DeadRoute.Interaction;
using DeadRoute.Level;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Movimento top-down relativo a camera, corrida e rotacao para a mira.
    /// So o dono do objeto le input e move; os outros veem pelo OwnerNetworkTransform.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerController : NetworkBehaviour
    {
        private static readonly Color[] PlayerColors =
        {
            new Color(0.20f, 0.55f, 0.95f),
            new Color(0.95f, 0.45f, 0.20f),
            new Color(0.30f, 0.80f, 0.40f),
            new Color(0.85f, 0.30f, 0.75f),
        };

        [Header("Movimento")]
        [SerializeField] private float moveSpeed = 4f;
        [SerializeField] private float sprintMultiplier = 1.5f;
        [SerializeField] private float turnSpeed = 900f;
        [Tooltip("Parado: as pernas só giram quando a mira passa deste angulo (o tronco cobre o resto).")]
        [SerializeField] private float idleTurnThreshold = 70f;
        [Tooltip("Velocidade do giro das pernas parado (graus/s), com animacao de passo no lugar.")]
        [SerializeField] private float idleTurnSpeed = 420f;
        [SerializeField] private float gravity = -20f;

        [Header("Visual")]
        [SerializeField] private Renderer bodyRenderer;

        public static PlayerController Local { get; private set; }

        /// <summary>Direcao de mira no plano (normalizada). Usada pelas armas do dono.</summary>
        public Vector3 AimDirection => _aimDirection.sqrMagnitude > 0.0001f ? _aimDirection : transform.forward;

        private CharacterController _cc;
        private PlayerInputReader _input;
        private PlayerHealth _health;
        private PlayerRevive _revive;
        private PlayerInventory _inventory;
        private PlayerRestraint _restraint;
        private float _verticalVelocity;
        private Plane _groundPlane;
        private Vector3 _aimDirection;
        private bool _idleTurning;
        private PlayerWeapons _weapons;

        // Direcao da mira (yaw em 256 passos) para os outros aparelhos girarem o tronco do personagem.
        private readonly NetworkVariable<byte> _aimYaw = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Yaw da mira em graus (dono: exato; outros: pela rede).</summary>
        public float AimYaw => IsOwner || !IsSpawned
            ? Mathf.Atan2(AimDirection.x, AimDirection.z) * Mathf.Rad2Deg
            : _aimYaw.Value * (360f / 256f);

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();
            TryGetComponent(out _health);
            TryGetComponent(out _revive);
            TryGetComponent(out _inventory);
            TryGetComponent(out _restraint);
            _input.enabled = false;
        }

        public override void OnNetworkSpawn()
        {
            ApplyColor();

            if (!IsOwner) return;

            // Bot ajudante (dono = host): IA propria, sem camera nem toque.
            if (TryGetComponent<PlayerHealth>(out var health) && health.IsCompanion)
            {
                _input.enabled = true;
                if (GetComponent<Dev.BotDriver>() == null) gameObject.AddComponent<Dev.BotDriver>();
                MoveToSpawnPoint();
                return;
            }

            Local = this;
            _input.enabled = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Dev.DevAutoConnect.BotRequested && GetComponent<Dev.BotDriver>() == null) gameObject.AddComponent<Dev.BotDriver>();
#endif
            MoveToSpawnPoint();

            if (TopDownCamera.Instance != null)
            {
                TopDownCamera.Instance.SetTarget(transform, snap: true);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
        }

        /// <summary>Host pede ao dono para teleportar (o movimento é do dono, o host nao mexe direto no transform).</summary>
        [Rpc(SendTo.Owner)]
        public void TeleportRpc(Vector3 position, Quaternion rotation)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _cc.enabled = true;
            _verticalVelocity = 0f;
        }

        private void MoveToSpawnPoint()
        {
            var actor = TryGetComponent<PlayerHealth>(out var h) ? h.ActorId : OwnerClientId;
            // Bot 1 usa o ultimo ponto da safe room (o host usa o primeiro).
            var index = actor >= PlayerHealth.CompanionActorBase ? (int)(PlayerHealth.CompanionActorBase + 4 - actor) : (int)actor;
            var point = SpawnPoints.Get(index);
            if (point == null) return;

            // Um pouco acima do chao: nascer encostado na superficie pode atravessar o colisor no primeiro frame.
            _cc.enabled = false;
            transform.SetPositionAndRotation(point.position + Vector3.up * 0.1f, point.rotation);
            _cc.enabled = true;
            _verticalVelocity = 0f;
        }

        private void ApplyColor()
        {
            if (bodyRenderer == null) return;
            var actor = TryGetComponent<PlayerHealth>(out var h) ? h.ActorId : OwnerClientId;
            var color = PlayerColors[(int)(actor % (ulong)PlayerColors.Length)];
            bodyRenderer.material.color = color;
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            // Preso pelo Agarrador: é arrastado ate ele e ignora a entrada.
            if (_restraint != null && _restraint.IsGrabbed)
            {
                if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
                _verticalVelocity += gravity * Time.deltaTime;
                _cc.Move((_restraint.PullVelocity + Vector3.up * _verticalVelocity) * Time.deltaTime);
                var toGrabber = _restraint.PullTarget - transform.position;
                toGrabber.y = 0f;
                if (toGrabber.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(toGrabber);
                return;
            }

            // Caido ou morto nao anda (caido ainda mira, para atirar com a pistola); quem revive fica parado.
            var canMove = (_health == null || _health.IsAlive) && (_revive == null || !_revive.IsReviving)
                          && (_inventory == null || !_inventory.IsUsingStationary);
            var moveDir = canMove ? CameraRelative(_input.Move) : Vector3.zero;
            Move(moveDir);
            if (_health == null || _health.State != LifeState.Dead) Rotate(moveDir);
        }

        private void Move(Vector3 moveDir)
        {
            var speed = moveSpeed * (_input.Sprint ? sprintMultiplier : 1f);

            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += gravity * Time.deltaTime;

            var velocity = moveDir * speed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);
        }

        private void Rotate(Vector3 moveDir)
        {
            var look = Vector3.zero;

            if (_input.AimStick.sqrMagnitude > 0.04f)
            {
                look = ApplyAimAssist(CameraRelative(_input.AimStick));
            }
            else if (_input.UsingMouse && TryGetMouseAim(out var mouseLook))
            {
                look = mouseLook;
            }
            else if (_input.FireHeld && _aimDirection.sqrMagnitude > 0.0001f)
            {
                // Atirando pelo botao sem o analogico de mira: a mira fica travada (da para recuar atirando).
                look = ApplyAimAssist(_aimDirection);
            }
            else if (moveDir.sqrMagnitude > 0.01f)
            {
                look = moveDir;
            }

            if (look.sqrMagnitude < 0.0001f) return;

            look.y = 0f;
            _aimDirection = look.normalized;
            var yaw = Mathf.Atan2(_aimDirection.x, _aimDirection.z) * Mathf.Rad2Deg;
            var packed = (byte)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / (360f / 256f));
            if (IsSpawned && packed != _aimYaw.Value) _aimYaw.Value = packed;

            // O tronco gira na hora (CharacterAnimator); as pernas (raiz) acompanham. Andando: seguem direto.
            // Parado: só giram quando a diferenca fica grande (giro no lugar), até alinhar de novo.
            var target = Quaternion.LookRotation(_aimDirection, Vector3.up);
            var delta = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, yaw));
            var moving = moveDir.sqrMagnitude > 0.01f;
            if (moving)
            {
                _idleTurning = false;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
                return;
            }
            if (delta > idleTurnThreshold) _idleTurning = true;
            if (!_idleTurning) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, idleTurnSpeed * Time.deltaTime);
            if (delta < 3f) _idleTurning = false;
        }

        /// <summary>
        /// Mira assistida (opcao): com o analogico, puxa a mira para o zumbi vivo mais alinhado dentro de um cone
        /// estreito (PlayerData). Mouse fica sem assistencia. Só muda a direcao local; o host continua validando o tiro.
        /// </summary>
        private Vector3 ApplyAimAssist(Vector3 look)
        {
            var settings = Core.GameSettings.Instance;
            var rules = Core.GameRules.Instance != null ? Core.GameRules.Instance.PlayerRules : null;
            if (settings == null || !settings.AimAssist || rules == null || rules.AimAssistAngle <= 0f) return look;
            // Só arma de fogo (corpo a corpo segue o dedo).
            if (_weapons == null) TryGetComponent(out _weapons);
            var equipped = _weapons != null ? _weapons.Equipped : null;
            if (equipped == null || equipped.IsMelee) return look;

            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f) return look;
            look.Normalize();
            var origin = transform.position;
            var maxSqr = rules.AimAssistRange * rules.AimAssistRange;
            var minDot = Mathf.Cos(rules.AimAssistAngle * Mathf.Deg2Rad);
            var best = look;
            var bestScore = float.MinValue;
            var zombies = AI.ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                var zombie = zombies[i];
                if (zombie == null || zombie.IsDead) continue;
                var to = zombie.transform.position - origin;
                to.y = 0f;
                var sqr = to.sqrMagnitude;
                if (sqr > maxSqr || sqr < 0.01f) continue;
                var dir = to / Mathf.Sqrt(sqr);
                var dot = Vector3.Dot(look, dir);
                if (dot < minDot) continue;
                // Mais alinhado vence; perto ganha um bonus (entre alinhamentos parecidos, o mais proximo).
                var score = dot - 0.15f * (Mathf.Sqrt(sqr) / rules.AimAssistRange);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = dir;
                }
            }
            return best;
        }

        /// <summary>Ponto no chao para onde o jogador mira, limitado a <paramref name="maxRange"/> (arremessos).</summary>
        public Vector3 AimPoint(float maxRange)
        {
            if (_input.UsingMouse && TryGetMouseAim(out var look))
            {
                return transform.position + Vector3.ClampMagnitude(look, maxRange);
            }
            return transform.position + AimDirection * maxRange;
        }

        private bool TryGetMouseAim(out Vector3 look)
        {
            look = Vector3.zero;
            var cam = Camera.main;
            if (cam == null) return false;

            _groundPlane = new Plane(Vector3.up, transform.position);
            var ray = cam.ScreenPointToRay(_input.MouseScreenPosition);
            if (!_groundPlane.Raycast(ray, out var dist)) return false;

            look = ray.GetPoint(dist) - transform.position;
            look.y = 0f;
            return look.sqrMagnitude > 0.04f;
        }

        private static Vector3 CameraRelative(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f) return Vector3.zero;

            var cam = Camera.main;
            if (cam == null) return new Vector3(input.x, 0f, input.y);

            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            var dir = forward * input.y + right * input.x;
            return Vector3.ClampMagnitude(dir, 1f);
        }
    }
}
