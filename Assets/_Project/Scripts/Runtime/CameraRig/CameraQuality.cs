using DeadRoute.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DeadRoute.CameraRig
{
    /// <summary>Liga o pos-processamento da camera só nos perfis Medio e Alto (Baixo poupa a GPU do celular).</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraQuality : MonoBehaviour
    {
        private UniversalAdditionalCameraData _data;

        private void Awake() => _data = GetComponent<Camera>().GetUniversalAdditionalCameraData();

        private void OnEnable()
        {
            if (GameSettings.Instance != null) GameSettings.Instance.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            if (GameSettings.Instance != null) GameSettings.Instance.Changed -= Apply;
        }

        private void Apply()
        {
            var settings = GameSettings.Instance;
            if (_data != null) _data.renderPostProcessing = settings == null || settings.ActiveTier > 0;
        }
    }
}
