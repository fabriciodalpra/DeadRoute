using Unity.Netcode;

namespace DeadRoute.Player
{
    /// <summary>Estado de lobby do jogador (pronto). O dono pede; o host grava.</summary>
    public class PlayerProfile : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> _ready = new();

        public bool IsReady => _ready.Value;

        public void SetReady(bool ready)
        {
            if (IsOwner) SetReadyRpc(ready);
        }

        [Rpc(SendTo.Server)]
        private void SetReadyRpc(bool ready, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId) _ready.Value = ready;
        }

        /// <summary>Host: limpa ao comecar a partida.</summary>
        public void ServerClearReady() { if (IsServer) _ready.Value = false; }
    }
}
