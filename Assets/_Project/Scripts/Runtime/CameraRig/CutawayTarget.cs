using UnityEngine;
using UnityEngine.Rendering;

namespace DeadRoute.CameraRig
{
    /// <summary>
    /// Marca uma parede/telhado/predio que pode sumir quando fica entre a camera e o jogador local (GDD seção 11:
    /// telhados e paredes da frente somem). Só esconde a malha; a sombra continua (ShadowsOnly), sem trocar material.
    /// </summary>
    public class CutawayTarget : MonoBehaviour
    {
        private Renderer[] _renderers;
        private ShadowCastingMode[] _original;
        private bool _hidden;

        public int LastHitFrame { get; set; } = -1000;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _original = new ShadowCastingMode[_renderers.Length];
            for (var i = 0; i < _renderers.Length; i++) _original[i] = _renderers[i].shadowCastingMode;
        }

        public void SetHidden(bool hidden)
        {
            if (_hidden == hidden) return;
            _hidden = hidden;
            for (var i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : _original[i];
            }
        }
    }
}
