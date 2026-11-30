using DeadRoute.Player;
using UnityEngine;

namespace DeadRoute.Presentation
{
    /// <summary>
    /// Mostra o estado de vida no filho Visual (greybox): caido = deitado, morto = escondido.
    /// No M3 vira troca de animacao do personagem Synty. Só le estado.
    /// </summary>
    [RequireComponent(typeof(PlayerHealth))]
    public class PlayerLifeVisual : MonoBehaviour
    {
        [SerializeField] private Transform visual;

        private PlayerHealth _health;
        private Vector3 _standingPosition;
        private Quaternion _standingRotation;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            if (visual == null) visual = transform.Find("Visual");
            if (visual != null)
            {
                _standingPosition = visual.localPosition;
                _standingRotation = visual.localRotation;
            }
        }

        private void OnEnable() => _health.StateChanged += OnStateChanged;
        private void OnDisable() => _health.StateChanged -= OnStateChanged;

        private void OnStateChanged(LifeState previous, LifeState current)
        {
            if (visual == null) return;

            visual.gameObject.SetActive(current != LifeState.Dead);
            if (GetComponent<CharacterAnimator>() != null) return; // modelo animado: caido/levantar pela animacao
            if (current == LifeState.Downed)
            {
                visual.localRotation = _standingRotation * Quaternion.Euler(80f, 0f, 0f);
                visual.localPosition = _standingPosition + new Vector3(0f, 0.3f, -0.6f);
            }
            else
            {
                visual.localRotation = _standingRotation;
                visual.localPosition = _standingPosition;
            }
        }
    }
}
