using DeadRoute.Net;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.UI
{
    /// <summary>
    /// Lobby provisorio (M0) em IMGUI para testar a rede no editor e no celular.
    /// Sera trocado pelo lobby final em UI Toolkit no M3.
    /// </summary>
    public class DevLobbyUI : MonoBehaviour
    {
        private const float ReferenceHeight = 720f;

        private string _code = "";
        private string _address = "127.0.0.1";

        private void OnGUI()
        {
            var sessions = SessionManager.Instance;
            var nm = NetworkManager.Singleton;
            if (sessions == null || nm == null) return;

            var scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var width = Screen.width / scale;

            GUILayout.BeginArea(new Rect(12, 12, Mathf.Min(360, width - 24), 420), GUI.skin.box);
            GUILayout.Label("<b>Dead Route - lobby de teste</b>", RichLabel());
            GUILayout.Label(sessions.Status);

            if (!nm.IsListening)
            {
                DrawDisconnected(sessions);
            }
            else
            {
                DrawConnected(sessions, nm);
            }

            GUILayout.EndArea();
        }

        private void DrawDisconnected(SessionManager sessions)
        {
            GUI.enabled = !sessions.Busy;

            GUILayout.Space(6);
            GUILayout.Label("Online (4G/Wi-Fi)");
            if (GUILayout.Button("Criar sala", GUILayout.Height(40)))
            {
                _ = sessions.HostOnlineAsync();
            }

            GUILayout.BeginHorizontal();
            _code = GUILayout.TextField(_code, 8, GUILayout.Height(40), GUILayout.Width(150));
            if (GUILayout.Button("Entrar com codigo", GUILayout.Height(40)))
            {
                _ = sessions.JoinOnlineAsync(_code);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Local (editor / mesma rede)");
            if (GUILayout.Button("Host local", GUILayout.Height(40)))
            {
                sessions.HostLocal();
            }

            GUILayout.BeginHorizontal();
            _address = GUILayout.TextField(_address, 40, GUILayout.Height(40), GUILayout.Width(150));
            if (GUILayout.Button("Entrar local", GUILayout.Height(40)))
            {
                sessions.JoinLocal(_address);
            }
            GUILayout.EndHorizontal();

            GUI.enabled = true;
        }

        private static void DrawConnected(SessionManager sessions, NetworkManager nm)
        {
            if (!string.IsNullOrEmpty(sessions.SessionCode))
            {
                GUILayout.Label($"<size=22><b>Codigo: {sessions.SessionCode}</b></size>", RichLabel());
            }

            var role = nm.IsHost ? "Host" : nm.IsServer ? "Servidor" : "Cliente";
            GUILayout.Label($"Papel: {role}");

            if (nm.IsServer)
            {
                GUILayout.Label($"Jogadores: {nm.ConnectedClientsIds.Count}/{SessionManager.MaxPlayers}");
            }

            if (GUILayout.Button("Sair", GUILayout.Height(40)))
            {
                _ = sessions.LeaveAsync();
            }
        }

        private static GUIStyle RichLabel()
        {
            return new GUIStyle(GUI.skin.label) { richText = true };
        }
    }
}
