using DeadRoute.AI;
using DeadRoute.Interaction;
using DeadRoute.Player;
using DeadRoute.Presentation;
using UnityEngine;
using UnityEngine.AI;

namespace DeadRoute.Dev
{
    /// <summary>
    /// Bot que dirige um jogador SÓ pela entrada (<see cref="PlayerInputReader.Bot"/>), pelo mesmo caminho de rede de
    /// um jogador de verdade. Dois usos: cliente de teste (-dr-bot, build de desenvolvimento) e bot ajudante do jogo
    /// solo (jogador extra do host, <see cref="PlayerHealth.IsCompanion"/>). Segue o lider, atira no zumbi mais perto,
    /// empurra, revive aliado caido, usa cura, arremessa em grupos e ajuda nos pontos que exigem 2 jogadores.
    /// </summary>
    public class BotDriver : MonoBehaviour
    {
        private const float FireRange = 16f;
        private const float FollowFar = 4f;
        private const float ShoveRange = 1.6f;
        private const float StatsInterval = 5f;

        private PlayerController _controller;
        private PlayerInputReader _input;
        private PlayerHealth _health;
        private PlayerWeapons _weapons;
        private PlayerInventory _inventory;
        private PlayerRevive _revive;
        private float _nextShove;
        private float _nextItem;
        private float _nextStats;
        private Vector3 _wander;
        private NavMeshPath _path;
        private Vector3 _pathGoal;
        private float _nextPath;
        private int _corner;
        private readonly Vector3[] _corners = new Vector3[32];
        private int _cornerCount;

        private CoopInteractable _coop;
        private float _nextCoopCheck;
        private NavMeshPath _coopPath;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _input = GetComponent<PlayerInputReader>();
            _health = GetComponent<PlayerHealth>();
            _weapons = GetComponent<PlayerWeapons>();
            _inventory = GetComponent<PlayerInventory>();
            _revive = GetComponent<PlayerRevive>();
            _input.BotControlled = true;
            _path = new NavMeshPath();
            _coopPath = new NavMeshPath();
            _wander = Random.insideUnitSphere;
            _wander.y = 0f;
            Debug.Log("[Dead Route][Bot] Controle automatico ligado.");
        }

        private void OnDestroy()
        {
            if (_input != null) _input.BotControlled = false;
        }

