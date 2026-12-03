using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace DeadRoute.Net
{
    /// <summary>
    /// Cria e entra em salas de ate 4 jogadores.
    /// Online: Unity Multiplayer Services (Sessions + Relay), entra por codigo, funciona em 4G/Wi-Fi.
    /// Local: IP direto, para testar no editor/LAN sem precisar dos servicos da Unity.
    /// O host roda a simulacao; os clientes mandam input.
    /// </summary>
    public class SessionManager : MonoBehaviour
    {
        public const int MaxPlayers = 4;
        public const ushort DefaultPort = 7777;

        [Tooltip("Primeira fase carregada pelo host quando a sala abre (os clientes acompanham).")]
        [SerializeField] private string firstLevelScene = "Fase1_BairroPerdido";
        [Tooltip("Cena de espera sem rede (lobby provisorio) para onde volta ao sair.")]
        [SerializeField] private string lobbyScene = "Lobby";

        public static SessionManager Instance { get; private set; }

        public ISession CurrentSession { get; private set; }
        public string Status { get; private set; } = "Desconectado";
        public bool Busy { get; private set; }

        public string SessionCode => CurrentSession?.Code;
        /// <summary>
        /// Comeca a fase assim que a sala abre (testes automaticos: -dr-host). Sem isso o host espera no lobby e
        /// comeca pelo botao "Comecar" (<see cref="LobbyRoom"/>).
        /// </summary>
        public bool AutoStartLevel { get; set; }

        /// <summary>Fase que o host carrega ao abrir a sala (testes podem trocar antes de abrir).</summary>
        public string FirstLevelScene { get => firstLevelScene; set => firstLevelScene = value; }
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        public event Action<string> StatusChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Testes: -dr-level <cena> escolhe a fase inicial (ex.: Greybox_Test, o parque de testes).
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-dr-level") firstLevelScene = args[i + 1];
            }

            // Celular: tela nao apaga durante a partida. O limite de fps fica no GameSettings (perfil de qualidade).
            if (Application.isMobilePlatform) Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void Start()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.OnClientDisconnectCallback += OnClientDisconnect;
            nm.OnServerStarted += OnServerStarted;

            // Garante que o prefab do jogador esta registrado em todos os aparelhos.
            var playerPrefab = nm.NetworkConfig.PlayerPrefab;
            if (playerPrefab != null && !nm.NetworkConfig.Prefabs.Contains(playerPrefab))
            {
                nm.AddNetworkPrefab(playerPrefab);
            }
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnect;
                if (NetworkManager.Singleton.SceneManager != null) NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            }
        }

        // ---------- Online (Sessions + Relay) ----------

        public async Task<string> HostOnlineAsync()
        {
            if (Busy || IsConnected) return null;
            Busy = true;
            try
            {
                SetStatus("Conectando aos servicos...");
                await EnsureServicesAsync();

                var options = new SessionOptions
                {
                    MaxPlayers = MaxPlayers,
                    IsPrivate = false,
                }.WithRelayNetwork();

                CurrentSession = await MultiplayerService.Instance.CreateSessionAsync(options);
                SetStatus($"Sala criada. Codigo: {CurrentSession.Code}");
                return CurrentSession.Code;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                SetStatus("Erro ao criar sala: " + e.Message);
                return null;
            }
            finally
            {
                Busy = false;
            }
        }

        public async Task<bool> JoinOnlineAsync(string code)
        {
            if (Busy || string.IsNullOrWhiteSpace(code)) return false;
            if (IsConnected)
            {
                SetStatus("Saia da sala atual antes de entrar em outra");
                return false;
            }
            Busy = true;
            try
            {
                SetStatus("Conectando aos servicos...");
                await EnsureServicesAsync();

                CurrentSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                SetStatus($"Na sala {CurrentSession.Code}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                SetStatus("Erro ao entrar: " + e.Message);
                return false;
            }
            finally
            {
                Busy = false;
            }
        }

        /// <summary>
        /// Perfil de login (-dr-profile nome): contas anonimas diferentes no mesmo computador (testes com 2+ jogadores
        /// online: editor + build). Sem o argumento, o perfil padrao do aparelho.
        /// </summary>
        private static string AuthProfile()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-dr-profile") return args[i + 1];
            }
            return null;
        }

        private static Task _servicesTask;

        /// <summary>
        /// Inicializa os servicos da Unity e faz login anonimo (sala online, amigos). Chamadas ao mesmo tempo
        /// esperam o mesmo login; se falhou, a proxima tenta de novo.
        /// </summary>
        public static Task EnsureServicesAsync()
        {
            if (_servicesTask == null || _servicesTask.IsFaulted || _servicesTask.IsCanceled) _servicesTask = EnsureServicesCoreAsync();
            return _servicesTask;
        }

        private static async Task EnsureServicesCoreAsync()
        {
            // Sem Project ID os servicos online falham com uma excecao generica; avisa de forma clara.
            if (string.IsNullOrEmpty(Application.cloudProjectId))
            {
                throw new InvalidOperationException(
                    "projeto nao vinculado ao Unity Cloud (Project Settings > Services). Use os botoes de Local.");
            }

            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                var profile = AuthProfile();
                if (!string.IsNullOrEmpty(profile)) options.SetProfile(profile);
                await UnityServices.InitializeAsync(options);
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        // ---------- Local (IP direto) ----------

        public bool HostLocal(ushort port = DefaultPort)
        {
            if (!ConfigureTransport("127.0.0.1", port, "0.0.0.0")) return false;
            var ok = NetworkManager.Singleton.StartHost();
            SetStatus(ok ? $"Host local na porta {port}" : "Falha ao iniciar host local");
            return ok;
        }

        public bool JoinLocal(string address, ushort port = DefaultPort)
        {
            if (string.IsNullOrWhiteSpace(address)) address = "127.0.0.1";
            if (!ConfigureTransport(address.Trim(), port, null)) return false;
            var ok = NetworkManager.Singleton.StartClient();
            SetStatus(ok ? $"Conectando a {address}:{port}..." : "Falha ao conectar");
            return ok;
        }

        private bool ConfigureTransport(string address, ushort port, string listen)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                SetStatus("NetworkManager nao encontrado na cena");
                return false;
            }

            if (nm.NetworkConfig.NetworkTransport is not UnityTransport utp)
            {
                SetStatus("UnityTransport nao configurado no NetworkManager");
                return false;
            }

            utp.SetConnectionData(address, port, listen);
            return true;
        }

        // ---------- Sair ----------

        public async Task LeaveAsync()
        {
            try
            {
                if (CurrentSession != null)
                {
                    await CurrentSession.LeaveAsync();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Dead Route] Erro ao sair da sessao: " + e.Message);
            }
            finally
            {
                CurrentSession = null;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                {
                    NetworkManager.Singleton.Shutdown();
                }
                SetStatus("Desconectado");
                ReturnToLobby();
            }
        }

        private void OnServerStarted()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.SceneManager != null)
            {
                nm.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
                nm.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            }
            // Carregar cena dentro do proprio OnServerStarted pode quebrar o NetworkSceneManager (ainda inicializando):
            // espera um quadro.
            if (AutoStartLevel) StartCoroutine(StartGameNextFrame());
        }

        private System.Collections.IEnumerator StartGameNextFrame()
        {
            yield return null;
            StartGame();
        }

        /// <summary>
        /// Rede de seguranca do host: depois de cada troca de cena, todo cliente conectado precisa ter jogador.
        /// Visto em teste: alguem entrando durante o carregamento da fase fazia o jogador do host sumir.
        /// </summary>
        private void OnLoadEventCompleted(string sceneName, UnityEngine.SceneManagement.LoadSceneMode mode,
            System.Collections.Generic.List<ulong> completed, System.Collections.Generic.List<ulong> timedOut) => EnsurePlayers();

        private float _nextPlayerCheck;

        private void Update()
        {
            if (Time.unscaledTime < _nextPlayerCheck) return;
            _nextPlayerCheck = Time.unscaledTime + 2f;
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsServer && nm.IsListening) EnsurePlayers();
        }

        private void EnsurePlayers()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            var prefab = nm.NetworkConfig.PlayerPrefab;
            if (prefab == null) return;
            foreach (var clientId in nm.ConnectedClientsIds)
            {
                if (!nm.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject != null) continue;
                Debug.LogWarning($"[Dead Route] Jogador do cliente {clientId} sumiu na troca de cena; criando de novo.");
                var instance = Instantiate(prefab);
                instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, destroyWithScene: false);
            }
            EnsureCompanion(nm, prefab);
        }

        /// <summary>
        /// Bot ajudante: jogando sozinho numa fase (opcao ligada), o host ganha um jogador controlado pela IA; some
        /// quando entra outro humano. Vive só na fase (some na troca de cena e volta na proxima checagem).
        /// </summary>
        private void EnsureCompanion(NetworkManager nm, GameObject prefab)
        {
            var inLevel = Level.LevelFlow.Instance != null && Level.LevelFlow.Instance.IsSpawned;
            var settings = Core.GameSettings.Instance;
            var wanted = inLevel && nm.ConnectedClientsIds.Count == 1 && (settings == null || settings.Companion)
                         && !Core.GameModes.SpecialsShowcase ? 1 : 0;
            Player.PlayerHealth existing = null;
            var players = Player.PlayerHealth.All;
            for (var i = 0; i < players.Count; i++) if (players[i] != null && players[i].IsCompanion) { existing = players[i]; break; }
            if (wanted == 0 && existing != null)
            {
                existing.NetworkObject.Despawn();
                Debug.Log("[Dead Route] Bot ajudante saiu (entrou outro jogador ou opcao desligada).");
            }
            else if (wanted == 1 && existing == null)
            {
                var instance = Instantiate(prefab);
                instance.GetComponent<Player.PlayerHealth>().ServerMakeCompanion(1);
                instance.GetComponent<NetworkObject>().SpawnWithOwnership(NetworkManager.ServerClientId, destroyWithScene: true);
                Debug.Log("[Dead Route] Bot ajudante entrou.");
            }
        }

        /// <summary>Host: carrega a primeira fase para todos.</summary>
        public void StartGame()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.SceneManager == null) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == firstLevelScene) return;
            nm.SceneManager.LoadScene(firstLevelScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
        }

        private void ReturnToLobby()
        {
            if (string.IsNullOrEmpty(lobbyScene)) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != lobbyScene)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(lobbyScene);
            }
        }

        private void OnClientDisconnect(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            // Este aparelho caiu ou o host fechou a sala.
            if (!nm.IsServer && clientId == nm.LocalClientId)
            {
                CurrentSession = null;
                SetStatus("Conexao com o host perdida");
                ReturnToLobby();
            }
        }

        private void SetStatus(string status)
        {
            Status = status;
            StatusChanged?.Invoke(status);
            Debug.Log("[Dead Route] " + status);
        }
    }
}
