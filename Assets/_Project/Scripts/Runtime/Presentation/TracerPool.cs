using UnityEngine;

namespace DeadRoute.Presentation
{
    /// <summary>
    /// Traçantes de bala com pool fixo de LineRenderers (sem Instantiate em combate). Cada traçante é um risco curto
    /// que viaja do cano até o ponto de acerto (parece um projetil indo), mais forte na ponta e sumindo na cauda.
    /// Só apresentacao: o acerto ja foi decidido pelo host. Cada cliente desenha os seus a partir dos eventos de tiro.
    /// </summary>
    public class TracerPool : MonoBehaviour
    {
        [SerializeField] private Material material;
        [Min(4)] [SerializeField] private int poolSize = 48;
        [Tooltip("Velocidade visual do projetil (m/s).")]
        [Min(5f)] [SerializeField] private float speed = 90f;
        [Tooltip("Comprimento do risco (m).")]
        [Min(0.1f)] [SerializeField] private float streakLength = 2.5f;
        [Min(0.005f)] [SerializeField] private float width = 0.07f;
        [SerializeField] private Color headColor = new(1f, 0.92f, 0.55f, 1f);
        [SerializeField] private Color tailColor = new(1f, 0.6f, 0.2f, 0f);

        public static TracerPool Instance { get; private set; }

        /// <summary>Total de traçantes desenhados neste aparelho (teste automatico de sincronizacao).</summary>
        public static int ShownCount { get; private set; }

        private LineRenderer[] _lines;
        private Vector3[] _from;
        private Vector3[] _direction;
        private float[] _distance;
        private float[] _startedAt;
        private int _next;

        private void Awake()
        {
            Instance = this;
            _lines = new LineRenderer[poolSize];
            _from = new Vector3[poolSize];
            _direction = new Vector3[poolSize];
            _distance = new float[poolSize];
            _startedAt = new float[poolSize];
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(tailColor, 0f), new GradientColorKey(headColor, 1f) },
                new[] { new GradientAlphaKey(tailColor.a, 0f), new GradientAlphaKey(headColor.a, 1f) });
            for (var i = 0; i < poolSize; i++)
            {
                var go = new GameObject("Tracer_" + i);
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.startWidth = width * 0.35f; // cauda fina
                line.endWidth = width;           // ponta
                line.colorGradient = gradient;
                line.numCapVertices = 2;
                line.enabled = false;
                _lines[i] = line;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Show(Vector3 from, Vector3 to)
        {
            ShownCount++;
            var delta = to - from;
            var distance = delta.magnitude;
            if (distance < 0.05f) return;
            var i = _next;
            _from[i] = from;
            _direction[i] = delta / distance;
            _distance[i] = distance;
            _startedAt[i] = Time.time;
            _lines[i].SetPosition(0, from);
            _lines[i].SetPosition(1, from);
            _lines[i].enabled = true;
            _next = (_next + 1) % _lines.Length;
        }

        private void Update()
        {
            var now = Time.time;
            for (var i = 0; i < _lines.Length; i++)
            {
                var line = _lines[i];
                if (!line.enabled) continue;
                var travelled = (now - _startedAt[i]) * speed;
                var head = Mathf.Min(travelled, _distance[i]);
                var tail = Mathf.Max(0f, travelled - streakLength);
                if (tail >= _distance[i])
                {
                    line.enabled = false; // a cauda chegou no ponto de acerto
                    continue;
                }
                line.SetPosition(0, _from[i] + _direction[i] * tail);
                line.SetPosition(1, _from[i] + _direction[i] * head);
            }
        }
    }
}
