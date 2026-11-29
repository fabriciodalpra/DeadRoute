using UnityEngine;

namespace DeadRoute.UI
{
    /// <summary>
    /// Mostra os joysticks de toque no celular/tablet e esconde no desktop.
    /// Marque "Show In Editor" para testar o layout no editor com o Device Simulator.
    /// </summary>
    public class MobileControls : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private bool showInEditor;

        private void Awake()
        {
            if (root == null) root = gameObject;
            var show = Application.isMobilePlatform || (Application.isEditor && showInEditor);
            root.SetActive(show);
        }
    }
}
