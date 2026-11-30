using UnityEngine;
using UnityEngine.AI;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Barreira (portao, grade) que abre quando a fonte (<see cref="IOpenSignal"/>) abre: a porta sobe, os colisores e
    /// o obstaculo de NavMesh somem. Roda em todos os aparelhos a partir do estado replicado da fonte.
    /// </summary>
    public class OpenableBarrier : MonoBehaviour
    {
        [Tooltip("Componente que implementa IOpenSignal (CoopInteractable, LeverPair).")]
        [SerializeField] private MonoBehaviour signalSource;
        [SerializeField] private Transform door;
        [SerializeField] private Vector3 openOffset = new(0f, 3.2f, 0f);
        [Min(0.05f)] [SerializeField] private float openSeconds = 1.2f;
        [SerializeField] private Collider[] blockingColliders;
        [SerializeField] private NavMeshObstacle navObstacle;

        private IOpenSignal _signal;
        private Vector3 _closedLocal;
        private float _t;
        private bool _open;

        private void Awake()
        {
            _signal = signalSource as IOpenSignal;
            if (door != null) _closedLocal = door.localPosition;
        }

        private void OnEnable()
        {
            if (_signal != null) _signal.OpenChanged += OnOpenChanged;
        }

        private void OnDisable()
        {
            if (_signal != null) _signal.OpenChanged -= OnOpenChanged;
        }

        private void Start()
        {
            if (_signal != null) Apply(_signal.IsOpen, instant: true);
        }

        private void OnOpenChanged(bool open) => Apply(open, instant: false);

        private void Apply(bool open, bool instant)
        {
            _open = open;
            if (instant) _t = open ? 1f : 0f;
            for (var i = 0; i < blockingColliders.Length; i++)
            {
                if (blockingColliders[i] != null) blockingColliders[i].enabled = !open;
            }
            if (navObstacle != null) navObstacle.enabled = !open;
            UpdateDoor();
        }

        private void Update()
        {
            var target = _open ? 1f : 0f;
            if (Mathf.Approximately(_t, target)) return;
            _t = Mathf.MoveTowards(_t, target, Time.deltaTime / openSeconds);
            UpdateDoor();
        }

        private void UpdateDoor()
        {
            if (door != null) door.localPosition = _closedLocal + openOffset * Mathf.SmoothStep(0f, 1f, _t);
        }
    }
}
