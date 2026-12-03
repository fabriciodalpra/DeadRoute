using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeadRoute.UI
{
    /// <summary>Botao de toque escurece/aumenta enquanto pressionado (o jogador ve que o toque pegou).</summary>
    [RequireComponent(typeof(Image))]
    public class TouchButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Color pressedColor = new(1f, 0.85f, 0.4f, 0.75f);
        private Image _image;
        private Color _normal;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _normal = _image.color;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _image.color = pressedColor;
            transform.localScale = Vector3.one * 1.08f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _image.color = _normal;
            transform.localScale = Vector3.one;
        }

        private void OnDisable()
        {
            if (_image != null) _image.color = _normal;
            transform.localScale = Vector3.one;
        }
    }
}
