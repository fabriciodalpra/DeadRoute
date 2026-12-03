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

        /// <summary>Tempo segurando para atirar sem mexer (o leitor de input define; a bolinha mostra a contagem).</summary>
        public static float HoldToFireSeconds { get; set; } = 0.25f;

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
        private UnityEngine.UI.Image _knobImage;
        private Color _knobColor = Color.white;

        private void Awake()
        {
            _area = (RectTransform)transform;
            if (background != null) _restPosition = background.anchoredPosition;
            if (knob != null && knob.TryGetComponent(out _knobImage)) _knobColor = _knobImage.color;
        }

        // Analogico de mira: a bolinha cresce e fica vermelha enquanto conta os segundos; pulsa forte quando atira.
        private void Update()
        {
            if (!reportsAimHold || _knobImage == null) return;
            var held = AimHoldSeconds;
            if (held <= 0f)
            {
                if (knob.localScale != Vector3.one) { knob.localScale = Vector3.one; _knobImage.color = _knobColor; }
                return;
            }
            var t = Mathf.Clamp01(held / Mathf.Max(0.1f, HoldToFireSeconds));
            var firing = t >= 1f;
            var pulse = firing ? 0.12f * Mathf.Sin(Time.unscaledTime * 25f) : 0f;
            knob.localScale = Vector3.one * (1f + 0.25f * t + pulse);
            var red = new Color(1f, 0.22f, 0.18f, Mathf.Max(_knobColor.a, 0.95f));
            _knobImage.color = Color.Lerp(_knobColor, red, firing ? 1f : t * 0.8f);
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
