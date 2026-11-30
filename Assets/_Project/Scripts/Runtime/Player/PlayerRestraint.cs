using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Jogador preso por especial (Agarrador). O host define quem prende e para onde puxa; o dono (que controla o
    /// movimento) é arrastado ate o ponto e nao anda, atira, empurra nem usa itens enquanto preso.
    /// </summary>
    public class PlayerRestraint : NetworkBehaviour
    {
        private const ulong None = ulong.MaxValue;
        private const float PullSpeed = 2.6f;
        private const float StopDistance = 1.0f;

        private readonly NetworkVariable<ulong> _grabbedBy = new(None);
        private readonly NetworkVariable<Vector3> _pullTarget = new();

        public bool IsGrabbed => _grabbedBy.Value != None;
        public Vector3 PullTarget => _pullTarget.Value;

        /// <summary>Velocidade de arrasto no plano para este frame (só faz sentido no dono).</summary>
        public Vector3 PullVelocity
        {
            get
            {
                if (!IsGrabbed) return Vector3.zero;
                var to = _pullTarget.Value - transform.position;
                to.y = 0f;
                var dist = to.magnitude;
                return dist <= StopDistance ? Vector3.zero : to / dist * PullSpeed;
            }
        }

        public void ServerGrab(ulong grabberId, Vector3 pullTarget)
        {
            if (!IsServer) return;
            _grabbedBy.Value = grabberId;
            _pullTarget.Value = pullTarget;
        }

        public void ServerUpdatePull(Vector3 pullTarget)
        {
            if (IsServer && (pullTarget - _pullTarget.Value).sqrMagnitude > 0.04f) _pullTarget.Value = pullTarget;
        }

        public void ServerRelease(ulong grabberId)
        {
            if (IsServer && _grabbedBy.Value == grabberId) _grabbedBy.Value = None;
        }

        public void ServerReleaseAll()
        {
            if (IsServer) _grabbedBy.Value = None;
        }
    }
}
