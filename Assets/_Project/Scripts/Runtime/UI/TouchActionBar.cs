using DeadRoute.Data;
using DeadRoute.Interaction;
using DeadRoute.Player;
using UnityEngine;
using UnityEngine.UI;

namespace DeadRoute.UI
{
    /// <summary>
    /// Barra de toque (celular): embaixo no centro as 3 armas + o arremessavel (tocar troca; tocar na equipada
    /// recarrega; tocar no arremessavel joga na mira). Perto do HP: pilula, atadura e dar, apagados sem o item.
    /// Só le estado e chama os pedidos do dono (o host valida).
    /// </summary>
    public class TouchActionBar : MonoBehaviour
    {
        [System.Serializable]
        public struct Card
        {
            public Button button;
            public Image icon;
            public Text label;
            public Text ammo;
            public Image highlight;
        }

        [Tooltip("Primaria, secundaria, corpo a corpo, arremessavel.")]
        [SerializeField] private Card[] cards = new Card[4];
        [Tooltip("Icones por categoria de arma (ordem de WeaponCategory).")]
        [SerializeField] private Sprite[] categoryIcons;
        [SerializeField] private Sprite throwableIcon;
        [Tooltip("Botoes de item perto do HP: pilula, atadura, dar.")]
        [SerializeField] private CanvasGroup pills, bandage, give;

        private PlayerWeapons _weapons;
        private PlayerInventory _inventory;
        private PlayerThrowing _throwing;
        private PlayerController _bound;
        private float _nextRefresh;

        private void Start()
        {
            for (var i = 0; i < cards.Length; i++)
            {
                var index = i;
                if (cards[i].button != null) cards[i].button.onClick.AddListener(() => OnCard(index));
            }
            var hud = FindFirstObjectByType<HudView>();
            if (hud != null) hud.HideWeaponInfo();
        }

        private void OnCard(int index)
        {
            if (index < 3) _weapons?.RequestEquip((byte)index);
            else _throwing?.RequestThrow();
        }

        private void Update()
        {
            var local = PlayerController.Local;
            if (local != _bound)
            {
                _bound = local;
                _weapons = local != null ? local.GetComponent<PlayerWeapons>() : null;
                _inventory = local != null ? local.GetComponent<PlayerInventory>() : null;
                _throwing = local != null ? local.GetComponent<PlayerThrowing>() : null;
            }
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.1f;

            for (byte slot = 0; slot < 3 && slot < cards.Length; slot++)
            {
                var weapon = _weapons != null ? _weapons.SlotWeapon(slot) : null;
                var card = cards[slot];
                SetCard(card, weapon != null,
                    weapon != null ? Icon(weapon) : null,
                    weapon != null ? weapon.DisplayName : "",
                    weapon == null ? "" : weapon.IsMelee ? (weapon.Durability > 0 ? _weapons.SlotMagazine(slot).ToString() : "")
                        : weapon.InfiniteAmmo ? $"{_weapons.SlotMagazine(slot)}/∞" : $"{_weapons.SlotMagazine(slot)}/{_weapons.SlotReserve(slot)}",
                    _weapons != null && _weapons.EquippedSlot == slot);
            }
            if (cards.Length > 3)
            {
                var item = _inventory != null ? _inventory.Throwable : null;
                SetCard(cards[3], item != null, throwableIcon, item != null ? item.DisplayName : "Arremesso", "", false);
            }

            SetItem(pills, _inventory != null && _inventory.Pills != null);
            SetItem(bandage, _inventory != null && _inventory.Bandage != null);
            SetItem(give, _inventory != null && (_inventory.Pills != null || _inventory.Bandage != null));
        }

        private Sprite Icon(WeaponData weapon)
        {
            var i = (int)weapon.Category;
            return categoryIcons != null && i < categoryIcons.Length ? categoryIcons[i] : null;
        }

        private static void SetCard(Card card, bool has, Sprite icon, string label, string ammo, bool equipped)
        {
            if (card.icon != null)
            {
                card.icon.enabled = has && icon != null;
                if (icon != null && card.icon.sprite != icon) card.icon.sprite = icon;
            }
            if (card.label != null && card.label.text != label) card.label.text = label;
            if (card.ammo != null && card.ammo.text != ammo) card.ammo.text = ammo;
            if (card.highlight != null) card.highlight.enabled = equipped;
            if (card.button != null)
            {
                card.button.interactable = has;
                var group = card.button.GetComponent<CanvasGroup>();
                if (group != null) group.alpha = has ? 1f : 0.35f;
            }
        }

        private static void SetItem(CanvasGroup group, bool available)
        {
            if (group != null) group.alpha = available ? 1f : 0.35f;
        }
    }
}
