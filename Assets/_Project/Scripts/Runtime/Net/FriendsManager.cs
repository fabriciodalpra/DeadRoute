using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Friends;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Notifications;
using Unity.Services.Friends.Options;
using UnityEngine;

namespace DeadRoute.Net
{
    /// <summary>O que cada jogador mostra aos amigos (presenca). Codigo só quando dá para entrar.</summary>
    [Serializable]
    public class FriendActivity
    {
        public string status = "";
        public string sessionCode = "";
        public int players;
    }

    /// <summary>Convite enviado por mensagem do servico de amigos.</summary>
    [Serializable]
    public class FriendInvite
    {
        public string fromName = "";
        public string sessionCode = "";
    }

    /// <summary>
    /// Amigos (Unity Friends): nome do jogador (Nome#1234), adicionar pelo nome, aceitar/recusar pedidos, lista com
    /// status, convidar para a sala online e entrar na sala de um amigo que ainda esta no lobby. Vive no Boot.
    /// Só funciona com salas online (Relay); sala local nao tem codigo para compartilhar.
    /// </summary>
    public class FriendsManager : MonoBehaviour
    {
        private const string LobbySceneName = "Lobby";
        private const float PresenceInterval = 2f;

        public static FriendsManager Instance { get; private set; }

        public bool Ready { get; private set; }
        public string Status { get; private set; } = "Amigos: conectando...";
        public string PlayerName { get; private set; } = "";

        public IReadOnlyList<Relationship> Friends => Ready ? FriendsService.Instance.Friends : Empty;
        public IReadOnlyList<Relationship> Incoming => Ready ? FriendsService.Instance.IncomingFriendRequests : Empty;
        public IReadOnlyList<Relationship> Outgoing => Ready ? FriendsService.Instance.OutgoingFriendRequests : Empty;

        /// <summary>Convite recebido e ainda nao respondido (null se nenhum).</summary>
        public FriendInvite PendingInvite { get; private set; }

        /// <summary>Lista, pedidos, presenca ou status mudaram (a interface redesenha).</summary>
        public event Action Changed;

        private static readonly List<Relationship> Empty = new();
        private string _lastPresenceKey;
        private float _nextPresence;
        private bool _presenceBusy;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
        }

