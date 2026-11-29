using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>
    /// Dispersao deterministica: dono e host calculam as mesmas direcoes a partir da mesma semente,
    /// entao o traçante desenhado na hora no celular do atirador bate com o acerto decidido no host.
    /// </summary>
    public static class SpreadPattern
    {
        /// <summary>Direcao no plano horizontal para o projetil <paramref name="pellet"/> de um disparo.</summary>
        public static Vector3 Direction(Vector3 aim, float spreadDegrees, ushort seed, int pellet)
        {
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f) aim = Vector3.forward;
            aim.Normalize();
            if (spreadDegrees <= 0f) return aim;

            // Hash inteiro simples (sem alocacao) -> valor em [-1, 1].
            var h = (uint)(seed * 73856093) ^ (uint)((pellet + 1) * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            var t = (h & 0xFFFF) / 65535f * 2f - 1f;

            var angle = t * spreadDegrees * 0.5f;
            return Quaternion.Euler(0f, angle, 0f) * aim;
        }
    }
}
