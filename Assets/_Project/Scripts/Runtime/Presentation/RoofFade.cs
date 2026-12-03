using DeadRoute.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadRoute.Presentation
{
    /// <summary>
    /// Teto/cobertura que o jogador atravessa por baixo (cobertura das bombas do posto): enquanto o jogador local
    /// estiver na area, o teto some (fica só a sombra) para a camera de cima ver o personagem. Só visual, local.
    /// </summary>
    public class RoofFade : MonoBehaviour
    {
        [Tooltip("Area (XZ, mundo) em que o teto some; vazio = limites dos renderers + margem.")]
        [SerializeField] private float margin = 1.5f;

        private Renderer[] _renderers;
        private Bounds _area;
        private bool _hidden;
        private float _nextCheck;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            if (_renderers.Length == 0) { enabled = false; return; }
            _area = _renderers[0].bounds;
            for (var i = 1; i < _renderers.Length; i++) _area.Encapsulate(_renderers[i].bounds);
            _area.Expand(new Vector3(margin * 2f, 0f, margin * 2f));
        }

        private void Update()
        {
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.15f;
            var local = PlayerController.Local;
            var inside = false;
            if (local != null)
            {
                var p = local.transform.position;
                inside = p.x > _area.min.x && p.x < _area.max.x && p.z > _area.min.z && p.z < _area.max.z;
            }
            if (inside == _hidden) return;
            _hidden = inside;
            var mode = inside ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            for (var i = 0; i < _renderers.Length; i++) _renderers[i].shadowCastingMode = mode;
        }
    }
}
