using DeadRoute.Core;
using DeadRoute.Net;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeadRoute.UI
{
    /// <summary>
    /// Menu principal, sala (lobby), opcoes e pausa em UI Toolkit (UXML/USS em Assets/_Project/UI/Menu). Vive na cena
    /// Boot. Mostra a tela certa pelo estado: fora de sala → menu; na sala (cena Lobby) → sala; na fase → botao Menu.
    /// Substitui o lobby de teste em IMGUI.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MenuController : MonoBehaviour
    {
        private const string LobbySceneName = "Lobby";
        private const string Visible = "screen--visible";

        private VisualElement _root;
        private VisualElement _main, _join, _local, _room, _options, _pause, _friends;
        private VisualElement _friendsReturn, _friendList, _inviteBanner;
        private Label _myName, _friendsStatus, _inviteLabel;
        private TextField _nameField, _addFriendField;
        private bool _friendsDirty = true;
        private VisualElement _current;
        private VisualElement _optionsReturn;
        private Button _pauseButton, _readyButton, _startButton, _aimAssistButton, _companionButton;
        private Button _difficultyPrev, _difficultyNext;
        private Label _status, _roomCode, _difficulty, _quality, _music, _sfx;
        private VisualElement _playerList;
        private TextField _codeField, _addressField;
        private float _nextRefresh;
        private int _playerSignature = -1;
        private string _shownStatus;

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _root.pickingMode = PickingMode.Ignore; // o fundo nao bloqueia os joysticks e o HUD
            _root.AddToClassList("menu-document"); // ocupa a tela toda
            var menuRoot = _root.Q<VisualElement>("root");
            if (menuRoot != null) menuRoot.pickingMode = PickingMode.Ignore;

            _main = _root.Q<VisualElement>("mainScreen");
            _join = _root.Q<VisualElement>("joinScreen");
            _local = _root.Q<VisualElement>("localScreen");
            _room = _root.Q<VisualElement>("roomScreen");
            _options = _root.Q<VisualElement>("optionsScreen");
            _pause = _root.Q<VisualElement>("pauseScreen");
            _friends = _root.Q<VisualElement>("friendsScreen");
            _friendList = _root.Q<VisualElement>("friendList");
            _inviteBanner = _root.Q<VisualElement>("inviteBanner");
            _myName = _root.Q<Label>("myNameLabel");
            _friendsStatus = _root.Q<Label>("friendsStatusLabel");
            _inviteLabel = _root.Q<Label>("inviteLabel");
            _nameField = _root.Q<TextField>("nameField");
            _addFriendField = _root.Q<TextField>("addFriendField");
            _nameField.textEdition.placeholder = "Seu novo nome";
            _addFriendField.textEdition.placeholder = "Nome#1234 do amigo";
            _pauseButton = _root.Q<Button>("pauseButton");
            _readyButton = _root.Q<Button>("readyButton");
            _startButton = _root.Q<Button>("startButton");
            _aimAssistButton = _root.Q<Button>("aimAssistButton");
            _companionButton = _root.Q<Button>("companionButton");
            _difficultyPrev = _root.Q<Button>("difficultyPrevButton");
            _difficultyNext = _root.Q<Button>("difficultyNextButton");
            _status = _root.Q<Label>("statusLabel");
            _status.pickingMode = PickingMode.Ignore;
            _roomCode = _root.Q<Label>("roomCodeLabel");
            _difficulty = _root.Q<Label>("difficultyLabel");
            _quality = _root.Q<Label>("qualityLabel");
            _music = _root.Q<Label>("musicLabel");
            _sfx = _root.Q<Label>("sfxLabel");
            _playerList = _root.Q<VisualElement>("playerList");
            _codeField = _root.Q<TextField>("codeField");
            _codeField.textEdition.placeholder = "Código da sala";
            _addressField = _root.Q<TextField>("addressField");

            Click("createRoomButton", () => { Core.GameModes.SpecialsShowcase = false; _ = SessionManager.Instance?.HostOnlineAsync(); });
            Click("joinCodeButton", () => Show(_join));
            Click("localButton", () => Show(_local));
            Click("optionsButton", () => OpenOptions(_main));
            Click("friendsButton", () => OpenFriends(_main));
            Click("inviteButton", () => OpenFriends(_room));
            Click("friendsBackButton", () => Show(_friendsReturn ?? _main));
            Click("renameButton", () => { _ = FriendsManager.Instance?.SetPlayerNameAsync(_nameField.value); });
            Click("addFriendButton", () =>
            {
                _ = FriendsManager.Instance?.AddByNameAsync(_addFriendField.value);
                _addFriendField.value = "";
            });
            Click("inviteAcceptButton", () => { _ = FriendsManager.Instance?.AcceptInviteAsync(); });
            Click("inviteDeclineButton", () => FriendsManager.Instance?.DeclineInvite());
            Click("quitButton", Application.Quit);
            Click("joinConfirmButton", () => { _ = SessionManager.Instance?.JoinOnlineAsync(_codeField.value); });
            Click("joinBackButton", () => Show(_main));
            Click("hostLocalButton", () => { Core.GameModes.SpecialsShowcase = false; SessionManager.Instance?.HostLocal(); });
            // Vitrine: entra sozinho direto na Fase 1, especiais um por vez com o nome na tela.
            Click("specialsButton", () =>
            {
                var session = SessionManager.Instance;
                if (session == null) return;
                Core.GameModes.SpecialsShowcase = true;
                session.AutoStartLevel = true;
                session.HostLocal();
            });
            Click("joinLocalButton", () => SessionManager.Instance?.JoinLocal(_addressField.value));
            Click("localBackButton", () => Show(_main));
            Click("difficultyPrevButton", () => LobbyRoom.Instance?.ServerStepDifficulty(-1));
            Click("difficultyNextButton", () => LobbyRoom.Instance?.ServerStepDifficulty(1));
            Click("readyButton", ToggleReady);
            Click("startButton", () => LobbyRoom.Instance?.ServerStartGame());
            Click("leaveButton", Leave);
            Click("qualityPrevButton", () => StepQuality(-1));
            Click("qualityNextButton", () => StepQuality(1));
            Click("musicDownButton", () => GameSettings.Instance?.SetMusicVolume(GameSettings.Instance.MusicVolume - 0.1f));
            Click("musicUpButton", () => GameSettings.Instance?.SetMusicVolume(GameSettings.Instance.MusicVolume + 0.1f));
            Click("sfxDownButton", () => GameSettings.Instance?.SetSfxVolume(GameSettings.Instance.SfxVolume - 0.1f));
            Click("sfxUpButton", () => GameSettings.Instance?.SetSfxVolume(GameSettings.Instance.SfxVolume + 0.1f));
            Click("aimAssistButton", () => GameSettings.Instance?.SetAimAssist(!GameSettings.Instance.AimAssist));
            Click("companionButton", () => GameSettings.Instance?.SetCompanion(!GameSettings.Instance.Companion));
            Click("optionsBackButton", () => Show(_optionsReturn ?? _main));
            Click("pauseButton", () => Show(_current == _pause ? null : _pause));
            Click("resumeButton", () => Show(null));
            Click("pauseOptionsButton", () => OpenOptions(_pause));
            Click("pauseLeaveButton", Leave);

            Show(_main);
        }

        // Start: o GameSettings (mesma cena) ja passou pelo Awake.
        private void Start()
        {
            if (GameSettings.Instance != null) GameSettings.Instance.Changed += RefreshOptions;
            RefreshOptions();
            if (FriendsManager.Instance != null) FriendsManager.Instance.Changed += OnFriendsChanged;
        }

        private void OnDestroy()
        {
            if (GameSettings.Instance != null) GameSettings.Instance.Changed -= RefreshOptions;
            if (FriendsManager.Instance != null) FriendsManager.Instance.Changed -= OnFriendsChanged;
        }

        private void Click(string name, System.Action action)
        {
            var button = _root.Q<Button>(name);
            if (button == null) return;
            button.clicked += () => DeadRoute.Audio.GameAudio.PlayUi();
            button.clicked += action;
        }

        private void Show(VisualElement screen)
        {
            foreach (var s in new[] { _main, _join, _local, _room, _options, _pause, _friends }) s.RemoveFromClassList(Visible);
            _current = screen;
            screen?.AddToClassList(Visible);
        }

        private void OpenFriends(VisualElement returnTo)
        {
            _friendsReturn = returnTo;
            _friendsDirty = true;
            Show(_friends);
        }

        private void OnFriendsChanged() => _friendsDirty = true;

        private void OpenOptions(VisualElement returnTo)
        {
            _optionsReturn = returnTo;
            RefreshOptions();
            Show(_options);
        }

        private void Update()
        {
            var sessions = SessionManager.Instance;
            var nm = NetworkManager.Singleton;
            var connected = sessions != null && sessions.IsConnected;
            var inLobby = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == LobbySceneName;

            if (!connected)
            {
                if (_current == null || _current == _room || _current == _pause) Show(_main);
            }
            else if (inLobby)
            {
                if (_current != _room && _current != _options && _current != _friends) Show(_room);
            }
            else if (_current != null && _current != _pause && _current != _options)
            {
                Show(null); // dentro da fase: só o botao Menu
            }

            var inGame = connected && !inLobby;
            // Menu aberto por cima da partida: controles de toque somem (senao pegam o toque do menu).
            MobileControls.SetMenuOpen(_current != null);
            _pauseButton.EnableInClassList("hidden", !inGame);
            _root.Q<VisualElement>("root").EnableInClassList("menu-root--in-game", inGame && _current == null);

            var status = sessions != null ? sessions.Status : string.Empty;
            if (status != _shownStatus)
            {
                _shownStatus = status;
                _status.text = status;
            }
            _status.EnableInClassList("hidden", inGame);

            var friends = FriendsManager.Instance;
            var invite = friends != null ? friends.PendingInvite : null;
            _inviteBanner.EnableInClassList("hidden", invite == null || connected);
            if (invite != null) _inviteLabel.text = invite.fromName + " te convidou para a sala";
            if (_current == _friends && _friendsDirty) RefreshFriends(friends, sessions);

            if (_current == _room && Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.3f;
                RefreshRoom(sessions, nm);
            }
        }

        private void RefreshRoom(SessionManager sessions, NetworkManager nm)
        {
            var code = sessions != null ? sessions.SessionCode : null;
            _roomCode.text = string.IsNullOrEmpty(code) ? "Sala local" : "Código: " + code;

            var room = LobbyRoom.Instance;
            _difficulty.text = room != null ? room.DifficultyName : "-";
            var isHost = nm != null && nm.IsServer;
            _startButton.EnableInClassList("hidden", !isHost);
            _root.Q<Button>("inviteButton").EnableInClassList("hidden", string.IsNullOrEmpty(code));
            _difficultyPrev.SetEnabled(isHost);
            _difficultyNext.SetEnabled(isHost);

            var local = PlayerController.Local;
            var profile = local != null ? local.GetComponent<PlayerProfile>() : null;
            _readyButton.text = profile != null && profile.IsReady ? "Pronto! (cancelar)" : "Estou pronto";
            _startButton.text = LobbyRoom.AllReady() ? "Começar" : "Começar mesmo assim";

            // Lista de jogadores: só reconstroi quando muda (quantidade ou prontos).
            var players = PlayerHealth.All;
            var signature = players.Count * 100;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i].TryGetComponent<PlayerProfile>(out var p) && p.IsReady) signature += 1 << i;
            }
            if (signature == _playerSignature) return;
            _playerSignature = signature;
            _playerList.Clear();
            for (var i = 0; i < players.Count; i++)
            {
                var ready = players[i].TryGetComponent<PlayerProfile>(out var p) && p.IsReady;
                var entry = new Label($"Jogador {players[i].OwnerClientId + 1}{(players[i].IsOwner ? " (você)" : "")} - {(ready ? "pronto" : "esperando")}");
                entry.AddToClassList("player-entry");
                entry.EnableInClassList("player-entry--ready", ready);
                _playerList.Add(entry);
            }
        }

        private void RefreshFriends(FriendsManager friends, SessionManager sessions)
        {
            _friendsDirty = false;
            _friendList.Clear();
            if (friends == null)
            {
                _myName.text = "";
                _friendsStatus.text = "Amigos indisponíveis";
                return;
            }
            _myName.text = string.IsNullOrEmpty(friends.PlayerName) ? "" : "Seu nome: " + friends.PlayerName;
            _friendsStatus.text = friends.Status;
            if (!friends.Ready) return;

            var myCode = sessions != null ? sessions.SessionCode : null;

            if (friends.Incoming.Count > 0) Section("Pedidos recebidos");
            foreach (var request in friends.Incoming)
            {
                var r = request;
                var row = Row(FriendsManager.NameOf(r), "quer ser seu amigo", false);
                Action(row, "Aceitar", () => friends.AcceptAsync(r), true);
                Action(row, "Recusar", () => friends.DeclineAsync(r), false);
            }

            Section(friends.Friends.Count == 0 ? "Nenhum amigo ainda" : "Amigos");
            // Online primeiro.
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var friend in friends.Friends)
                {
                    var f = friend;
                    var online = FriendsManager.IsOnline(f);
                    if (online != (pass == 0)) continue;
                    var row = Row(FriendsManager.NameOf(f), FriendsManager.Describe(f), online);
                    var theirCode = FriendsManager.ActivityOf(f)?.sessionCode;
                    if (!string.IsNullOrEmpty(myCode) && theirCode == myCode) { /* já está na sala */ }
                    else if (!string.IsNullOrEmpty(myCode) && online) Action(row, "Convidar", () => friends.InviteAsync(f), true);
                    else if (string.IsNullOrEmpty(myCode) && FriendsManager.JoinableCode(f) != null) Action(row, "Entrar", () => friends.JoinFriendAsync(f), true);
                    Action(row, "Remover", () => friends.RemoveAsync(f), false);
                }
            }

            if (friends.Outgoing.Count > 0) Section("Pedidos enviados");
            foreach (var request in friends.Outgoing)
            {
                var r = request;
                var row = Row(FriendsManager.NameOf(r), "aguardando", false);
                Action(row, "Cancelar", () => friends.CancelRequestAsync(r), false);
            }
        }

        private void Section(string text)
        {
            var label = new Label(text);
            label.AddToClassList("friend-section");
            _friendList.Add(label);
        }

        private VisualElement Row(string name, string status, bool online)
        {
            var row = new VisualElement();
            row.AddToClassList("friend-row");
            var info = new VisualElement();
            info.AddToClassList("friend-info");
            var nameLabel = new Label(name);
            nameLabel.AddToClassList("friend-name");
            var statusLabel = new Label(status);
            statusLabel.AddToClassList("friend-status");
            statusLabel.EnableInClassList("friend-status--online", online);
            info.Add(nameLabel);
            info.Add(statusLabel);
            row.Add(info);
            _friendList.Add(row);
            return row;
        }

        private static void Action(VisualElement row, string text, System.Func<System.Threading.Tasks.Task> action, bool primary)
        {
            var button = new Button(() =>
            {
                DeadRoute.Audio.GameAudio.PlayUi();
                _ = action();
            }) { text = text };
            button.AddToClassList("menu-button");
            button.AddToClassList("friend-action");
            if (primary) button.AddToClassList("menu-button--primary");
            row.Add(button);
        }

        private void ToggleReady()
        {
            var local = PlayerController.Local;
            if (local != null && local.TryGetComponent<PlayerProfile>(out var profile)) profile.SetReady(!profile.IsReady);
        }

        private void Leave()
        {
            Core.GameModes.SpecialsShowcase = false;
            Show(_main);
            _ = SessionManager.Instance?.LeaveAsync();
        }

        private void StepQuality(int step)
        {
            var settings = GameSettings.Instance;
            if (settings == null) return;
            // Ordem: Automatico (-1), Baixo, Medio, Alto.
            var next = settings.QualityChoice + step;
            if (next > 2) next = GameSettings.Auto;
            if (next < GameSettings.Auto) next = 2;
            settings.SetQuality(next);
        }

        private void RefreshOptions()
        {
            var settings = GameSettings.Instance;
            if (settings == null || _quality == null) return;
            _quality.text = settings.QualityChoice == GameSettings.Auto
                ? $"Automático ({GameSettings.TierLabel(settings.ActiveTier)})"
                : GameSettings.TierLabel(settings.QualityChoice);
            _music.text = Mathf.RoundToInt(settings.MusicVolume * 100f) + "%";
            _sfx.text = Mathf.RoundToInt(settings.SfxVolume * 100f) + "%";
            _aimAssistButton.text = settings.AimAssist ? "Ligada" : "Desligada";
            if (_companionButton != null) _companionButton.text = settings.Companion ? "Ligado" : "Desligado";
        }
    }
}
