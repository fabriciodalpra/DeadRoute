using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>
    /// Regra de ponto fraco em top-down (decisao D13): acerto pelas costas conta como ponto fraco.
    /// Partes marcadas com <see cref="WeakPoint"/> (na altura do tiro) contam sempre.
    /// </summary>
    public static class WeakPointRules
    {
        /// <summary>
        /// True se a bala vem por tras do alvo: a direcao do tiro aponta para o mesmo lado que o alvo olha,
        /// dentro de um cone de <paramref name="backAngleDegrees"/> centrado nas costas. 0 = sem ponto fraco nas costas.
        /// </summary>
        public static bool IsBackHit(Vector3 shotDirection, Vector3 targetForward, float backAngleDegrees)
        {
            if (backAngleDegrees <= 0f) return false;
            shotDirection.y = 0f;
            targetForward.y = 0f;
            if (shotDirection.sqrMagnitude < 0.0001f || targetForward.sqrMagnitude < 0.0001f) return false;

            var cos = Mathf.Cos(Mathf.Clamp(backAngleDegrees, 0f, 360f) * 0.5f * Mathf.Deg2Rad);
            return Vector3.Dot(shotDirection.normalized, targetForward.normalized) >= cos;
        }
    }
}
