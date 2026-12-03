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
        private const int SprayCount = 14;

        [SerializeField] private Material projectileMaterial;
        [SerializeField] private Material explosionMaterial;
        [Min(0.1f)] [SerializeField] private float arcHeight = 3f;
        [Min(0.05f)] [SerializeField] private float explosionSeconds = 0.35f;
        [Tooltip("Vomito do Inchado (gotas verdes).")]
        [SerializeField] private Material sprayMaterial;
        [Tooltip("Pedra/entulho do Brutamontes (modelo Synty sem colisor; sem ele usa uma esfera escura).")]
        [SerializeField] private GameObject rockPrefab;
        [SerializeField] private Material rockFallbackMaterial;
        [Min(0.1f)] [SerializeField] private float rockSize = 1.1f;
        [Tooltip("Modelos dos arremessaveis (1 = molotov, 2 = granada, 3 = bomba de barulho); 0 = bolinha (cuspe).")]
        [SerializeField] private GameObject[] throwModels;
        [Tooltip("Efeitos de particula tocados na explosao (faiscas, fumaca).")]
        [SerializeField] private GameObject[] explosionEffects;

        private Transform[][] _modelPool;
        private int[] _nextModel;
        private ParticleSystem[][] _effectPool;
        private Transform[][] _effectRoots;
        private int _nextEffect;

        public static ThrowFx Instance { get; private set; }

        private struct Flight
        {
            public Transform Ball;
            public Vector3 From;
            public Vector3 To;
            public float Start;
            public float Duration;
            public bool Active;
            public float Arc;
            public Vector3 Spin;
            public float GrowTo;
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
        private readonly Flight[] _spray = new Flight[SprayCount * 2];
        private int _nextSpray;
        private readonly Flight[] _rocks = new Flight[4];
        private readonly Flight[] _items = new Flight[6];
        private int _nextItem;
        private int _nextRock;

        private void Awake()
        {
            Instance = this;
            for (var i = 0; i < PoolSize; i++)
            {
                _flights[i].Ball = MakeSphere("ThrowBall_" + i, projectileMaterial, 0.25f);
                _flashes[i].Sphere = MakeSphere("Explosion_" + i, explosionMaterial, 1f);
            }
            // Modelos 3D dos arremessaveis (3 de cada) e efeitos da explosao (3 de cada), sem colisor nem sombra.
            var models = throwModels ?? System.Array.Empty<GameObject>();
            _modelPool = new Transform[models.Length][];
            _nextModel = new int[models.Length];
            for (var m = 0; m < models.Length; m++)
            {
                _modelPool[m] = new Transform[3];
                for (var i = 0; i < 3; i++) _modelPool[m][i] = models[m] != null ? Prepare(Instantiate(models[m], transform), 0.45f) : null;
            }
            var effects = explosionEffects ?? System.Array.Empty<GameObject>();
            _effectPool = new ParticleSystem[3][];
            _effectRoots = new Transform[3][];
            for (var i = 0; i < 3; i++)
            {
                _effectPool[i] = new ParticleSystem[effects.Length];
                _effectRoots[i] = new Transform[effects.Length];
                for (var e = 0; e < effects.Length; e++)
                {
                    if (effects[e] == null) continue;
                    var fx = Instantiate(effects[e], transform);
                    var ps = fx.GetComponentInChildren<ParticleSystem>();
                    foreach (var p in fx.GetComponentsInChildren<ParticleSystem>())
                    {
                        var main = p.main;
                        main.loop = false;
                        main.playOnAwake = false;
                        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                    _effectPool[i][e] = ps;
                    _effectRoots[i][e] = fx.transform;
                }
            }
            for (var i = 0; i < _spray.Length; i++) _spray[i].Ball = MakeSphere("Vomit_" + i, sprayMaterial != null ? sprayMaterial : projectileMaterial, 0.3f);
            for (var i = 0; i < _rocks.Length; i++)
            {
                if (rockPrefab != null)
                {
                    var rock = Instantiate(rockPrefab, transform);
                    rock.name = "Rock_" + i;
                    foreach (var c in rock.GetComponentsInChildren<Collider>()) Destroy(c);
                    foreach (var r in rock.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    // Normaliza o tamanho (o modelo pode vir em qualquer escala).
                    var bounds = new Bounds(rock.transform.position, Vector3.zero);
                    foreach (var r in rock.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                    var biggest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                    if (biggest > 0.01f) rock.transform.localScale *= rockSize / biggest;
                    rock.SetActive(false);
                    _rocks[i].Ball = rock.transform;
                }
                else
                {
                    _rocks[i].Ball = MakeSphere("Rock_" + i, rockFallbackMaterial != null ? rockFallbackMaterial : projectileMaterial, 0.9f);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static Transform Prepare(GameObject go, float size)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            var first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
            }
            var biggest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (biggest > 0.01f) go.transform.localScale *= size / biggest;
            go.SetActive(false);
            return go.transform;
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

        /// <param name="model">0 = bolinha (cuspe); 1+ = modelo do arremessavel (girando no ar).</param>
        public void ShowThrow(Vector3 from, Vector3 to, float duration, int model = 0)
        {
            if (model > 0 && _modelPool != null && model < _modelPool.Length && _modelPool[model] != null && _modelPool[model][0] != null)
            {
                var pool = _modelPool[model];
                var t = pool[_nextModel[model]];
                _nextModel[model] = (_nextModel[model] + 1) % pool.Length;
                ref var it = ref _items[_nextItem];
                if (it.Active && it.Ball != null) it.Ball.gameObject.SetActive(false);
                _nextItem = (_nextItem + 1) % _items.Length;
                it.Ball = t;
                it.From = from;
                it.To = to;
                it.Start = Time.time;
                it.Duration = Mathf.Max(0.05f, duration);
                it.Active = true;
                it.Arc = arcHeight;
                it.Spin = new Vector3(Random.Range(360f, 720f), Random.Range(-180f, 180f), 0f);
                t.position = from;
                t.gameObject.SetActive(true);
                return;
            }
            ref var f = ref _flights[_nextFlight];
            _nextFlight = (_nextFlight + 1) % PoolSize;
            f.From = from;
            f.To = to;
            f.Start = Time.time;
            f.Duration = Mathf.Max(0.05f, duration);
            f.Active = true;
            f.Arc = arcHeight;
            f.Ball.gameObject.SetActive(true);
            f.Ball.position = from;
        }

        /// <summary>Pedra/entulho em arco alto girando ate o ponto de queda (Brutamontes).</summary>
        public void ShowRock(Vector3 from, Vector3 to, float duration)
        {
            ref var f = ref _rocks[_nextRock];
            _nextRock = (_nextRock + 1) % _rocks.Length;
            f.From = from;
            f.To = to;
            f.Start = Time.time;
            f.Duration = Mathf.Max(0.05f, duration);
            f.Active = true;
            f.Arc = 2.5f + Vector3.Distance(from, to) * 0.15f;
            f.Spin = Random.onUnitSphere * 540f;
            f.Ball.gameObject.SetActive(true);
            f.Ball.position = from;
        }

        /// <summary>Jato de vomito em cone (gotas verdes que crescem e caem).</summary>
        public void ShowSpray(Vector3 from, Vector3 forward, float range)
        {
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            for (var i = 0; i < SprayCount; i++)
            {
                ref var f = ref _spray[_nextSpray];
                _nextSpray = (_nextSpray + 1) % _spray.Length;
                var dir = Quaternion.Euler(0f, Random.Range(-28f, 28f), 0f) * forward;
                f.From = from;
                f.To = from + dir * (range * Random.Range(0.55f, 1.05f)) + Vector3.down * 1.3f;
                f.Start = Time.time + i * 0.025f;
                f.Duration = Random.Range(0.35f, 0.55f);
                f.Active = true;
                f.Arc = Random.Range(0.2f, 0.6f);
                f.GrowTo = Random.Range(0.35f, 0.7f);
                f.Ball.position = from;
                f.Ball.localScale = Vector3.one * 0.1f;
                f.Ball.gameObject.SetActive(true);
            }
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
            // Faiscas e fumaca do pacote por cima do clarao.
            if (_effectPool != null && _effectPool.Length > 0)
            {
                var set = _effectPool[_nextEffect];
                var roots = _effectRoots[_nextEffect];
                _nextEffect = (_nextEffect + 1) % _effectPool.Length;
                for (var k = 0; k < set.Length; k++)
                {
                    if (set[k] == null) continue;
                    roots[k].position = point;
                    set[k].Clear(true);
                    set[k].Play(true);
                }
            }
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
                        p.y += Mathf.Sin(t * Mathf.PI) * f.Arc;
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
            for (var i = 0; i < _rocks.Length; i++)
            {
                ref var f = ref _rocks[i];
                if (!f.Active) continue;
                var t = (now - f.Start) / f.Duration;
                if (t >= 1f)
                {
                    f.Active = false;
                    f.Ball.gameObject.SetActive(false);
                    continue;
                }
                var p = Vector3.Lerp(f.From, f.To, t);
                p.y += Mathf.Sin(t * Mathf.PI) * f.Arc;
                f.Ball.position = p;
                f.Ball.rotation = Quaternion.Euler(f.Spin * (now - f.Start));
            }
            for (var i = 0; i < _items.Length; i++)
            {
                ref var f = ref _items[i];
                if (!f.Active || f.Ball == null) continue;
                var t = (now - f.Start) / f.Duration;
                if (t >= 1f)
                {
                    f.Active = false;
                    f.Ball.gameObject.SetActive(false);
                    continue;
                }
                var p = Vector3.Lerp(f.From, f.To, t);
                p.y += Mathf.Sin(t * Mathf.PI) * f.Arc;
                f.Ball.position = p;
                f.Ball.rotation = Quaternion.Euler(f.Spin * (now - f.Start));
            }
            for (var i = 0; i < _spray.Length; i++)
            {
                ref var f = ref _spray[i];
                if (!f.Active) continue;
                var t = (now - f.Start) / f.Duration;
                if (t < 0f) continue;
                if (t >= 1f)
                {
                    f.Active = false;
                    f.Ball.gameObject.SetActive(false);
                    continue;
                }
                var p = Vector3.Lerp(f.From, f.To, t);
                p.y += Mathf.Sin(t * Mathf.PI) * f.Arc;
                f.Ball.position = p;
                f.Ball.localScale = Vector3.one * Mathf.Lerp(0.1f, f.GrowTo, t);
            }
        }
    }
}
