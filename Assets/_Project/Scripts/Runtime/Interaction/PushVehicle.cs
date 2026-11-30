using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Veiculo/conteiner empurrado (GDD seção 7): a posicao segue o progresso do <see cref="CoopInteractable"/>
    /// (2+ jogadores; mais gente = mais rapido). Cada aparelho move a partir do progresso replicado, entao nao precisa de
    /// NetworkTransform. O obstaculo de NavMesh acompanha.
    /// </summary>
    public class PushVehicle : MonoBehaviour
    {
        [SerializeField] private CoopInteractable source;
        [Tooltip("Deslocamento total quando o progresso chega a 1, em coordenadas do mundo.")]
        [SerializeField] private Vector3 pushOffset = new(9f, 0f, 0f);
        [SerializeField] private Transform movable;

        private Vector3 _start;

        private void Awake()
        {
            if (movable == null) movable = transform;
            _start = movable.position;
        }

        private void OnEnable()
        {
            if (source != null) source.ProgressChanged += Apply;
        }

        private void OnDisable()
        {
            if (source != null) source.ProgressChanged -= Apply;
        }

        private void Apply(float progress)
        {
            movable.position = _start + pushOffset * Mathf.Clamp01(progress);
        }
    }
}
