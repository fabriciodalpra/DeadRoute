using UnityEngine;

namespace DeadRoute.Presentation
{
    /// <summary>
    /// Traçantes de bala com pool fixo de LineRenderers (sem Instantiate em combate).
    /// Um por cena; cada cliente desenha os seus a partir dos eventos de tiro.
    /// </summary>
    public class TracerPool : MonoBehaviour
    {
        [SerializeField] private Material material;
        [Min(4)] [SerializeField] private int poolSize = 48;
        [Min(0.01f)] [SerializeField] private float lifetime = 0.07f;
        [Min(0.005f)] [SerializeField] private float width = 0.06f;

        public static TracerPool Instance { get; private set; }

        /// <summary>Total de traçantes desenhados neste aparelho (teste automatico de sincronizacao).</summary>
        public static int ShownCount { get; private set; }

        private LineRenderer[] _lines;
        private float[] _expiresAt;
        private int _next;

        private void Awake()
        {
            Instance = this;
            _lines = new LineRenderer[poolSize];
            _expiresAt = new float[poolSize];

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
                line.startWidth = width;
                line.endWidth = width * 0.4f;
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
            var line = _lines[_next];
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.enabled = true;
            _expiresAt[_next] = Time.time + lifetime;
            _next = (_next + 1) % _lines.Length;
        }

        private void Update()
        {
            var now = Time.time;
            for (var i = 0; i < _lines.Length; i++)
            {
                if (_lines[i].enabled && now >= _expiresAt[i]) _lines[i].enabled = false;
            }
        }
    }
}
