using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadRoute.Core
{
    /// <summary>
    /// Cena Boot (indice 0): guarda os objetos que vivem a partida inteira (rede, sessao, regras) e vai para o lobby.
    /// O host carrega as fases pela rede depois de abrir a sala; os clientes acompanham.
    /// </summary>
    public class BootLoader : MonoBehaviour
    {
        [SerializeField] private string lobbyScene = "Lobby";

        private void Start()
        {
            if (SceneManager.GetActiveScene() == gameObject.scene) SceneManager.LoadScene(lobbyScene);
        }
    }
}
