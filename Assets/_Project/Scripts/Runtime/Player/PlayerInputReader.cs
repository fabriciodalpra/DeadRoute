using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadRoute.Player
{
    /// <summary>
    /// Le o input twin-stick: joysticks na tela (OnScreenStick emula o gamepad), controle Bluetooth,
    /// ou teclado+mouse para testar no editor.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        private InputAction _move;
        private InputAction _aim;
        private InputAction _sprint;
        private InputAction _fire;
        private InputAction _reload;
        private InputAction _switchWeapon;
        private InputAction _interact;
        private InputAction _shove;
        private InputAction _usePills;
        private InputAction _useBandage;
        private InputAction _give;
        private InputAction _throw;

        [Tooltip("No toque/gamepad, inclinar o joystick direito alem deste valor ja atira (GDD: mira e atira enquanto arrasta).")]
        [Range(0.2f, 1f)] [SerializeField] private float aimFireThreshold = 0.6f;
        private bool _wasFiring;
        [Tooltip("Celular: dedo pousado no analogico de mira por este tempo atira mesmo sem arrastar (mira assistida).")]
        [Min(0.1f)] [SerializeField] private float holdToFireSeconds = 0.25f; // encostar e segurar já atira (2 s e 0,7 s demoravam demais)

        public Vector2 Move { get; private set; }
        public Vector2 AimStick { get; private set; }
        public bool Sprint { get; private set; }
        public bool FireHeld { get; private set; }
        private PlayerHealth _health;
        public bool ReloadPressed { get; private set; }
        public bool SwitchWeaponPressed { get; private set; }
        /// <summary>Interagir/reviver segurado (E, botao Sul do gamepad, botao "Usar" no toque).</summary>
        public bool InteractHeld { get; private set; }
        public bool ShovePressed { get; private set; }
        public bool UsePillsPressed { get; private set; }
        public bool UseBandagePressed { get; private set; }
        /// <summary>Dar pilula / aplicar atadura no aliado mais perto (G, direcional direita, "Dar").</summary>
        public bool GivePressed { get; private set; }
        public bool ThrowPressed { get; private set; }

        /// <summary>True quando o mouse se moveu por ultimo (teste no editor).</summary>
        public bool UsingMouse { get; private set; }
        public Vector2 MouseScreenPosition { get; private set; }

        private Vector2 _lastMouse;

        /// <summary>Entrada injetada por bot de teste (editor/dev build). Quando ligado, ignora os dispositivos.</summary>
        public struct BotFrame
        {
            public Vector2 Move;
            public Vector2 Aim;
            public bool Fire;
            public bool Reload;
            public bool Interact;
            public bool Shove;
            public bool UsePills;
            public bool UseBandage;
            public bool Give;
            public bool Throw;
        }

        public bool BotControlled { get; set; }
        public BotFrame Bot;

        private void Awake()
        {
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddBinding("<Gamepad>/leftStick");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            _aim = new InputAction("Aim", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");

            _sprint = new InputAction("Sprint", InputActionType.Button);
            _sprint.AddBinding("<Keyboard>/leftShift");
            _sprint.AddBinding("<Gamepad>/leftStickPress");

            _fire = new InputAction("Fire", InputActionType.Button);
            _fire.AddBinding("<Mouse>/leftButton");
            _fire.AddBinding("<Gamepad>/rightTrigger");

            // Botoes de toque (OnScreenButton) usam os mesmos caminhos do gamepad.
            _reload = new InputAction("Reload", InputActionType.Button);
            _reload.AddBinding("<Keyboard>/r");
            _reload.AddBinding("<Gamepad>/buttonWest");

            _switchWeapon = new InputAction("SwitchWeapon", InputActionType.Button);
            _switchWeapon.AddBinding("<Keyboard>/q");
            _switchWeapon.AddBinding("<Gamepad>/buttonNorth");

            _interact = new InputAction("Interact", InputActionType.Button);
            _interact.AddBinding("<Keyboard>/e");
            _interact.AddBinding("<Gamepad>/buttonSouth");

            _shove = new InputAction("Shove", InputActionType.Button);
            _shove.AddBinding("<Keyboard>/f");
            _shove.AddBinding("<Mouse>/rightButton");
            _shove.AddBinding("<Gamepad>/rightShoulder");

            _usePills = new InputAction("UsePills", InputActionType.Button);
            _usePills.AddBinding("<Keyboard>/1");
            _usePills.AddBinding("<Gamepad>/dpad/up");

            _useBandage = new InputAction("UseBandage", InputActionType.Button);
            _useBandage.AddBinding("<Keyboard>/2");
            _useBandage.AddBinding("<Gamepad>/dpad/down");

            _give = new InputAction("Give", InputActionType.Button);
            _give.AddBinding("<Keyboard>/g");
            _give.AddBinding("<Gamepad>/dpad/right");

            _throw = new InputAction("Throw", InputActionType.Button);
            _throw.AddBinding("<Keyboard>/t");
            _throw.AddBinding("<Gamepad>/leftShoulder");
        }

        private void OnEnable()
        {
            _move?.Enable();
            _aim?.Enable();
            _sprint?.Enable();
            _fire?.Enable();
            _reload?.Enable();
            _switchWeapon?.Enable();
            _interact?.Enable();
            _shove?.Enable();
            _usePills?.Enable();
            _useBandage?.Enable();
            _give?.Enable();
            _throw?.Enable();
        }

        private void OnDisable()
        {
            _move?.Disable();
            _aim?.Disable();
            _sprint?.Disable();
            _fire?.Disable();
            _reload?.Disable();
            _switchWeapon?.Disable();
            _interact?.Disable();
            _shove?.Disable();
            _usePills?.Disable();
            _useBandage?.Disable();
            _give?.Disable();
            _throw?.Disable();
            ClearValues();
        }

        /// <summary>Tudo solto (desligado, ou preso no armario de resgate).</summary>
        private void ClearValues()
        {
            UsePillsPressed = UseBandagePressed = GivePressed = ThrowPressed = false;
            InteractHeld = false;
            ShovePressed = false;
            Move = Vector2.zero;
            AimStick = Vector2.zero;
            Sprint = false;
            FireHeld = false;
            ReloadPressed = false;
            SwitchWeaponPressed = false;
        }

        private void ApplyBot()
        {
            Move = Vector2.ClampMagnitude(Bot.Move, 1f);
            AimStick = Vector2.ClampMagnitude(Bot.Aim, 1f);
            Sprint = false;
            FireHeld = Bot.Fire;
            ReloadPressed = Bot.Reload;
            SwitchWeaponPressed = false;
            InteractHeld = Bot.Interact;
            ShovePressed = Bot.Shove;
            UsePillsPressed = Bot.UsePills;
            UseBandagePressed = Bot.UseBandage;
            GivePressed = Bot.Give;
            ThrowPressed = Bot.Throw;
            UsingMouse = false;
            // Botoes de "apertou" valem um frame.
            Bot.Reload = Bot.Shove = Bot.UsePills = Bot.UseBandage = Bot.Give = Bot.Throw = false;
        }

        private void OnDestroy()
        {
            _move?.Dispose();
            _aim?.Dispose();
            _sprint?.Dispose();
            _fire?.Dispose();
            _reload?.Dispose();
            _switchWeapon?.Dispose();
            _interact?.Dispose();
            _shove?.Dispose();
            _usePills?.Dispose();
            _useBandage?.Dispose();
            _give?.Dispose();
            _throw?.Dispose();
        }

        private void Update()
        {
            // Preso no armario de resgate: sem controle ate um aliado abrir (o personagem bate na porta).
            if (_health == null) TryGetComponent(out _health);
            if (_health != null && Interaction.RescueCloset.IsTrapped(_health))
            {
                ClearValues();
                return;
            }

            if (BotControlled)
            {
                ApplyBot();
                return;
            }

            Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            AimStick = Vector2.ClampMagnitude(_aim.ReadValue<Vector2>(), 1f);
            Sprint = _sprint.IsPressed();
            // ReadValue (e nao IsPressed): no editor, perder o foco no meio do clique deixa a acao "presa" em pressionada.
            UI.FloatingStick.HoldToFireSeconds = holdToFireSeconds;
            FireHeld = _fire.ReadValue<float>() > 0.5f || AimStick.sqrMagnitude >= aimFireThreshold * aimFireThreshold
                       || UI.FloatingStick.AimHoldSeconds >= holdToFireSeconds;
            ReloadPressed = _reload.WasPressedThisFrame();
            SwitchWeaponPressed = _switchWeapon.WasPressedThisFrame();
            InteractHeld = _interact.ReadValue<float>() > 0.5f;
            ShovePressed = _shove.WasPressedThisFrame();
            UsePillsPressed = _usePills.WasPressedThisFrame();
            UseBandagePressed = _useBandage.WasPressedThisFrame();
            GivePressed = _give.WasPressedThisFrame();
            ThrowPressed = _throw.WasPressedThisFrame();
#if DEVELOPMENT_BUILD
            // Diagnostico no aparelho (logcat): qual botao chegou ao jogo.
            if (FireHeld && !_wasFiring) Debug.Log("[Dead Route][Input] Atirar (" + (_fire.ReadValue<float>() > 0.5f ? "botao" : "analogico") + ")");
            _wasFiring = FireHeld;
            if (ReloadPressed) Debug.Log("[Dead Route][Input] Recarregar");
            if (SwitchWeaponPressed) Debug.Log("[Dead Route][Input] Trocar arma");
            if (_interact.WasPressedThisFrame()) Debug.Log("[Dead Route][Input] Usar");
            if (ShovePressed) Debug.Log("[Dead Route][Input] Empurrar");
            if (UsePillsPressed) Debug.Log("[Dead Route][Input] Pilula");
            if (UseBandagePressed) Debug.Log("[Dead Route][Input] Atadura");
            if (GivePressed) Debug.Log("[Dead Route][Input] Dar");
            if (ThrowPressed) Debug.Log("[Dead Route][Input] Jogar");
#endif

            if (AimStick.sqrMagnitude > 0.04f)
            {
                UsingMouse = false;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                var pos = mouse.position.ReadValue();
                if ((pos - _lastMouse).sqrMagnitude > 4f)
                {
                    UsingMouse = true;
                }
                _lastMouse = pos;
                MouseScreenPosition = pos;
            }
        }
    }
}
