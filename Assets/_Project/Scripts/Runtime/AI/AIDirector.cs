using System.Collections.Generic;
using DeadRoute.Core;
using DeadRoute.Data;
using DeadRoute.Interaction;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Diretor de IA (GDD seção 10), só no host. Mede a intensidade de cada jogador (dano, queda, zumbis colados) e
    /// alterna construcao de tensao (zumbis aos poucos e especiais) → pico (horda) → calmaria de 30-45 s.
    /// Tudo nasce fora da tela e atras do grupo. Tambem preenche os pontos de loot conforme a vida do grupo.
    /// Numeros em <see cref="DirectorData"/>; a dificuldade multiplica horda e frequencia de especiais.
    /// </summary>
    public class AIDirector : NetworkBehaviour, Level.IAttemptReset
    {
        public enum Phase : byte { Waiting, BuildUp, Peak, Relax }

        private const float TickInterval = 0.25f;
        private const float NearZombieRadius = 5f;
        private const float FlowSampleInterval = 2f;
        private const int FlowSamples = 5;
        private const float StartDistance = 12f;

        [SerializeField] private GameObject walkerPrefab;
        [SerializeField] private GameObject runnerPrefab;
        [SerializeField] private GameObject[] specialPrefabs;

        private class Stress
        {
            public float Intensity;
            public float LastTotal = -1f;
            public float LastStressAt;
            public bool WasDowned;
        }

        private readonly Dictionary<PlayerHealth, Stress> _stress = new();
        private readonly Vector3[] _flow = new Vector3[FlowSamples];
        private int _flowIndex;
        private int _flowCount;
        private float _nextFlowSample;

        private Phase _phase = Phase.Waiting;
        private float _phaseStartedAt;
        private float _phaseLength;
        private float _nextTick;
        private float _nextTrickle;
        private float _nextSpecial;
        private float _nextLootCheck;
        private Vector3 _startPoint;

        public static AIDirector Instance { get; private set; }
        /// <summary>Host: eventos roteirizados (crescendo) pausam os spawns do diretor.</summary>
        public bool Suspended { get; set; }
        public Phase CurrentPhase => _phase;
        public float MaxIntensity { get; private set; }
        /// <summary>Direcao em que o grupo avanca (para spawns atras dele).</summary>
        public Vector3 GroupForward { get; private set; }

        private DirectorData Data => GameRules.Instance != null && GameRules.Instance.Registry != null ? GameRules.Instance.Registry.Director : null;

        private void Awake() => Instance = this;

        public override void OnNetworkSpawn() => Level.AttemptResets.Register(this);
        public override void OnNetworkDespawn() => Level.AttemptResets.Unregister(this);

        public void ServerResetForAttempt()
        {
            _phase = Phase.Waiting;
            Suspended = false;
            _startPoint = Vector3.zero;
            _stress.Clear();
            _flowCount = 0;
            MaxIntensity = 0f;
            for (var i = 0; i < LootSpot.All.Count; i++) LootSpot.All[i].Filled = false;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || Data == null || PlayerHealth.All.Count == 0) return;
            if (Time.time < _nextTick) return;
            var dt = TickInterval + (Time.time - _nextTick);
            _nextTick = Time.time + TickInterval;

            UpdateIntensity(dt);
            UpdateFlow();
            UpdateLoot();

            if (Suspended) return;
            if (GameModes.SpecialsShowcase)
            {
                Showcase();
                return;
            }

            switch (_phase)
            {
                case Phase.Waiting: WaitForGroupToLeave(); break;
                case Phase.BuildUp: BuildUp(); break;
                case Phase.Peak: Peak(); break;
                case Phase.Relax: Relax(); break;
            }
        }

        // ---------- Intensidade ----------

        private void UpdateIntensity(float dt)
        {
            var data = Data;
            MaxIntensity = 0f;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (!_stress.TryGetValue(p, out var s))
                {
                    s = new Stress();
                    _stress[p] = s;
                }

                var stressed = false;
                var total = p.Total;
                if (s.LastTotal >= 0f && total < s.LastTotal)
                {
                    s.Intensity += (s.LastTotal - total) * data.IntensityPerDamage;
                    stressed = true;
                }
                s.LastTotal = total;

                var downed = p.State == LifeState.Downed;
                if (downed && !s.WasDowned)
                {
                    s.Intensity += data.IntensityWhenDowned;
                    stressed = true;
                }
                s.WasDowned = downed;

                var near = CountZombiesNear(p.transform.position);
                if (near > 0)
                {
                    s.Intensity += near * data.IntensityPerNearZombie * dt;
                    stressed = true;
                }

                if (stressed) s.LastStressAt = Time.time;
                else if (Time.time - s.LastStressAt > data.IntensityDecayDelay) s.Intensity -= data.IntensityDecayPerSecond * dt;

                s.Intensity = Mathf.Clamp(s.Intensity, 0f, 100f);
                if (p.State != LifeState.Dead) MaxIntensity = Mathf.Max(MaxIntensity, s.Intensity);
            }
        }

        private static int CountZombiesNear(Vector3 position)
        {
            var count = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                if (!zombies[i].IsDead && (zombies[i].transform.position - position).sqrMagnitude < NearZombieRadius * NearZombieRadius) count++;
            }
            return count;
        }

        // ---------- Fluxo do grupo ----------

        private void UpdateFlow()
        {
            if (Time.time < _nextFlowSample) return;
            _nextFlowSample = Time.time + FlowSampleInterval;
            var center = GroupCenter(out _);
            _flow[_flowIndex] = center;
            _flowIndex = (_flowIndex + 1) % FlowSamples;
            _flowCount = Mathf.Min(_flowCount + 1, FlowSamples);
            if (_flowCount < 2) return;
            var oldest = _flow[_flowCount < FlowSamples ? 0 : _flowIndex];
            var forward = center - oldest;
            forward.y = 0f;
            if (forward.sqrMagnitude > 4f) GroupForward = forward.normalized; // mantem a ultima direcao se parados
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

        // ---------- Fases ----------

        private void WaitForGroupToLeave()
        {
            // Comeca quando alguem se afasta da safe room (ponto onde o grupo estava no inicio).
            var center = GroupCenter(out _);
            if (_startPoint == Vector3.zero) _startPoint = center;
            if ((center - _startPoint).sqrMagnitude < StartDistance * StartDistance) return;
            EnterPhase(Phase.BuildUp, Data.BuildUpMaxSeconds);
            _nextSpecial = Time.time + Random.Range(Data.SpecialIntervalMin, Data.SpecialIntervalMax) * 0.5f;
        }

        private void BuildUp()
        {
            Trickle();
            Specials();
            if (MaxIntensity >= Data.PeakIntensity || Time.time - _phaseStartedAt >= _phaseLength) StartPeak();
        }

        private void StartPeak()
        {
            EnterPhase(Phase.Peak, Data.PeakSeconds);
            var difficulty = GameRules.Instance.Difficulty;
            var size = Mathf.RoundToInt(Data.PeakMobSize * (difficulty != null ? difficulty.HordeSizeMultiplier : 1f));
            var center = GroupCenter(out var target);
            var spawned = ZombieSpawnService.SpawnAround(walkerPrefab, center, size, Data.SpawnMinDistance, Data.SpawnMaxDistance, target, GroupForward);
            Debug.Log($"[Dead Route][Diretor] Pico: horda de {spawned}.");
            HordeRpc();
        }

        private void Peak()
        {
            Specials();
            if (Time.time - _phaseStartedAt < _phaseLength) return;
            EnterPhase(Phase.Relax, Random.Range(Data.RelaxMinSeconds, Data.RelaxMaxSeconds));
        }

        private void Relax()
        {
            if (Time.time - _phaseStartedAt < _phaseLength || MaxIntensity > Data.RelaxExitIntensity) return;
            EnterPhase(Phase.BuildUp, Data.BuildUpMaxSeconds);
        }

        private void EnterPhase(Phase phase, float length)
        {
            _phase = phase;
            _phaseStartedAt = Time.time;
            _phaseLength = length;
            Debug.Log($"[Dead Route][Diretor] Fase {phase} ({length:0} s), intensidade max {MaxIntensity:0}.");
        }

        private void Trickle()
        {
            if (Time.time < _nextTrickle) return;
            _nextTrickle = Time.time + Data.TrickleInterval;

            var alive = CountAlive(specials: false);
            var cap = Data.CommonsPerPlayer * Mathf.Max(1, PlayerHealth.All.Count);
            if (alive >= cap) return;

            var center = GroupCenter(out var target);
            for (var i = 0; i < Data.TrickleBatch; i++)
            {
                var prefab = runnerPrefab != null && Random.value < Data.RunnerChance ? runnerPrefab : walkerPrefab;
                ZombieSpawnService.SpawnAround(prefab, center, 1, Data.SpawnMinDistance, Data.SpawnMaxDistance, target, GroupForward);
            }
        }

        private void Specials()
        {
            if (Time.time < _nextSpecial || specialPrefabs == null || specialPrefabs.Length == 0) return;
            var difficulty = GameRules.Instance.Difficulty;
            var frequency = difficulty != null ? Mathf.Max(0.1f, difficulty.SpecialFrequencyMultiplier) : 1f;
            _nextSpecial = Time.time + Random.Range(Data.SpecialIntervalMin, Data.SpecialIntervalMax) / frequency;
            if (CountAlive(specials: true) >= Data.MaxSpecialsAlive) return;

            // Prefere um tipo que nao esteja vivo (variedade).
            var start = Random.Range(0, specialPrefabs.Length);
            for (var i = 0; i < specialPrefabs.Length; i++)
            {
                var prefab = specialPrefabs[(start + i) % specialPrefabs.Length];
                if (prefab == null || IsTypeAlive(prefab)) continue;
                var center = GroupCenter(out var target);
                var spawned = prefab.TryGetComponent<WeeperAbility>(out _)
                    ? SpawnAhead(prefab, center)
                    : ZombieSpawnService.SpawnAround(prefab, center, 1, Data.SpawnMinDistance, Data.SpawnMaxDistance, target, GroupForward) > 0;
                if (spawned) Debug.Log($"[Dead Route][Diretor] Especial: {prefab.name}.");
                return;
            }
        }

        // ---------- Vitrine de especiais (menu "Ver especiais") ----------

        private int _showcaseIndex;
        private float _nextShowcase;
        private float _showcaseEmptySince = -1f;

        /// <summary>Um especial por vez, em ordem, perto do jogador; o proximo vem quando este morre ou depois de 25 s.</summary>
        private void Showcase()
        {
            if (specialPrefabs == null || specialPrefabs.Length == 0) return;
            var alive = CountAlive(specials: true);
            if (alive > 0 && Time.time < _nextShowcase) return;
            if (alive == 0)
            {
                // Pausa curta depois de matar um, antes do proximo.
                if (_showcaseEmptySince < 0f) _showcaseEmptySince = Time.time;
                if (Time.time - _showcaseEmptySince < 3f) return;
            }
            _showcaseEmptySince = -1f;
            var zombies = ZombieAgent.Active;
            for (var i = zombies.Count - 1; i >= 0; i--)
            {
                if (!zombies[i].IsDead && zombies[i].Data != null && zombies[i].Data.IsSpecial) zombies[i].NetworkObject.Despawn();
            }
            var prefab = specialPrefabs[_showcaseIndex % specialPrefabs.Length];
            _showcaseIndex++;
            var center = GroupCenter(out var target);
            if (target == null || prefab == null) return;
            var pool = Net.NetworkObjectPool.Instance;
            var forward = target.transform.forward;
            forward.y = 0f;
            var weeper = prefab.TryGetComponent<WeeperAbility>(out _);
            for (var tries = 0; tries < 12; tries++)
            {
                var dir = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * (forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward);
                var distance = weeper ? Random.Range(10f, 13f) : Random.Range(13f, 18f);
                if (!ZombieSpawnService.TryFindPoint(center + dir * distance, 0f, 2.5f, out var point)) continue;
                var spawned = pool.Spawn(prefab, point, Quaternion.LookRotation(center - point));
                if (!weeper && spawned.TryGetComponent<ZombieAgent>(out var zombie)) zombie.Alert(target);
                var name = spawned.TryGetComponent<ZombieAgent>(out var z) && z.Data != null ? z.Data.DisplayName : prefab.name;
                ShowcaseRpc(name);
                Debug.Log($"[Dead Route][Vitrine] {name}.");
                _nextShowcase = Time.time + 25f;
                return;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ShowcaseRpc(string name) => GameModes.Announce(name);

        private static int CountAlive(bool specials)
        {
            var count = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                var z = zombies[i];
                if (!z.IsDead && z.Data != null && z.Data.IsSpecial == specials) count++;
            }
            return count;
        }

        /// <summary>
        /// Chorona: nasce parada à frente do grupo, no caminho (para ser contornada ou enfrentada), longe o bastante
        /// para ser ouvida antes de vista. Sem alvo: ela nao caca.
        /// </summary>
        private bool SpawnAhead(GameObject prefab, Vector3 center)
        {
            var pool = Net.NetworkObjectPool.Instance;
            if (pool == null || GroupForward.sqrMagnitude < 0.01f) return false;
            for (var i = 0; i < 8; i++)
            {
                var ahead = center + GroupForward * Random.Range(24f, 34f);
                if (!ZombieSpawnService.TryFindPoint(ahead, 0f, 6f, out var point)) continue;
                if ((point - center).sqrMagnitude < 18f * 18f) continue;
                var facing = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                pool.Spawn(prefab, point, facing);
                return true;
            }
            return false;
        }

        private static bool IsTypeAlive(GameObject prefab)
        {
            var data = prefab.GetComponent<ZombieAgent>().Data;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                if (!zombies[i].IsDead && zombies[i].Data == data) return true;
            }
            return false;
        }

        // ---------- Loot ----------

        private void UpdateLoot()
        {
            if (Time.time < _nextLootCheck) return;
            _nextLootCheck = Time.time + 1f;
            var radiusSqr = Data.LootActivationRadius * Data.LootActivationRadius;
            var spots = LootSpot.All;
            for (var i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                if (spot.Filled || NearestPlayerSqr(spot.transform.position) > radiusSqr) continue;
                spot.Filled = true;
                LootDrop.Drop(spot.transform.position, favorHealing: AverageHealth() < Data.LowHealthThreshold, persistent: true);
            }
        }

        private static float AverageHealth()
        {
            var sum = 0f;
            var count = 0;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] == null || players[i].State == LifeState.Dead) continue;
                sum += players[i].IsAlive ? players[i].Total : 0f;
                count++;
            }
            return count > 0 ? sum / count : 100f;
        }

        private static float NearestPlayerSqr(Vector3 position)
        {
            var best = float.MaxValue;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] != null) best = Mathf.Min(best, (players[i].transform.position - position).sqrMagnitude);
            }
            return best;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HordeRpc() => HordeTrigger.RaiseHordeIncoming();
    }
}
