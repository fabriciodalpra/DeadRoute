using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>Cura, arremessavel ou municao (GDD seções 3, 4 e 6).</summary>
    [CreateAssetMenu(menuName = "Dead Route/Item", fileName = "Item_")]
    public class ItemData : ScriptableObject
    {
        [Tooltip("Id curto enviado pela rede. Unico entre os itens do DataRegistry.")]
        [SerializeField] private byte id;
        [SerializeField] private string displayName = "Item";
        [SerializeField] private ItemKind kind;
        [SerializeField] private InventorySlot slot = InventorySlot.Pills;

        [Header("Uso")]
        [Tooltip("Segundos para usar.")]
        [Min(0)] [SerializeField] private float useTime = 0.5f;
        [SerializeField] private bool canMoveWhileUsing = true;
        [SerializeField] private bool canUseOnAlly;
        [Tooltip("Pode ser passado para um aliado (pilula).")]
        [SerializeField] private bool canGiveToAlly;

        [Header("Cura")]
        [Min(0)] [SerializeField] private float healAmount;
        [Tooltip("Cura temporaria decai com o tempo (pilula).")]
        [SerializeField] private bool temporaryHealth;
        [Tooltip("HP por segundo que a cura temporaria perde.")]
        [Min(0)] [SerializeField] private float temporaryDecayPerSecond = 1f;
        [Tooltip("Segundos em que a cura permanente e aplicada (atadura).")]
        [Min(0)] [SerializeField] private float healOverSeconds;

        [Header("Arremessavel")]
        [Min(0)] [SerializeField] private float throwRange = 12f;
        [Min(0)] [SerializeField] private float effectRadius = 4f;
        [Tooltip("Dano instantaneo (granada) ou por segundo (molotov).")]
        [Min(0)] [SerializeField] private float effectDamage;
        [Tooltip("Duracao da area (molotov, bomba de barulho). 0 = instantaneo.")]
        [Min(0)] [SerializeField] private float effectDuration;
        [Tooltip("Atrai zumbis para o ponto (bomba de barulho, explosao).")]
        [SerializeField] private bool luresZombies;

        [Header("Municao")]
        [Tooltip("Fração do maximo de reserva reposta por pilha (1 = enche).")]
        [Range(0, 1)] [SerializeField] private float ammoRefillFraction = 1f;

        public byte Id => id;
        public string DisplayName => displayName;
        public ItemKind Kind => kind;
        public InventorySlot Slot => slot;
        public float UseTime => useTime;
        public bool CanMoveWhileUsing => canMoveWhileUsing;
        public bool CanUseOnAlly => canUseOnAlly;
        public bool CanGiveToAlly => canGiveToAlly;
        public float HealAmount => healAmount;
        public bool TemporaryHealth => temporaryHealth;
        public float TemporaryDecayPerSecond => temporaryDecayPerSecond;
        public float HealOverSeconds => healOverSeconds;
        public float ThrowRange => throwRange;
        public float EffectRadius => effectRadius;
        public float EffectDamage => effectDamage;
        public float EffectDuration => effectDuration;
        public bool LuresZombies => luresZombies;
        public float AmmoRefillFraction => ammoRefillFraction;

#if UNITY_EDITOR
        public void EditorSetupHeal(byte newId, string name, ItemKind newKind, InventorySlot newSlot,
            float use, bool move, bool onAlly, bool give, float heal, bool temporary, float decay, float over)
        {
            id = newId; displayName = name; kind = newKind; slot = newSlot;
            useTime = use; canMoveWhileUsing = move; canUseOnAlly = onAlly; canGiveToAlly = give;
            healAmount = heal; temporaryHealth = temporary; temporaryDecayPerSecond = decay; healOverSeconds = over;
        }

        public void EditorSetupThrowable(byte newId, string name, float rangeM, float radius, float dmg,
            float duration, bool lure)
        {
            id = newId; displayName = name; kind = ItemKind.Throwable; slot = InventorySlot.Throwable;
            useTime = 0.4f; canMoveWhileUsing = true;
            throwRange = rangeM; effectRadius = radius; effectDamage = dmg; effectDuration = duration; luresZombies = lure;
        }

        public void EditorSetupAmmo(byte newId, string name, float refill)
        {
            id = newId; displayName = name; kind = ItemKind.Ammo; slot = InventorySlot.Primary;
            useTime = 0.3f; ammoRefillFraction = refill;
        }
#endif
    }
}
