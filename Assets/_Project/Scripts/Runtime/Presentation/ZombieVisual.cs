using DeadRoute.AI;
using UnityEngine;

namespace DeadRoute.Presentation
{
    /// <summary>Greybox: zumbi morto tomba no chao ate voltar ao pool. No M3 vira animacao de morte. Só le estado.</summary>
    [RequireComponent(typeof(ZombieAgent))]
    public class ZombieVisual : MonoBehaviour
    {
        [SerializeField] private Transform visual;

        private ZombieAgent _zombie;
        private Vector3 _standingPosition;
        private Quaternion _standingRotation;

        private void Awake()
        {
            _zombie = GetComponent<ZombieAgent>();
            if (visual == null) visual = transform.Find("Visual");
            if (visual != null)
            {
                _standingPosition = visual.localPosition;
                _standingRotation = visual.localRotation;
            }
        }

        private void OnEnable() => _zombie.DeadChanged += Apply;
        private void OnDisable() => _zombie.DeadChanged -= Apply;

        private void Apply(bool dead)
        {
            if (visual == null) return;
            if (GetComponent<CharacterAnimator>() != null) return; // modelo animado: a animacao de morte cuida
            visual.localRotation = dead ? _standingRotation * Quaternion.Euler(-85f, 0f, 0f) : _standingRotation;
            visual.localPosition = dead ? _standingPosition + new Vector3(0f, 0.25f, 0f) : _standingPosition;
        }
    }
}
