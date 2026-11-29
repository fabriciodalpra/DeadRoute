using DeadRoute.Player;
using UnityEngine;

namespace DeadRoute.UI
{
    /// <summary>
    /// HUD provisorio de vida do jogador local (IMGUI), com botoes de teste no editor e em build de desenvolvimento.
    /// Sera trocado pelo HUD do M1/M3.
    /// </summary>
    public class DevHealthHUD : MonoBehaviour
    {
        private const float ReferenceHeight = 720f;

        private PlayerHealth _health;
        private PlayerWeapons _weapons;
        private PlayerController _cachedFor;
        private GUIStyle _label;

        private void OnGUI()
        {
            var local = PlayerController.Local;
            if (local == null) return;
            if (_cachedFor != local)
            {
                _cachedFor = local;
                _health = local.GetComponent<PlayerHealth>();
                _weapons = local.GetComponent<PlayerWeapons>();
            }
            if (_health == null || !_health.IsSpawned) return;

            _label ??= new GUIStyle(GUI.skin.label) { richText = true, fontSize = 16 };

            var scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var height = Screen.height / scale;

            GUILayout.BeginArea(new Rect(12, height - 180, 320, 170), GUI.skin.box);
            GUILayout.Label(StatusText(), _label);
            GUILayout.Label(WeaponText(), _label);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-25 HP (teste)", GUILayout.Height(32))) _health.DevDamageSelfRpc(25f);
            if (GUILayout.Button("Reviver/Curar (teste)", GUILayout.Height(32))) _health.DevReviveOrResetRpc();
            GUILayout.EndHorizontal();
#endif
            GUILayout.EndArea();
        }

        private string WeaponText()
        {
            if (_weapons == null) return "";
            var weapon = _weapons.Equipped;
            if (weapon == null) return "Sem arma";
            var reserve = weapon.InfiniteAmmo ? "inf" : _weapons.Reserve.ToString();
            var reload = _weapons.Reloading ? " <color=#ffd060>recarregando</color>" : "";
            return $"{weapon.DisplayName}  {_weapons.Magazine}/{reserve}{reload}";
        }

        private string StatusText()
        {
            switch (_health.State)
            {
                case LifeState.Downed:
                    return $"<b><color=#ff5555>CAIDO</color></b>  sangrando {_health.BleedOutRemaining:0}s\nQuedas: {_health.Downs}";
                case LifeState.Dead:
                    return "<b><color=#888888>MORTO</color></b>";
                default:
                    var temp = _health.TemporaryHealth > 0.5f ? $" <color=#ffd060>+{_health.TemporaryHealth:0}</color>" : "";
                    var last = _health.Downs > 0 ? $"\nQuedas: {_health.Downs}" : "";
                    return $"<b>Vida {_health.Health:0}</b>{temp} / {_health.MaxHealth:0}{last}";
            }
        }
    }
}
