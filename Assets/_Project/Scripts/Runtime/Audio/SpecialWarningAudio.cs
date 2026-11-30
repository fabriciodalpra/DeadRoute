using DeadRoute.AI;
using UnityEngine;

namespace DeadRoute.Audio
{
    /// <summary>
    /// Som de aviso 3D do especial: toca de tempos em tempos enquanto vivo (ouve antes de ver) e mais alto no
    /// telegraph. Só apresentacao; roda em todos os aparelhos. O ouvinte fica no jogador (GDD seção 13).
    /// </summary>
    [RequireComponent(typeof(ZombieAgent))]
    public class SpecialWarningAudio : MonoBehaviour
    {
        [SerializeField] private ProceduralSfx.Kind kind;
        [SerializeField] private Vector2 intervalSeconds = new(4f, 7f);
        [Min(1f)] [SerializeField] private float maxDistance = 32f;

        private AudioSource _source;
        private ZombieAgent _zombie;
        private SpecialAbility _ability;
        private float _nextPlay;
        private bool _wasTelegraphing;

        private void Awake()
        {
            _zombie = GetComponent<ZombieAgent>();
            TryGetComponent(out _ability);
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 3f;
            _source.maxDistance = maxDistance;
            _source.clip = ProceduralSfx.Get(kind);
        }

        private void OnEnable() => _nextPlay = Time.time + Random.Range(0.5f, intervalSeconds.y);

        private void Update()
        {
            if (_zombie.IsDead) return;

            var telegraph = _ability != null && _ability.IsTelegraphing;
            if (telegraph && !_wasTelegraphing)
            {
                _source.pitch = 1.15f;
                _source.volume = GameAudio.Volume(AudioBus.Zombies);
                _source.Play();
            }
            _wasTelegraphing = telegraph;

            if (Time.time < _nextPlay) return;
            _nextPlay = Time.time + Random.Range(intervalSeconds.x, intervalSeconds.y);
            _source.pitch = Random.Range(0.92f, 1.05f);
            _source.volume = 0.7f * GameAudio.Volume(AudioBus.Zombies);
            _source.Play();
        }
    }
}
