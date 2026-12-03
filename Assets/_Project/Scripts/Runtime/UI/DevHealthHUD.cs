using DeadRoute.Player;
using UnityEngine;

namespace DeadRoute.UI
{
    /// <summary>
    /// Botoes de teste (editor e build de desenvolvimento): levar dano e reviver/curar o jogador local.
    /// O HUD de verdade é o <see cref="HudView"/>.
    /// </summary>
    public class DevHealthHUD : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private const float ReferenceHeight = 720f;

        private PlayerHealth _health;
        private PlayerController _cachedFor;

        private bool _show = true;

        private void Awake()
        {
            // No celular os botoes de teste cobrem os de toque: só aparecem com -dr-devhud.
            if (Application.isMobilePlatform) _show = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dr-devhud") >= 0;
        }

        private void OnGUI()
        {
            if (!_show) return;
            var local = PlayerController.Local;
            if (local == null) return;
            if (_cachedFor != local)
            {
                _cachedFor = local;
                _health = local.GetComponent<PlayerHealth>();
            }
            if (_health == null || !_health.IsSpawned) return;

            var scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var height = Screen.height / scale;

            GUILayout.BeginArea(new Rect(12, height * 0.45f, 180, 80));
            if (GUILayout.Button("-25 HP (teste)", GUILayout.Height(30))) _health.DevDamageSelfRpc(25f);
            if (GUILayout.Button("Reviver/Curar (teste)", GUILayout.Height(30))) _health.DevReviveOrResetRpc();
            GUILayout.EndArea();
        }
#endif
    }
}
