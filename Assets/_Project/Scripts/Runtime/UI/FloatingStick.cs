using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;

namespace DeadRoute.UI
{
    /// <summary>
    /// Analogico flutuante: a area de toque é uma metade da tela; onde o dedo encosta vira o centro do analogico.
    /// Emula o analogico do controle (mesmo caminho dos joysticks fixos), entao o jogo nao muda. Botoes por cima
    /// da area continuam recebendo o toque (vem depois na hierarquia).
    /// </summary>
    public class FloatingStick : OnScreenControl, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [InputControl(layout = "Vector2")]
        [SerializeField] private string stickPath = "<Gamepad>/leftStick";
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform knob;
        [Tooltip("Distancia (pixels de referencia) para o analogico chegar ao maximo.")]
        [SerializeField] private float movementRange = 110f;
        [Tooltip("Analogico de mira: informa quanto tempo o dedo está pousado (segurar = atirar).")]
        [SerializeField] private bool reportsAimHold;

        private static float _aimHoldStartedAt = -1f;

        /// <summary>Segundos com o dedo pousado no analogico de mira (0 se solto).</summary>
        public static float AimHoldSeconds => _aimHoldStartedAt < 0f ? 0f : Time.unscaledTime - _aimHoldStartedAt;

        protected override string controlPathInternal
        {
            get => stickPath;
            set => stickPath = value;
        }

        private RectTransform _area;
        private Vector2 _restPosition;
        private int _pointer = int.MinValue;

        private void Awake()
        {
            _area = (RectTransform)transform;
            if (background != null) _restPosition = background.anchoredPosition;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointer != int.MinValue || background == null) return;
            _pointer = eventData.pointerId;
            if (reportsAimHold)
            {
                _aimHoldStartedAt = Time.unscaledTime;
#if DEVELOPMENT_BUILD
                Debug.Log("[Dead Route][Input] Mira: dedo pousou");
#endif
            }
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, eventData.position, eventData.pressEventCamera, out var local))
            {
                background.localPosition = local;
            }
            knob.anchoredPosition = Vector2.zero;
            SendValueToControl(Vector2.zero);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointer) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out var local)) return;
            var delta = Vector2.ClampMagnitude(local, movementRange);
            knob.anchoredPosition = delta;
            SendValueToControl(delta / movementRange);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointer) return;
            Release();
        }

        protected override void OnDisable()
        {
            Release();
            base.OnDisable();
        }

        private void Release()
        {
            if (reportsAimHold && _aimHoldStartedAt >= 0f)
            {
                _aimHoldStartedAt = -1f;
#if DEVELOPMENT_BUILD
                Debug.Log("[Dead Route][Input] Mira: dedo soltou");
#endif
            }
            _pointer = int.MinValue;
            if (background != null) background.anchoredPosition = _restPosition;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            SendValueToControl(Vector2.zero);
        }
    }
}
