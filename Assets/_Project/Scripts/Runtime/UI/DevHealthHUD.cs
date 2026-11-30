using DeadRoute.AI;
using DeadRoute.Interaction;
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
        private PlayerRevive _revive;
        private PlayerInventory _inventory;
        private PlayerController _cachedFor;
        private GUIStyle _label;
        private GUIStyle _banner;
        private float _hordeBannerUntil;

        private void OnEnable() => HordeTrigger.HordeIncoming += OnHorde;
        private void OnDisable() => HordeTrigger.HordeIncoming -= OnHorde;
        private void OnHorde() => _hordeBannerUntil = Time.time + 3f;

        private void OnGUI()
        {
            var local = PlayerController.Local;
            if (local == null) return;
            if (_cachedFor != local)
            {
                _cachedFor = local;
                _health = local.GetComponent<PlayerHealth>();
                _weapons = local.GetComponent<PlayerWeapons>();
                _revive = local.GetComponent<PlayerRevive>();
                _inventory = local.GetComponent<PlayerInventory>();
            }
            if (_health == null || !_health.IsSpawned) return;

            _label ??= new GUIStyle(GUI.skin.label) { richText = true, fontSize = 16 };

            var scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var height = Screen.height / scale;
            var width = Screen.width / scale;

            if (Time.time < _hordeBannerUntil)
            {
                _banner ??= new GUIStyle(GUI.skin.label) { richText = true, fontSize = 34, alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(0, height * 0.18f, width, 50), "<b><color=#ff4040>HORDA!</color></b>", _banner);
            }

            GUILayout.BeginArea(new Rect(12, height - 240, 360, 230), GUI.skin.box);
            GUILayout.Label(StatusText(), _label);
            GUILayout.Label(WeaponText(), _label);
            GUILayout.Label(ItemsText(), _label);
            var revive = ReviveText();
            if (revive.Length > 0) GUILayout.Label(revive, _label);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-25 HP (teste)", GUILayout.Height(32))) _health.DevDamageSelfRpc(25f);
            if (GUILayout.Button("Reviver/Curar (teste)", GUILayout.Height(32))) _health.DevReviveOrResetRpc();
            GUILayout.EndHorizontal();
#endif
            GUILayout.EndArea();
        }

        private string ItemsText()
        {
            if (_inventory == null) return "";
            var pills = _inventory.Pills != null ? "<color=#9be27a>Pilula</color>" : "<color=#666666>Pilula</color>";
            var bandage = _inventory.Bandage != null ? "<color=#ffffff>Atadura</color>" : "<color=#666666>Atadura</color>";
            var throwable = _inventory.Throwable != null ? $"<color=#ff9a55>{_inventory.Throwable.DisplayName}</color>" : "<color=#666666>Arremesso</color>";
            var text = $"[1] {pills}  [2] {bandage}  {throwable}";
            var inUse = _inventory.UsingItem;
            if (inUse != null)
            {
                var who = _inventory.UsingOnAlly ? " no aliado" : "";
                text += $"\n<color=#7fd0ff>Usando {inUse.DisplayName}{who} {_inventory.UseProgress * 100f:0}%</color>";
            }
            return text;
        }

        private string ReviveText()
        {
            if (_revive != null && _revive.IsReviving) return $"<color=#7fd0ff>Revivendo aliado {_revive.Progress * 100f:0}%</color>";
            var trapped = RescueCloset.FindTrapping(_health);
            if (trapped != null)
            {
                return trapped.OpenProgress > 0f
                    ? $"<color=#7fd0ff>Abrindo o armario {trapped.OpenProgress * 100f:0}%</color>"
                    : "<color=#ffd060>Preso no armario: um aliado abre segurando Interagir (E)</color>";
            }
            var nearCloset = RescueCloset.FindLockedNear(_health.transform.position);
            if (nearCloset != null) return $"<color=#ffd060>Aliado preso! Segure Interagir (E) {nearCloset.OpenProgress * 100f:0}%</color>";
            if (_health.State == LifeState.Dead) return "Voce vai reaparecer num armario de resgate mais a frente";
            if (_health.State != LifeState.Downed) return "";
            var reviver = PlayerRevive.FindReviverOf(_health);
            return reviver != null
                ? $"<color=#7fd0ff>Sendo revivido {reviver.Progress * 100f:0}%</color>"
                : "Peca ajuda: um aliado segura Interagir (E) perto de voce";
        }

        private string WeaponText()
        {
            if (_weapons == null) return "";
            var weapon = _weapons.Equipped;
            if (weapon == null) return "Sem arma";
            if (weapon.IsMelee) return $"{weapon.DisplayName}  golpes restantes {_weapons.Magazine}";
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
