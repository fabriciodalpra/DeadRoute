using System.Collections.Generic;
using DeadRoute.Core;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Armario de resgate (GDD seção 5): o morto reaparece trancado aqui e um aliado abre a porta segurando Interagir.
    /// Uso unico. O host decide quem entra (<see cref="RescueManager"/>) e quando abre.
    /// </summary>
    public class RescueCloset : NetworkBehaviour, IHoldInteractable
    {
        private const ulong Empty = ulong.MaxValue;
        private const float OpenRange = 1.8f;

        [Tooltip("Onde o jogador aparece dentro do armario.")]
        [SerializeField] private Transform inside;
        [Tooltip("Porta (colisor + visual) que some ao abrir.")]
        [SerializeField] private GameObject door;

        private static readonly List<RescueCloset> AllClosets = new();

        private readonly NetworkVariable<ulong> _occupant = new(Empty);
        private readonly NetworkVariable<bool> _open = new();
        private readonly NetworkVariable<float> _openProgress = new();

        private ulong _openerClientId = Empty;
        private float _lastOpenPing;

        public static IReadOnlyList<RescueCloset> All => AllClosets;
        public bool IsAvailable => !_open.Value && _occupant.Value == Empty;
        public bool HasTrappedPlayer => !_open.Value && _occupant.Value != Empty;
        public float OpenProgress => _openProgress.Value;
        /// <summary>NetworkObjectId do jogador preso (ou ulong.MaxValue).</summary>
        public ulong OccupantObjectId => _occupant.Value;
        public Vector3 DoorPosition => door != null ? door.transform.position : transform.position;

        public override void OnNetworkSpawn()
        {
            AllClosets.Add(this);
            HoldInteractables.Register(this);
            _open.OnValueChanged += OnOpenChanged;
            ApplyDoor(_open.Value);
        }

        public override void OnNetworkDespawn()
        {
            AllClosets.Remove(this);
            HoldInteractables.Unregister(this);
            _open.OnValueChanged -= OnOpenChanged;
        }

        private void OnOpenChanged(bool previous, bool current) => ApplyDoor(current);

        private void ApplyDoor(bool open)
        {
            if (door != null) door.SetActive(!open);
        }

        /// <summary>Armario em que o jogador esta preso, ou null.</summary>
        public static RescueCloset FindTrapping(PlayerHealth player)
        {
            if (player == null) return null;
            var id = player.NetworkObjectId;
            for (var i = 0; i < AllClosets.Count; i++)
            {
                if (AllClosets[i].HasTrappedPlayer && AllClosets[i]._occupant.Value == id) return AllClosets[i];
            }
            return null;
        }

        /// <summary>Jogador trancado (zumbis ignoram ate a porta abrir).</summary>
        public static bool IsTrapped(PlayerHealth player) => FindTrapping(player) != null;

        /// <summary>Armario trancado mais perto de <paramref name="position"/> ao alcance da porta, ou null.</summary>
        public static RescueCloset FindLockedNear(Vector3 position)
        {
            for (var i = 0; i < AllClosets.Count; i++)
            {
                var closet = AllClosets[i];
                if (closet.HasTrappedPlayer && (closet.DoorPosition - position).sqrMagnitude <= OpenRange * OpenRange) return closet;
            }
            return null;
        }

        // ---------- Host ----------

        /// <summary>Host: tranca o morto aqui e o traz de volta com vida reduzida.</summary>
        public bool Trap(PlayerHealth player)
        {
            if (!IsServer || !IsAvailable || player == null) return false;
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (!player.Respawn(rules != null ? rules.RescueHealth : 50f)) return false;

            _occupant.Value = player.NetworkObjectId;
            var spot = inside != null ? inside : transform;
            if (player.TryGetComponent<PlayerController>(out var controller)) controller.TeleportRpc(spot.position, spot.rotation);
            Debug.Log($"[Dead Route] Jogador {player.OwnerClientId} preso no armario {name}.");
            return true;
        }

        public Vector3 InteractPosition => DoorPosition;
        public float InteractRange => OpenRange;
        public bool CanBeHeldBy(PlayerHealth player) =>
            HasTrappedPlayer && player != null && player.IsAlive && player.NetworkObjectId != _occupant.Value;
        public void ServerHold(PlayerHealth player) => ServerHoldOpen(player);

        /// <summary>Host: fecha e esvazia (nova tentativa).</summary>
        public void ServerResetForAttempt()
        {
            if (!IsServer) return;
            _occupant.Value = Empty;
            _open.Value = false;
            _openProgress.Value = 0f;
            _openerClientId = Empty;
        }

        /// <summary>Host: um aliado (nao o proprio preso) esta segurando Interagir na porta neste frame.</summary>
        public void ServerHoldOpen(PlayerHealth opener)
        {
            if (!IsServer || !HasTrappedPlayer || opener == null || opener.NetworkObjectId == _occupant.Value) return;
            _openerClientId = opener.OwnerClientId;
            _lastOpenPing = Time.time;
        }

        private void Update()
        {
            if (!IsServer || !HasTrappedPlayer) return;

            // O dono manda "segurando" a cada frame; sem aviso recente, a abertura volta a zero.
            if (_openerClientId == Empty || Time.time - _lastOpenPing > 0.3f)
            {
                _openerClientId = Empty;
                if (_openProgress.Value > 0f) _openProgress.Value = 0f;
                return;
            }

            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            var seconds = rules != null ? rules.RescueOpenSeconds : 1.5f;
            _openProgress.Value = Mathf.Min(1f, _openProgress.Value + Time.deltaTime / seconds);
            if (_openProgress.Value < 1f) return;

            _open.Value = true;
            Debug.Log($"[Dead Route] Jogador {_openerClientId} abriu o armario {name}.");
        }
    }
}
