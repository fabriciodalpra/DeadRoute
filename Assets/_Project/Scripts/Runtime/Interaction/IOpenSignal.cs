using System;

namespace DeadRoute.Interaction
{
    /// <summary>Fonte de "aberto" para barreiras (portao co-op, par de alavancas). Replicado em todos os aparelhos.</summary>
    public interface IOpenSignal
    {
        bool IsOpen { get; }
        event Action<bool> OpenChanged;
    }
}
