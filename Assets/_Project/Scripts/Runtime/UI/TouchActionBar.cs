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
                var n = _inventory != null ? _inventory.ThrowableCount : 0;
                SetCard(cards[3], item != null, throwableIcon, item != null ? item.DisplayName : "Arremesso", CountLabel(n), false);
            }

            SetItem(pills, _inventory != null && _inventory.Pills != null, _inventory != null ? _inventory.PillsCount : 0);
            SetItem(bandage, _inventory != null && _inventory.Bandage != null, _inventory != null ? _inventory.BandageCount : 0);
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

        private static void SetItem(CanvasGroup group, bool available, int count = 0)
        {
            if (group == null) return;
            group.alpha = available ? 1f : 0.35f;
            // Contador "x2"/"x3" no canto do botao (criado na primeira vez).
            var badge = group.transform.Find("Count");
            if (badge == null)
            {
                if (count <= 1) return;
                var go = new GameObject("Count", typeof(RectTransform), typeof(UnityEngine.UI.Text), typeof(UnityEngine.UI.Outline));
                badge = go.transform;
                badge.SetParent(group.transform, false);
                var rect = (RectTransform)badge;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.anchoredPosition = new Vector2(-4f, -2f);
                rect.sizeDelta = new Vector2(60f, 36f);
                var t = go.GetComponent<UnityEngine.UI.Text>();
                t.font = CountFont;
                t.fontSize = 30;
                t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.UpperRight;
                t.color = new Color(1f, 0.82f, 0.3f);
                t.raycastTarget = false;
                go.GetComponent<UnityEngine.UI.Outline>().effectColor = Color.black;
            }
            var text = badge.GetComponent<UnityEngine.UI.Text>();
            var label = CountLabel(count);
            if (text.text != label) text.text = label;
        }

        private static readonly string[] CountLabels = { "", "", "x2", "x3", "x4", "x5", "x6", "x7", "x8", "x9" };
        private static string CountLabel(int n) => n >= 0 && n < CountLabels.Length ? CountLabels[n] : "x9";

        private static Font _countFont;
        private static Font CountFont
        {
            get
            {
                if (_countFont != null) return _countFont;
                var any = Object.FindFirstObjectByType<UnityEngine.UI.Text>();
                _countFont = any != null ? any.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _countFont;
            }
        }
    }
}
