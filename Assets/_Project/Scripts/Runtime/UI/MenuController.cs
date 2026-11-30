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
        private VisualElement _main, _join, _local, _room, _options, _pause;
        private VisualElement _current;
        private VisualElement _optionsReturn;
        private Button _pauseButton, _readyButton, _startButton, _aimAssistButton;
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
            _pauseButton = _root.Q<Button>("pauseButton");
            _readyButton = _root.Q<Button>("readyButton");
            _startButton = _root.Q<Button>("startButton");
            _aimAssistButton = _root.Q<Button>("aimAssistButton");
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
            _addressField = _root.Q<TextField>("addressField");

            Click("createRoomButton", () => { _ = SessionManager.Instance?.HostOnlineAsync(); });
            Click("joinCodeButton", () => Show(_join));
            Click("localButton", () => Show(_local));
            Click("optionsButton", () => OpenOptions(_main));
            Click("quitButton", Application.Quit);
            Click("joinConfirmButton", () => { _ = SessionManager.Instance?.JoinOnlineAsync(_codeField.value); });
            Click("joinBackButton", () => Show(_main));
            Click("hostLocalButton", () => SessionManager.Instance?.HostLocal());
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
        }

        private void OnDestroy()
        {
            if (GameSettings.Instance != null) GameSettings.Instance.Changed -= RefreshOptions;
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
            foreach (var s in new[] { _main, _join, _local, _room, _options, _pause }) s.RemoveFromClassList(Visible);
            _current = screen;
            screen?.AddToClassList(Visible);
        }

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
                if (_current != _room && _current != _options) Show(_room);
            }
            else if (_current != null && _current != _pause && _current != _options)
            {
                Show(null); // dentro da fase: só o botao Menu
            }

            var inGame = connected && !inLobby;
            _pauseButton.EnableInClassList("hidden", !inGame);
            _root.Q<VisualElement>("root").EnableInClassList("menu-root--in-game", inGame && _current == null);

            var status = sessions != null ? sessions.Status : string.Empty;
            if (status != _shownStatus)
            {
                _shownStatus = status;
                _status.text = status;
            }
            _status.EnableInClassList("hidden", inGame);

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

        private void ToggleReady()
        {
            var local = PlayerController.Local;
            if (local != null && local.TryGetComponent<PlayerProfile>(out var profile)) profile.SetReady(!profile.IsReady);
        }

        private void Leave()
        {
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
        }
    }
}
