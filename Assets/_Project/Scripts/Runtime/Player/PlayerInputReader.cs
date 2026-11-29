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

        public Vector2 Move { get; private set; }
        public Vector2 AimStick { get; private set; }
        public bool Sprint { get; private set; }

        /// <summary>True quando o mouse se moveu por ultimo (teste no editor).</summary>
        public bool UsingMouse { get; private set; }
        public Vector2 MouseScreenPosition { get; private set; }

        private Vector2 _lastMouse;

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
        }

        private void OnEnable()
        {
            _move?.Enable();
            _aim?.Enable();
            _sprint?.Enable();
        }

        private void OnDisable()
        {
            _move?.Disable();
            _aim?.Disable();
            _sprint?.Disable();
            Move = Vector2.zero;
            AimStick = Vector2.zero;
            Sprint = false;
        }

        private void OnDestroy()
        {
            _move?.Dispose();
            _aim?.Dispose();
            _sprint?.Dispose();
        }

        private void Update()
        {
            Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            AimStick = Vector2.ClampMagnitude(_aim.ReadValue<Vector2>(), 1f);
            Sprint = _sprint.IsPressed();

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
