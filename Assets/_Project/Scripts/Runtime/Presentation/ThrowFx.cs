using UnityEngine;

namespace DeadRoute.Presentation
{
    /// <summary>
    /// Visual local dos arremessos: bolinha em arco ate o ponto de queda e clarao de explosao. Pools fixos,
    /// cada aparelho desenha a partir do evento de arremesso. Só visual.
    /// </summary>
    public class ThrowFx : MonoBehaviour
    {
        private const int PoolSize = 8;

        [SerializeField] private Material projectileMaterial;
        [SerializeField] private Material explosionMaterial;
        [Min(0.1f)] [SerializeField] private float arcHeight = 3f;
        [Min(0.05f)] [SerializeField] private float explosionSeconds = 0.35f;

        public static ThrowFx Instance { get; private set; }

        private struct Flight
        {
            public Transform Ball;
            public Vector3 From;
            public Vector3 To;
            public float Start;
            public float Duration;
            public bool Active;
        }

        private struct Flash
        {
            public Transform Sphere;
            public float Start;
            public float Radius;
            public bool Active;
        }

        private readonly Flight[] _flights = new Flight[PoolSize];
        private readonly Flash[] _flashes = new Flash[PoolSize];
        private int _nextFlight;
        private int _nextFlash;

        private void Awake()
        {
            Instance = this;
            for (var i = 0; i < PoolSize; i++)
            {
                _flights[i].Ball = MakeSphere("ThrowBall_" + i, projectileMaterial, 0.25f);
                _flashes[i].Sphere = MakeSphere("Explosion_" + i, explosionMaterial, 1f);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private Transform MakeSphere(string name, Material material, float scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        public void ShowThrow(Vector3 from, Vector3 to, float duration)
        {
            ref var f = ref _flights[_nextFlight];
            _nextFlight = (_nextFlight + 1) % PoolSize;
            f.From = from;
            f.To = to;
            f.Start = Time.time;
            f.Duration = Mathf.Max(0.05f, duration);
            f.Active = true;
            f.Ball.gameObject.SetActive(true);
            f.Ball.position = from;
        }

        public void ShowExplosion(Vector3 point, float radius)
        {
            Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Explosion, point);
            Audio.GameAudio.Duck();
            ref var e = ref _flashes[_nextFlash];
            _nextFlash = (_nextFlash + 1) % PoolSize;
            e.Start = Time.time;
            e.Radius = radius;
            e.Active = true;
            e.Sphere.position = point + Vector3.up * 0.5f;
            e.Sphere.localScale = Vector3.one * 0.1f;
            e.Sphere.gameObject.SetActive(true);
        }

        private void Update()
        {
            var now = Time.time;
            for (var i = 0; i < PoolSize; i++)
            {
                ref var f = ref _flights[i];
                if (f.Active)
                {
                    var t = (now - f.Start) / f.Duration;
                    if (t >= 1f)
                    {
                        f.Active = false;
                        f.Ball.gameObject.SetActive(false);
                    }
                    else
                    {
                        var p = Vector3.Lerp(f.From, f.To, t);
                        p.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
                        f.Ball.position = p;
                    }
                }

                ref var e = ref _flashes[i];
                if (e.Active)
                {
                    var t = (now - e.Start) / explosionSeconds;
                    if (t >= 1f)
                    {
                        e.Active = false;
                        e.Sphere.gameObject.SetActive(false);
                    }
                    else
                    {
                        e.Sphere.localScale = Vector3.one * Mathf.Lerp(0.2f, e.Radius * 2f, t);
                    }
                }
            }
        }
    }
}
