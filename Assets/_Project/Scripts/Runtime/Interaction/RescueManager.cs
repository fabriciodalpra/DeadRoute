using System.Collections.Generic;
using DeadRoute.Core;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Host: quem morre aparece, depois de <c>RescueDelaySeconds</c>, trancado no armario livre mais perto do grupo
    /// que esteja a pelo menos <c>RescueMinDistance</c> dos vivos (mais a frente, fora da briga).
    /// Um por cena de fase.
    /// </summary>
    public class RescueManager : MonoBehaviour
    {
        private const float CheckInterval = 0.5f;

        private readonly Dictionary<ulong, float> _diedAt = new();
        private float _nextCheck;

        private void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;

            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (rules == null) return;

            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null) continue;
                var id = player.NetworkObjectId; // unico por jogador (id de cliente pode repetir em testes)

                if (player.State != LifeState.Dead)
                {
                    _diedAt.Remove(id);
                    continue;
                }

                if (!_diedAt.TryGetValue(id, out var diedAt))
                {
                    _diedAt[id] = Time.time;
                    continue;
                }

                if (Time.time - diedAt < rules.RescueDelaySeconds) continue;

                var closet = PickCloset(rules.RescueMinDistance);
                if (closet != null && closet.Trap(player)) _diedAt.Remove(id);
            }
        }

        private static RescueCloset PickCloset(float minDistance)
        {
            var center = AliveCenter(out var anyAlive);
            if (!anyAlive) return null; // todos mortos: a tentativa acaba (recomeco da safe room entra depois)

            RescueCloset best = null;
            var bestSqr = float.MaxValue;
            RescueCloset fallback = null;
            var fallbackSqr = float.MaxValue;
            var closets = RescueCloset.All;
            for (var i = 0; i < closets.Count; i++)
            {
                var closet = closets[i];
                if (!closet.IsAvailable) continue;
                var sqr = (closet.transform.position - center).sqrMagnitude;
                if (sqr < fallbackSqr) { fallbackSqr = sqr; fallback = closet; }
                if (NearestAliveSqr(closet.transform.position) < minDistance * minDistance) continue;
                if (sqr < bestSqr) { bestSqr = sqr; best = closet; }
            }
            return best != null ? best : fallback;
        }

        private static Vector3 AliveCenter(out bool anyAlive)
        {
            var sum = Vector3.zero;
            var count = 0;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] == null || players[i].State == LifeState.Dead) continue;
                sum += players[i].transform.position;
                count++;
            }
            anyAlive = count > 0;
            return count > 0 ? sum / count : Vector3.zero;
        }

        private static float NearestAliveSqr(Vector3 position)
        {
            var best = float.MaxValue;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] == null || players[i].State == LifeState.Dead) continue;
                best = Mathf.Min(best, (players[i].transform.position - position).sqrMagnitude);
            }
            return best;
        }
    }
}
