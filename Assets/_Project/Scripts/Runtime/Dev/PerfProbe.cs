using DeadRoute.AI;
using DeadRoute.Net;
using DeadRoute.Player;
using Unity.Profiling;
using UnityEngine;

namespace DeadRoute.Dev
{
    /// <summary>
    /// Medidor de desempenho (editor e build de desenvolvimento): media de tempo de frame, alocacao de GC por frame,
    /// batches, draw calls e zumbis vivos, logada a cada <c>interval</c> segundos. Liga com -dr-perf ou por codigo.
    /// <see cref="StressSpawn"/> solta N zumbis ja perseguindo (teste de 50-70 zumbis do orcamento mobile).
    /// </summary>
    public class PerfProbe : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private float interval = 5f;

        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _gcAlloc;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _drawCalls;

        private float _windowStart;
        private int _frames;
        private double _mainSum;
        private double _mainMax;
        private long _gcSum;
        private long _gcFramesWithAlloc;
        private long _batchSum;
        private long _drawSum;

        public static PerfProbe Instance { get; private set; }

        // -dr-stress N: o host mantem N zumbis vivos perseguindo (teste de carga sem editor).
        private int _stressTarget;
        private float _nextStress;
        private GameObject _stressPrefab;
        private Transform[] _stressPoints;

        private void Awake()
        {
            Instance = this;
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "-dr-perf") enabled = true;
                if (args[i] == "-dr-stress" && i + 1 < args.Length && int.TryParse(args[i + 1], out var n))
                {
                    _stressTarget = n;
                    enabled = true;
                }
            }
        }

        private void MaintainStress()
        {
            if (_stressTarget <= 0 || Time.time < _nextStress) return;
            _nextStress = Time.time + 2f;
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || PlayerHealth.All.Count < 2) return; // espera clientes

            if (_stressPrefab == null)
            {
                var horde = FindFirstObjectByType<HordeTrigger>();
                if (horde == null) return;
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                _stressPrefab = (GameObject)typeof(HordeTrigger).GetField("zombiePrefab", flags).GetValue(horde);
                _stressPoints = (Transform[])typeof(HordeTrigger).GetField("spawnPoints", flags).GetValue(horde);
            }

            var alive = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++) if (!zombies[i].IsDead) alive++;
            var missing = Mathf.Min(10, _stressTarget - alive);
            if (missing > 0) StressSpawn(_stressPrefab, _stressPoints, missing);

            // Mantem os jogadores vivos para a carga continuar (teste de desempenho, nao de jogo).
            for (var i = 0; i < PlayerHealth.All.Count; i++)
            {
                var p = PlayerHealth.All[i];
                if (p.State == LifeState.Downed) p.Revive();
                else if (p.State == LifeState.Dead) p.Respawn(100f);
                if (p.Health < 50f) p.ResetHealth();
            }
        }

        private void OnEnable()
        {
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            _gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            ResetWindow();
        }

        private void OnDisable()
        {
            _mainThread.Dispose();
            _gcAlloc.Dispose();
            _batches.Dispose();
            _drawCalls.Dispose();
        }

        private void ResetWindow()
        {
            _windowStart = Time.realtimeSinceStartup;
            _frames = 0;
            _mainSum = _mainMax = 0;
            _gcSum = _gcFramesWithAlloc = _batchSum = _drawSum = 0;
        }

        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private double _gpuSum;
        private int _gpuFrames;

        private void Update()
        {
            MaintainStress();
            _frames++;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) > 0 && _timings[0].gpuFrameTime > 0)
            {
                _gpuSum += _timings[0].gpuFrameTime;
                _gpuFrames++;
            }
            var mainMs = _mainThread.Valid ? _mainThread.LastValue * 1e-6 : Time.unscaledDeltaTime * 1000.0;
            _mainSum += mainMs;
            if (mainMs > _mainMax) _mainMax = mainMs;
            if (_gcAlloc.Valid && _gcAlloc.LastValue > 0)
            {
                _gcSum += _gcAlloc.LastValue;
                _gcFramesWithAlloc++;
            }
            if (_batches.Valid) _batchSum += _batches.LastValue;
            if (_drawCalls.Valid) _drawSum += _drawCalls.LastValue;

            var elapsed = Time.realtimeSinceStartup - _windowStart;
            if (elapsed < interval || _frames == 0) return;

            var alive = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++) if (!zombies[i].IsDead) alive++;

            Debug.Log($"[Dead Route][Perf] fps={_frames / elapsed:0.0} main={_mainSum / _frames:0.00}ms (max {_mainMax:0.0}) " +
                      $"gc={_gcSum / (float)_frames:0}B/frame ({_gcFramesWithAlloc}/{_frames} frames alocaram) " +
                      $"batches={_batchSum / (float)_frames:0} drawcalls={_drawSum / (float)_frames:0} zumbis={alive} jogadores={PlayerHealth.All.Count} " +
                      $"gpu={(_gpuFrames > 0 ? (_gpuSum / _gpuFrames).ToString("0.0") + "ms" : "?")}");
            _gpuSum = 0;
            _gpuFrames = 0;
            ResetWindow();
        }

        /// <summary>Host: solta <paramref name="count"/> zumbis alertados espalhados pelos pontos dados.</summary>
        public static int StressSpawn(GameObject zombiePrefab, Transform[] points, int count)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || zombiePrefab == null || points == null || points.Length == 0) return 0;
            var players = PlayerHealth.All;
            for (var i = 0; i < count; i++)
            {
                var point = points[i % points.Length];
                var offset = new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
                var spawned = pool.Spawn(zombiePrefab, point.position + offset, point.rotation);
                if (spawned.TryGetComponent<ZombieAgent>(out var zombie) && players.Count > 0)
                {
                    zombie.Alert(players[i % players.Count]);
                }
            }
            return count;
        }
#endif
    }
}
