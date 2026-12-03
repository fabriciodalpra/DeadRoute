using UnityEngine;

namespace DeadRoute.UI
{
    /// <summary>
    /// Mostra os controles de toque no celular/tablet e esconde no desktop. Com um menu aberto (pausa, opcoes,
    /// amigos) os controles somem, senao as areas dos analogicos pegam o toque e o menu nao responde.
    /// Marque "Show In Editor" para testar o layout no editor com o Device Simulator.
    /// </summary>
    public class MobileControls : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private bool showInEditor;

        public static MobileControls Instance { get; private set; }

        private bool _available;
        private bool _menuOpen;

        private void Awake()
        {
            Instance = this;
            if (root == null) root = gameObject;
            _available = Application.isMobilePlatform || (Application.isEditor && showInEditor);
            Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Chamado pelo menu: esconde os controles enquanto uma tela de menu está aberta.</summary>
        public static void SetMenuOpen(bool open)
        {
            var instance = Instance;
            if (instance == null || instance._menuOpen == open) return;
            instance._menuOpen = open;
            instance.Apply();
        }

        private void Apply()
        {
            // O componente fica no proprio canvas: desligar o objeto desliga este script tambem, por isso
            // a decisao fica aqui e o estado é guardado no Instance.
            root.SetActive(_available && !_menuOpen);
        }
    }
}
