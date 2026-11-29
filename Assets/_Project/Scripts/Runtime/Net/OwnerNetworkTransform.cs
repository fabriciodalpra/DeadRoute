using Unity.Netcode.Components;

namespace DeadRoute.Net
{
    /// <summary>
    /// Transform controlado pelo dono do objeto (o proprio jogador), para movimento sem atraso no toque.
    /// No M1, dano, tiros e IA continuam decididos pelo host.
    /// </summary>
    public class OwnerNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}
