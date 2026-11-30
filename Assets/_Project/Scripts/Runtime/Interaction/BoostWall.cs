using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Muro alto (GDD seção 7): dois jogadores seguram juntos no ponto de impulso e um deles passa para o outro lado;
    /// la, ele segura o ponto da corda para joga-la; depois os outros sobem pela corda (1 por vez). Host decide e pede
    /// aos donos para teleportar (o movimento é do dono).
    /// </summary>
    public class BoostWall : NetworkBehaviour, Level.IAttemptReset
    {
        [SerializeField] private CoopInteractable boost;
        [SerializeField] private CoopInteractable ropeTop;
        [SerializeField] private CoopInteractable ropeBottom;
        [SerializeField] private Transform farLanding;
        [SerializeField] private GameObject ropeVisual;

        private readonly NetworkVariable<bool> _ropeDeployed = new();

        public bool RopeDeployed => _ropeDeployed.Value;

        public override void OnNetworkSpawn()
        {
            Level.AttemptResets.Register(this);
            _ropeDeployed.OnValueChanged += OnRope;
            OnRope(false, _ropeDeployed.Value);

            if (!IsServer) return;
            boost.ServerCompleted += OnBoost;
            ropeTop.ServerCompleted += OnRopeThrown;
            ropeBottom.ServerCompleted += OnClimb;
            ropeBottom.ServerSetActive(false);
        }

        public override void OnNetworkDespawn()
        {
            Level.AttemptResets.Unregister(this);
            _ropeDeployed.OnValueChanged -= OnRope;
            if (!IsServer) return;
            boost.ServerCompleted -= OnBoost;
            ropeTop.ServerCompleted -= OnRopeThrown;
            ropeBottom.ServerCompleted -= OnClimb;
        }

        private void OnRope(bool previous, bool current)
        {
            if (ropeVisual != null) ropeVisual.SetActive(current);
        }

        // Quem chegou por ultimo é impulsionado; o outro fica de "escada".
        private void OnBoost(CoopInteractable source, PlayerHealth[] players, int count)
        {
            if (count < 2) return;
            SendOver(players[count - 1], 0);
        }

        private void OnRopeThrown(CoopInteractable source, PlayerHealth[] players, int count)
        {
            _ropeDeployed.Value = true;
            boost.ServerSetActive(false);
            ropeBottom.ServerSetActive(true);
            Debug.Log($"[Dead Route] Corda jogada no {name}.");
        }

        private void OnClimb(CoopInteractable source, PlayerHealth[] players, int count)
        {
            for (var i = 0; i < count; i++) SendOver(players[i], i + 1);
        }

        private void SendOver(PlayerHealth player, int slot)
        {
            if (player == null || farLanding == null) return;
            var offset = farLanding.right * ((slot % 3) - 1) * 1.2f;
            if (player.TryGetComponent<PlayerController>(out var controller))
            {
                controller.TeleportRpc(farLanding.position + offset, farLanding.rotation);
            }
            Debug.Log($"[Dead Route] Jogador {player.OwnerClientId} passou o {name}.");
        }

        public void ServerResetForAttempt()
        {
            if (!IsServer) return;
            _ropeDeployed.Value = false;
            boost.ServerSetActive(true);
            ropeBottom.ServerSetActive(false);
        }
    }
}
