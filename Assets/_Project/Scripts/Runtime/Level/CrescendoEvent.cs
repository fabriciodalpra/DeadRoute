using System;
using DeadRoute.AI;
using DeadRoute.Interaction;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Level
{
    /// <summary>
    /// Crescendo (GDD seção 11, Fase 1): alguem liga o alarme (interativo) e o grupo precisa aguentar hordas de todos
    /// os lados por <c>durationSeconds</c>. O diretor pausa durante o evento. No fim, a saida abre (IOpenSignal).
    /// </summary>
    public class CrescendoEvent : NetworkBehaviour, IOpenSignal, IAttemptReset
    {
        [SerializeField] private CoopInteractable trigger;
        [SerializeField] private GameObject walkerPrefab;
        [SerializeField] private GameObject runnerPrefab;
        [SerializeField] private GameObject[] specialPrefabs;
        [Min(10)] [SerializeField] private float durationSeconds = 120f;
        [Min(2)] [SerializeField] private float waveInterval = 12f;
        [Min(1)] [SerializeField] private int waveSize = 8;
        [Range(0, 1)] [SerializeField] private float specialChancePerWave = 0.35f;
        [SerializeField] private float spawnMinDistance = 14f;
        [SerializeField] private float spawnMaxDistance = 26f;

        private readonly NetworkVariable<float> _remaining = new(-1f);
        private readonly NetworkVariable<bool> _done = new();

        private float _nextWave;
        private float _endsAt;
        private AudioSource _alarm;

        public static CrescendoEvent Instance { get; private set; }
        /// <summary>Segundos restantes (-1 = parado). Replicado para o HUD.</summary>
        public float Remaining => _remaining.Value;
        public bool IsOpen => _done.Value;
        public event Action<bool> OpenChanged;

        private void Awake()
        {
            Instance = this;
            _alarm = gameObject.AddComponent<AudioSource>();
            _alarm.clip = Audio.ProceduralSfx.Get(Audio.ProceduralSfx.Kind.Screamer);
            _alarm.loop = true;
            _alarm.spatialBlend = 0.6f;
            _alarm.volume = 0.5f;
            _alarm.playOnAwake = false;
        }

        public override void OnNetworkSpawn()
        {
            AttemptResets.Register(this);
            _done.OnValueChanged += OnDone;
            _remaining.OnValueChanged += OnRemaining;
            OpenChanged?.Invoke(_done.Value);
            if (IsServer) trigger.ServerCompleted += OnTrigger;
        }

        public override void OnNetworkDespawn()
        {
            AttemptResets.Unregister(this);
            _done.OnValueChanged -= OnDone;
            _remaining.OnValueChanged -= OnRemaining;
            if (IsServer) trigger.ServerCompleted -= OnTrigger;
        }

        private void OnDone(bool previous, bool current) => OpenChanged?.Invoke(current);

        private void OnRemaining(float previous, float current)
        {
            var running = current > 0f;
            if (running) _alarm.volume = 0.5f * Audio.GameAudio.Volume(Audio.AudioBus.Zombies);
            if (running && !_alarm.isPlaying) _alarm.Play();
            else if (!running && _alarm.isPlaying) _alarm.Stop();
        }

        private void OnTrigger(CoopInteractable source, PlayerHealth[] players, int count)
        {
            if (_done.Value || _remaining.Value > 0f) return;
            _endsAt = Time.time + durationSeconds;
            _remaining.Value = durationSeconds;
            _nextWave = Time.time + 2f;
            if (AIDirector.Instance != null) AIDirector.Instance.Suspended = true;
            Debug.Log("[Dead Route] Crescendo: alarme ligado.");
            AlarmRpc();
        }

        private void Update()
        {
            if (!IsServer || _remaining.Value <= 0f) return;

            var remaining = Mathf.Max(0f, _endsAt - Time.time);
            if (Mathf.Abs(remaining - _remaining.Value) >= 0.5f || remaining <= 0f) _remaining.Value = remaining <= 0f ? -1f : remaining;

            if (remaining <= 0f)
            {
                _done.Value = true;
                if (AIDirector.Instance != null) AIDirector.Instance.Suspended = false;
                Debug.Log("[Dead Route] Crescendo: aguentaram, saida aberta.");
                return;
            }

            if (Time.time < _nextWave) return;
            _nextWave = Time.time + waveInterval;
            SpawnWave();
        }

        private void SpawnWave()
        {
            var center = GroupCenter(out var target);
            var difficulty = Core.GameRules.Instance != null ? Core.GameRules.Instance.Difficulty : null;
            var size = Mathf.RoundToInt(waveSize * (difficulty != null ? difficulty.HordeSizeMultiplier : 1f));
            var runners = size / 4;
            ZombieSpawnService.SpawnAround(walkerPrefab, center, size - runners, spawnMinDistance, spawnMaxDistance, target);
            if (runnerPrefab != null) ZombieSpawnService.SpawnAround(runnerPrefab, center, runners, spawnMinDistance, spawnMaxDistance, target);
            if (specialPrefabs != null && specialPrefabs.Length > 0 && UnityEngine.Random.value < specialChancePerWave)
            {
                var special = specialPrefabs[UnityEngine.Random.Range(0, specialPrefabs.Length)];
                ZombieSpawnService.SpawnAround(special, center, 1, spawnMinDistance, spawnMaxDistance, target);
            }
        }

        private static Vector3 GroupCenter(out PlayerHealth anyAlive)
        {
            var sum = Vector3.zero;
            var count = 0;
            anyAlive = null;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p.State == LifeState.Dead) continue;
                sum += p.transform.position;
                count++;
                anyAlive ??= p;
            }
            return count > 0 ? sum / count : Vector3.zero;
        }

        public void ServerResetForAttempt()
        {
            if (!IsServer) return;
            _remaining.Value = -1f;
            _done.Value = false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AlarmRpc() => HordeTrigger.RaiseHordeIncoming();
    }
}
