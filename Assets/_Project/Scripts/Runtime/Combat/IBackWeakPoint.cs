using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>Alvo com ponto fraco nas costas (zumbis, especiais, Carrasco). Jogadores nao implementam.</summary>
    public interface IBackWeakPoint
    {
        /// <summary>Abertura do cone das costas em graus (0 = sem ponto fraco nas costas).</summary>
        float BackWeakPointAngle { get; }
        Vector3 Forward { get; }
    }
}
