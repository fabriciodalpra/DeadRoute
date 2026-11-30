using DeadRoute.AI;
using DeadRoute.Core;
using DeadRoute.Data;
using DeadRoute.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadRoute.Audio
{
    public enum AudioBus : byte { Weapons, Zombies, Ambient, Ui, Voice }

    /// <summary>
    /// Audio do jogo (cena Boot, persistente). Canais em codigo no lugar de um AudioMixer (a Unity nao cria mixer
    /// por script): volume = opcao do jogador x canal (<see cref="AudioData"/>), com ducking de musica e ambiente.
    /// Efeitos 3D por vozes reaproveitadas (sem alocar), ouvinte na altura do personagem local, vento de fundo,
    /// gemidos de zumbis por perto e musica em camadas que segue a intensidade vista por este aparelho
    /// (zumbis perto, aviso de horda, chefe vivo). Tudo é apresentacao local: o host nao decide nada aqui.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [SerializeField] private AudioData data;

        public static GameAudio Instance { get; private set; }

        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioSource _ui, _ambient;
        private readonly AudioSource[] _music = new AudioSource[ProceduralMusic.LayerCount];
        private readonly float[] _layerVolume = new float[ProceduralMusic.LayerCount];
        private readonly float[] _lastPlayed = new float[ProceduralSfx.KindCount];
        private Transform _listener;
        private float _duckUntil;
        private float _duck;
        private float _hordeBoostUntil;
        private float _nextGroanCheck;
        private float _nextIntensityCheck;
        private int _nearbyZombies;
        private PlayerHealth _tracked;
        private float _trackedHealth;
        private LifeState _trackedState;
        private float _nextHurt;

        public float LayerVolume(ProceduralMusic.Layer layer) => _layerVolume[(int)layer];
        public int NearbyZombies => _nearbyZombies;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            if (data == null) data = ScriptableObject.CreateInstance<AudioData>();

            var listener = new GameObject("Listener");
            listener.transform.SetParent(transform, false);
            listener.AddComponent<AudioListener>();
            _listener = listener.transform;

            _voices = new AudioSource[data.Voices];
            for (var i = 0; i < _voices.Length; i++)
            {
                var voice = new GameObject("Voice" + i).AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = data.MinDistance;
                voice.maxDistance = data.MaxDistance;
                voice.dopplerLevel = 0f;
                _voices[i] = voice;
            }

            _ui = Source2D("Ui", null, false);
            _ambient = Source2D("Ambient", ProceduralSfx.Get(ProceduralSfx.Kind.Ambient), true);

            // Sem placa de som nos bots de teste (batchmode): nao gera a musica.
            if (!Application.isBatchMode)
            {
                var start = AudioSettings.dspTime + 0.2;
                for (var i = 0; i < _music.Length; i++)
                {
                    _music[i] = Source2D("Music" + (ProceduralMusic.Layer)i, ProceduralMusic.Build((ProceduralMusic.Layer)i), true);
                    _music[i].volume = 0f;
                    _music[i].PlayScheduled(start); // todas juntas: as camadas ficam no mesmo compasso
                }
                _ambient.Play();
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            HordeTrigger.HordeIncoming += OnHordeIncoming;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            HordeTrigger.HordeIncoming -= OnHordeIncoming;
        }

        private AudioSource Source2D(string name, AudioClip clip, bool loop)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop;
            source.clip = clip;
            return source;
        }

        // Um ouvinte só: desliga os das cameras das cenas (o nosso fica na altura do personagem).
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var other in root.GetComponentsInChildren<AudioListener>(true))
                {
                    if (other.transform != _listener) other.enabled = false;
                }
            }
        }

        private void OnHordeIncoming()
        {
            _hordeBoostUntil = Time.time + data.HordeBoostSeconds;
            Duck();
        }

        // ---------- API ----------

        /// <summary>Volume final de um canal (opcao do jogador x canal). Para fontes proprias (avisos de especiais).</summary>
        public static float Volume(AudioBus bus)
        {
            var instance = Instance;
            if (instance == null) return 1f;
            var settings = GameSettings.Instance;
            var sfx = settings != null ? settings.SfxVolume : 1f;
            var d = instance.data;
            var channel = bus switch
            {
                AudioBus.Weapons => d.WeaponsVolume,
                AudioBus.Zombies => d.ZombiesVolume,
                AudioBus.Ambient => d.AmbientVolume * (1f - instance._duck),
                AudioBus.Ui => d.UiVolume,
                _ => d.VoiceVolume,
            };
            return channel * sfx;
        }

        public static void Play(ProceduralSfx.Kind kind, Vector3 position, float volume = 1f)
        {
            if (Instance != null) Instance.PlayClip(ProceduralSfx.Get(kind), BusOf(kind), position, volume, (int)kind);
        }

        /// <summary>Clip real (quando houver) com o mesmo roteamento.</summary>
        public static void Play(AudioClip clip, AudioBus bus, Vector3 position, float volume = 1f)
        {
            if (Instance != null && clip != null) Instance.PlayClip(clip, bus, position, volume, -1);
        }

        public static void PlayUi(ProceduralSfx.Kind kind = ProceduralSfx.Kind.UiClick)
        {
            var instance = Instance;
            if (instance == null) return;
            instance._ui.PlayOneShot(ProceduralSfx.Get(kind), Volume(AudioBus.Ui));
        }

        /// <summary>Abaixa musica e ambiente por um instante (explosao, horda).</summary>
        public static void Duck()
        {
            if (Instance != null) Instance._duckUntil = Time.time + Instance.data.DuckSeconds;
        }

        public static AudioBus BusOf(ProceduralSfx.Kind kind) => kind switch
        {
            <= ProceduralSfx.Kind.Horde => AudioBus.Zombies,
            ProceduralSfx.Kind.ZombieDeath or ProceduralSfx.Kind.Groan => AudioBus.Zombies,
            ProceduralSfx.Kind.PlayerHurt or ProceduralSfx.Kind.Downed => AudioBus.Voice,
            ProceduralSfx.Kind.UiClick or ProceduralSfx.Kind.Pickup or ProceduralSfx.Kind.Revive => AudioBus.Ui,
            ProceduralSfx.Kind.Ambient => AudioBus.Ambient,
            _ => AudioBus.Weapons,
        };

        private void PlayClip(AudioClip clip, AudioBus bus, Vector3 position, float volume, int kindIndex)
        {
            if (kindIndex >= 0 && bus == AudioBus.Zombies)
            {
                if (Time.time - _lastPlayed[kindIndex] < data.ZombieRepeatSeconds) return;
                _lastPlayed[kindIndex] = Time.time;
            }

            var final = Volume(bus) * volume;
            if (final <= 0.001f) return;
            // Longe demais para ouvir: nao gasta voz.
            var maxSqr = data.MaxDistance * data.MaxDistance;
            if ((position - _listener.position).sqrMagnitude > maxSqr) return;

            var voice = NextVoice();
            voice.transform.position = position;
            voice.clip = clip;
            voice.volume = final;
            voice.pitch = 1f + Random.Range(-data.PitchVariation, data.PitchVariation);
            voice.Play();
        }

        private AudioSource NextVoice()
        {
            for (var i = 0; i < _voices.Length; i++)
            {
                var index = (_nextVoice + i) % _voices.Length;
                if (_voices[index].isPlaying) continue;
                _nextVoice = (index + 1) % _voices.Length;
                return _voices[index];
            }
            // Todas ocupadas: rouba a proxima da fila (a mais antiga, em media).
            var stolen = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            return stolen;
        }

        // ---------- Quadro a quadro ----------

        private void LateUpdate()
        {
            var local = PlayerController.Local;
            var cam = Camera.main;
            if (local != null)
            {
                _listener.position = local.transform.position + Vector3.up * data.ListenerHeight;
            }
            else if (cam != null)
            {
                _listener.position = cam.transform.position;
            }
            // Gira com a camera (esquerda/direita da tela = esquerda/direita do som).
            if (cam != null) _listener.rotation = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);

            _duck = Mathf.MoveTowards(_duck, Time.time < _duckUntil ? data.DuckAmount : 0f, Time.deltaTime * 2f);
            _ambient.volume = Volume(AudioBus.Ambient);

            TrackLocalPlayer(local);
            Groans(local);
            Music(local);
        }

        private void TrackLocalPlayer(PlayerController local)
        {
            var health = local != null ? local.GetComponent<PlayerHealth>() : null;
            if (health != _tracked)
            {
                _tracked = health;
                if (health != null)
                {
                    _trackedHealth = health.Health;
                    _trackedState = health.State;
                }
                return;
            }
            if (health == null) return;

            var position = health.transform.position;
            if (health.Health < _trackedHealth - 2f && Time.time >= _nextHurt && health.State == LifeState.Alive)
            {
                _nextHurt = Time.time + 0.4f;
                Play(ProceduralSfx.Kind.PlayerHurt, position);
            }
            if (health.State != _trackedState)
            {
                if (health.State == LifeState.Downed) Play(ProceduralSfx.Kind.Downed, position);
                else if (_trackedState == LifeState.Downed && health.State == LifeState.Alive) PlayUi(ProceduralSfx.Kind.Revive);
            }
            _trackedHealth = health.Health;
            _trackedState = health.State;
        }

        private void Groans(PlayerController local)
        {
            if (local == null || Time.time < _nextGroanCheck) return;
            _nextGroanCheck = Time.time + data.GroanInterval;
            var zombies = ZombieAgent.Active;
            if (zombies.Count == 0 || Random.value > data.GroanChance) return;
            var zombie = zombies[Random.Range(0, zombies.Count)];
            if (zombie == null || zombie.IsDead) return;
            var position = zombie.transform.position;
            if ((position - local.transform.position).sqrMagnitude > data.GroanRange * data.GroanRange) return;
            Play(ProceduralSfx.Kind.Groan, position, 0.6f);
        }

        private void Music(PlayerController local)
        {
            if (_music[0] == null) return;

            if (Time.time >= _nextIntensityCheck)
            {
                _nextIntensityCheck = Time.time + 0.25f;
                _nearbyZombies = 0;
                if (local != null)
                {
                    var origin = local.transform.position;
                    var radiusSqr = data.IntensityRadius * data.IntensityRadius;
                    var zombies = ZombieAgent.Active;
                    for (var i = 0; i < zombies.Count; i++)
                    {
                        var zombie = zombies[i];
                        if (zombie != null && !zombie.IsDead && (zombie.transform.position - origin).sqrMagnitude <= radiusSqr) _nearbyZombies++;
                    }
                }
            }

            var inGame = local != null;
            var boss = ExecutionerAbility.Active.Count > 0;
            var horde = Time.time < _hordeBoostUntil;
            var tension = inGame ? Mathf.Clamp01((float)_nearbyZombies / data.TensionZombies) : 0f;
            var action = inGame ? Mathf.Clamp01((float)(_nearbyZombies - data.TensionZombies) / Mathf.Max(1, data.ActionZombies - data.TensionZombies)) : 0f;
            if (horde) action = Mathf.Max(action, 0.8f);
            if (boss) action = 1f;

            SetLayer(ProceduralMusic.Layer.Calm, 1f - action * 0.6f);
            SetLayer(ProceduralMusic.Layer.Tension, Mathf.Max(tension, action));
            SetLayer(ProceduralMusic.Layer.Action, action);
            SetLayer(ProceduralMusic.Layer.Boss, boss ? 1f : 0f);

            var settings = GameSettings.Instance;
            var master = (settings != null ? settings.MusicVolume : 0.8f) * data.MusicVolume * (1f - _duck);
            for (var i = 0; i < _music.Length; i++) _music[i].volume = _layerVolume[i] * master;
        }

        private void SetLayer(ProceduralMusic.Layer layer, float target)
        {
            var i = (int)layer;
            _layerVolume[i] = Mathf.MoveTowards(_layerVolume[i], target, data.LayerFadeSpeed * Time.deltaTime);
        }
    }
}