        private void Update()
        {
            if (_health == null || !_health.IsSpawned) return;
            var frame = new PlayerInputReader.BotFrame();
            var position = transform.position;

            var zombie = NearestZombie(position, out var zombieDistance);
            var downedAlly = NearestAlly(position, LifeState.Downed, out var downedDistance);
            var leader = Leader();

            // Ponto co-op que precisa do bot (muro, alavanca, corda): vai ate ele e segura Interagir.
            if (Time.time >= _nextCoopCheck)
            {
                _nextCoopCheck = Time.time + 0.5f;
                _coop = CoopTarget(leader, position);
            }

            // Aliado preso no armario de resgate: vai abrir (vale a fase toda, nao só perto).
            var closet = _health.IsAlive ? TrappedCloset(position) : null;

            // Movimento: socorre caido > abre armario > ajuda no ponto co-op > segue o lider > anda a toa.
            var moveTarget = position;
            if (downedAlly != null && downedDistance < 10f) moveTarget = downedAlly.transform.position;
            else if (closet != null) moveTarget = closet.InteractPosition;
            else if (_coop != null) moveTarget = _coop.InteractPosition;
            else if (leader != null && (leader.transform.position - position).sqrMagnitude > FollowFar * FollowFar) moveTarget = leader.transform.position;
            else moveTarget = position + _wander * 2f;

            var toTarget = SteerAlongPath(position, moveTarget);
            if (downedAlly != null && downedDistance <= 1.3f)
            {
                frame.Interact = true; // segura reviver parado
            }
            else if (closet != null && (closet.InteractPosition - position).sqrMagnitude <= Mathf.Pow(closet.InteractRange * 0.85f, 2f))
            {
                frame.Interact = true; // segura para abrir o armario
                toTarget = Vector3.zero;
            }
            else if (closet == null && _coop != null && (_coop.InteractPosition - position).sqrMagnitude <= Mathf.Pow(_coop.InteractRange * 0.85f, 2f))
            {
                frame.Interact = true; // segura o ponto co-op parado
                toTarget = Vector3.zero;
            }
            else if (toTarget.sqrMagnitude > 0.5f)
            {
                frame.Move = WorldToStick(toTarget.normalized);
            }

            // Mira e tiro.
            if (zombie != null && zombieDistance <= FireRange)
            {
                var toZombie = zombie.transform.position - position;
                toZombie.y = 0f;
                frame.Aim = WorldToStick(toZombie.normalized) * 0.9f; // >60% do joystick ja atira
                frame.Fire = !frame.Interact;

                if (zombieDistance <= ShoveRange && Time.time >= _nextShove)
                {
                    frame.Shove = true;
                    _nextShove = Time.time + 1f;
                }
            }

            // Itens.
            if (Time.time >= _nextItem && _inventory != null && _health.IsAlive)
            {
                _nextItem = Time.time + 1.5f;
                if (_health.Total < 50f && _inventory.Pills != null) frame.UsePills = true;
                else if (_health.Total < 45f && _inventory.Bandage != null && (zombie == null || zombieDistance > 8f)) frame.UseBandage = true;
                else if (_inventory.Throwable != null && zombie != null && zombieDistance > 5f && zombieDistance < 12f && CountZombiesNear(zombie.transform.position, 4f) >= 3) frame.Throw = true;
                else if (_inventory.Pills != null)
                {
                    // Só passa a pilula para quem precisa (vida baixa e sem pilula): evita o vai e volta entre bots.
                    var ally = NearestAlly(position, LifeState.Alive, out var allyDistance);
                    if (ally != null && allyDistance < 1.5f && ally.Total < 60f
                        && ally.TryGetComponent<PlayerInventory>(out var allyInventory) && allyInventory.Pills == null) frame.Give = true;
                }
            }

            if (_health.IsCompanion) _wander = Vector3.zero; // ajudante fica perto do lider
            if (Time.frameCount % 600 == 0)
            {
                _wander = Random.insideUnitSphere;
                _wander.y = 0f;
            }

            _input.Bot = frame;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Time.time >= _nextStats)
            {
                _nextStats = Time.time + StatsInterval;
                LogStats();
            }
#endif
        }

        // Segue o NavMesh da cena ate o alvo (desvia de paredes, carros e alvos de treino).
        private Vector3 SteerAlongPath(Vector3 position, Vector3 goal)
        {
            var direct = goal - position;
            direct.y = 0f;
            if (direct.sqrMagnitude < 0.25f) return direct;

            if (Time.time >= _nextPath || (goal - _pathGoal).sqrMagnitude > 4f)
            {
                _nextPath = Time.time + 0.5f;
                _pathGoal = goal;
                _corner = 1;
                _cornerCount = NavMesh.CalculatePath(position, goal, NavMesh.AllAreas, _path)
                    ? _path.GetCornersNonAlloc(_corners)
                    : 0;
            }

            if (_cornerCount < 2) return direct;
            while (_corner < _cornerCount - 1 && (_corners[_corner] - position).sqrMagnitude < 0.4f) _corner++;
            var step = _corners[Mathf.Min(_corner, _cornerCount - 1)] - position;
            step.y = 0f;
            return step;
        }

        private void LogStats()
        {
            var alive = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++) if (!zombies[i].IsDead) alive++;
            var weapon = _weapons != null && _weapons.Equipped != null ? $"{_weapons.Equipped.DisplayName} {_weapons.Magazine}/{_weapons.Reserve}" : "-";
            var revive = _revive != null && _revive.IsReviving ? $" revivendo {_revive.Progress:P0}" : "";
            Debug.Log($"[Dead Route][Bot] cliente={_health.OwnerClientId} estado={_health.State} vida={_health.Health:0}+{_health.TemporaryHealth:0} " +
                      $"jogadores={PlayerHealth.All.Count} zumbis_vivos={alive} tracantes={TracerPool.ShownCount} arma={weapon}{revive} pos={transform.position:F1}");
        }

        private static Vector2 WorldToStick(Vector3 worldDir)
        {
            var cam = Camera.main;
            if (cam == null) return new Vector2(worldDir.x, worldDir.z);
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            return new Vector2(Vector3.Dot(worldDir, right), Vector3.Dot(worldDir, forward));
        }

        private static ZombieAgent NearestZombie(Vector3 position, out float distance)
        {
            ZombieAgent best = null;
            distance = float.MaxValue;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                if (zombies[i].IsDead) continue;
                var d = Vector3.Distance(zombies[i].transform.position, position);
                if (d < distance) { distance = d; best = zombies[i]; }
            }
            return best;
        }

        private static int CountZombiesNear(Vector3 point, float radius)
        {
            var count = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                if (!zombies[i].IsDead && (zombies[i].transform.position - point).sqrMagnitude <= radius * radius) count++;
            }
            return count;
        }

        private PlayerHealth NearestAlly(Vector3 position, LifeState state, out float distance)
        {
            PlayerHealth best = null;
            distance = float.MaxValue;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p == _health || p.State != state) continue;
                var d = Vector3.Distance(p.transform.position, position);
                if (d < distance) { distance = d; best = p; }
            }
            return best;
        }

        /// <summary>
        /// Ponto co-op para o bot ajudar (só alcançavel pelo NavMesh): o que o lider segura e ainda falta gente;
        /// outro ponto perto quando o lider esta segurando um (alavancas em par); ou o passo seguinte de uma sequencia
        /// (corda do muro) perto do bot. Nunca começa sozinho um evento (ex.: alarme do posto).
        /// </summary>
        private CoopInteractable CoopTarget(PlayerHealth leader, Vector3 position)
        {
            if (leader == null || !_health.IsAlive) return null;
            var all = CoopInteractable.All;
            var leaderHolding = false;
            for (var i = 0; i < all.Count; i++) if (all[i].IsHeldBy(leader)) { leaderHolding = true; break; }

            CoopInteractable best = null;
            var bestSqr = float.MaxValue;
            for (var i = 0; i < all.Count; i++)
            {
                var c = all[i];
                if (!c.IsActive || (c.IsCompleted && !c.IsRepeatable)) continue;
                if (c.IsHeldBy(_health)) return c; // continua segurando
                var point = c.InteractPosition;
                var leaderHolds = c.IsHeldBy(leader);
                var nearLeader = (point - leader.transform.position).sqrMagnitude < 15f * 15f;
                var nearBot = (point - position).sqrMagnitude < 15f * 15f;
                var wanted = (leaderHolds && c.HolderCount < c.RequiredPlayers)
                             || (!leaderHolds && leaderHolding && nearLeader && c.RequiredPlayers <= 2)
                             || (!leaderHolds && !c.StartsActive && nearBot);
                if (!wanted) continue;
                var sqr = (point - position).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                // Precisa chegar andando (o muro separa os lados).
                if (NavMesh.SamplePosition(point, out var hit, 2f, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(position, hit.position, NavMesh.AllAreas, _coopPath)
                    && _coopPath.status == NavMeshPathStatus.PathComplete)
                {
                    best = c;
                    bestSqr = sqr;
                }
            }
            return best;
        }

        private static RescueCloset TrappedCloset(Vector3 position)
        {
            RescueCloset best = null;
            var bestSqr = float.MaxValue;
            var closets = RescueCloset.All;
            for (var i = 0; i < closets.Count; i++)
            {
                var c = closets[i];
                if (c == null || !c.HasTrappedPlayer) continue;
                var sqr = (c.InteractPosition - position).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = c; }
            }
            return best;
        }

        private PlayerHealth Leader()
        {
            // Bot ajudante segue o jogador humano do host.
            if (_health.IsCompanion && PlayerController.Local != null && PlayerController.Local.TryGetComponent<PlayerHealth>(out var human)) return human;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] != null && players[i] != _health && players[i].OwnerClientId == 0) return players[i];
            }
            return null;
        }
    }
}