        private async void Start()
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId))
            {
                SetStatus("Amigos indisponíveis: projeto sem Unity Cloud");
                return;
            }
            await InitializeAsync();
        }

        public async Task InitializeAsync()
        {
            if (Ready) return;
            try
            {
                await SessionManager.EnsureServicesAsync();
                PlayerName = await AuthenticationService.Instance.GetPlayerNameAsync(true);

                await FriendsService.Instance.InitializeAsync(new InitializeOptions()
                    .WithEvents(true).WithMemberPresence(true).WithMemberProfile(true));
                FriendsService.Instance.RelationshipAdded += OnRelationshipEvent;
                FriendsService.Instance.RelationshipDeleted += OnRelationshipEvent;
                FriendsService.Instance.PresenceUpdated += OnPresenceUpdated;
                FriendsService.Instance.MessageReceived += OnMessageReceived;

                Ready = true;
                SetStatus("Você é " + PlayerName);
                Debug.Log("[Dead Route] Amigos prontos. Nome: " + PlayerName);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Dead Route] Amigos indisponíveis: " + e.Message);
                SetStatus("Amigos indisponíveis: " + e.Message);
            }
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (!Ready) return;
            FriendsService.Instance.RelationshipAdded -= OnRelationshipEvent;
            FriendsService.Instance.RelationshipDeleted -= OnRelationshipEvent;
            FriendsService.Instance.PresenceUpdated -= OnPresenceUpdated;
            FriendsService.Instance.MessageReceived -= OnMessageReceived;
        }

        private void OnRelationshipEvent(IRelationshipAddedEvent e) => Changed?.Invoke();
        private void OnRelationshipEvent(IRelationshipDeletedEvent e) => Changed?.Invoke();
        private void OnPresenceUpdated(IPresenceUpdatedEvent e) => Changed?.Invoke();

        private void OnMessageReceived(IMessageReceivedEvent e)
        {
            FriendInvite invite;
            try { invite = e.GetAs<FriendInvite>(); }
            catch (Exception) { return; }
            if (invite == null || string.IsNullOrEmpty(invite.sessionCode)) return;
            // Já está numa sala: ignora (nao derruba a partida atual).
            if (SessionManager.Instance != null && SessionManager.Instance.IsConnected) return;
            PendingInvite = invite;
            Debug.Log($"[Dead Route] Convite de {invite.fromName} para a sala {invite.sessionCode}");
            Changed?.Invoke();
        }

        // ---------- Acoes ----------

        public async Task SetPlayerNameAsync(string name)
        {
            name = (name ?? "").Trim().Replace(" ", "_");
            if (!Ready || name.Length < 3) return;
            await Run(async () =>
            {
                PlayerName = await AuthenticationService.Instance.UpdatePlayerNameAsync(name);
                SetStatus("Você é " + PlayerName);
            }, "mudar o nome");
        }

        public Task AddByNameAsync(string fullName)
        {
            fullName = (fullName ?? "").Trim();
            if (!Ready || fullName.Length == 0) return Task.CompletedTask;
            return Run(async () =>
            {
                await FriendsService.Instance.AddFriendByNameAsync(fullName);
                SetStatus("Pedido enviado para " + fullName);
            }, "adicionar " + fullName);
        }

        /// <summary>Aceitar um pedido = adicionar de volta.</summary>
        public Task AcceptAsync(Relationship request) =>
            Run(() => FriendsService.Instance.AddFriendAsync(request.Member.Id), "aceitar o pedido");

        public Task DeclineAsync(Relationship request) =>
            Run(() => FriendsService.Instance.DeleteIncomingFriendRequestAsync(request.Member.Id), "recusar o pedido");

        public Task CancelRequestAsync(Relationship request) =>
            Run(() => FriendsService.Instance.DeleteOutgoingFriendRequestAsync(request.Member.Id), "cancelar o pedido");

        public Task RemoveAsync(Relationship friend) =>
            Run(() => FriendsService.Instance.DeleteFriendAsync(friend.Member.Id), "remover amigo");

        /// <summary>Convida para a sala online atual (só host ou membro de sala com codigo).</summary>
        public Task InviteAsync(Relationship friend)
        {
            var code = SessionManager.Instance != null ? SessionManager.Instance.SessionCode : null;
            if (!Ready || string.IsNullOrEmpty(code)) return Task.CompletedTask;
            var invite = new FriendInvite { fromName = PlayerName, sessionCode = code };
            return Run(async () =>
            {
                await FriendsService.Instance.MessageAsync(friend.Member.Id, invite);
                SetStatus("Convite enviado para " + NameOf(friend));
            }, "convidar");
        }

        public async Task AcceptInviteAsync()
        {
            var invite = PendingInvite;
            PendingInvite = null;
            Changed?.Invoke();
            if (invite != null && SessionManager.Instance != null) await SessionManager.Instance.JoinOnlineAsync(invite.sessionCode);
        }

        public void DeclineInvite()
        {
            PendingInvite = null;
            Changed?.Invoke();
        }

        /// <summary>Entra na sala de um amigo que esta no lobby (presenca com codigo).</summary>
        public async Task JoinFriendAsync(Relationship friend)
        {
            var code = JoinableCode(friend);
            if (!string.IsNullOrEmpty(code) && SessionManager.Instance != null) await SessionManager.Instance.JoinOnlineAsync(code);
        }

        private async Task Run(Func<Task> action, string what)
        {
            try
            {
                await action();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Dead Route] Amigos: falha ao {what}: {e.Message}");
                SetStatus($"Não deu para {what}: {e.Message}");
            }
            Changed?.Invoke();
        }

        // ---------- Leitura para a interface ----------

        public static string NameOf(Relationship r)
        {
            var name = r?.Member?.Profile?.Name;
            return string.IsNullOrEmpty(name) ? "(sem nome)" : name;
        }

        public static bool IsOnline(Relationship r)
        {
            var availability = r?.Member?.Presence?.Availability ?? Availability.Unknown;
            return availability == Availability.Online || availability == Availability.Busy || availability == Availability.Away;
        }

        public static FriendActivity ActivityOf(Relationship r)
        {
            try { return r?.Member?.Presence?.GetActivity<FriendActivity>(); }
            catch (Exception) { return null; }
        }

        /// <summary>Codigo da sala do amigo se ele esta esperando no lobby e cabe mais um.</summary>
        public static string JoinableCode(Relationship r)
        {
            if (!IsOnline(r)) return null;
            var activity = ActivityOf(r);
            if (activity == null || string.IsNullOrEmpty(activity.sessionCode)) return null;
            return activity.players < SessionManager.MaxPlayers ? activity.sessionCode : null;
        }

        public static string Describe(Relationship r)
        {
            if (!IsOnline(r)) return "offline";
            var activity = ActivityOf(r);
            return activity == null || string.IsNullOrEmpty(activity.status) ? "online" : activity.status;
        }

        // ---------- Presenca ----------

        private void Update()
        {
            if (!Ready || _presenceBusy || Time.unscaledTime < _nextPresence) return;
            _nextPresence = Time.unscaledTime + PresenceInterval;

            var activity = BuildActivity();
            var key = activity.status + "|" + activity.sessionCode + "|" + activity.players;
            if (key == _lastPresenceKey) return;
            _lastPresenceKey = key;
            _ = PublishPresenceAsync(activity);
        }

        private static FriendActivity BuildActivity()
        {
            var sessions = SessionManager.Instance;
            var nm = NetworkManager.Singleton;
            var activity = new FriendActivity();
            if (sessions == null || !sessions.IsConnected)
            {
                activity.status = "no menu";
                return activity;
            }
            var players = nm != null && nm.IsServer ? nm.ConnectedClientsIds.Count : Player.PlayerHealth.All.Count;
            var inLobby = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == LobbySceneName;
            activity.players = players;
            if (inLobby && !string.IsNullOrEmpty(sessions.SessionCode))
            {
                activity.status = $"na sala ({players}/{SessionManager.MaxPlayers})";
                activity.sessionCode = sessions.SessionCode;
            }
            else
            {
                activity.status = inLobby ? "em sala local" : "jogando";
            }
            return activity;
        }

        private async Task PublishPresenceAsync(FriendActivity activity)
        {
            _presenceBusy = true;
            try
            {
                await FriendsService.Instance.SetPresenceAsync(Availability.Online, activity);
            }
            catch (Exception e)
            {
                _lastPresenceKey = null; // tenta de novo no proximo ciclo
                Debug.LogWarning("[Dead Route] Amigos: falha ao publicar status: " + e.Message);
            }
            _presenceBusy = false;
        }

        private void SetStatus(string status)
        {
            Status = status;
            Changed?.Invoke();
        }
    }
}
