using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>
    /// Arma de fogo ou corpo a corpo. Arremessaveis ficam em <see cref="ItemData"/>.
    /// Valores iniciais vem do GDD e sao ajustados em playtest; o codigo nunca duplica estes numeros.
    /// </summary>
    [CreateAssetMenu(menuName = "Dead Route/Arma", fileName = "Weapon_")]
    public class WeaponData : ScriptableObject
    {
        [Tooltip("Id curto enviado pela rede. Unico entre as armas do DataRegistry.")]
        [SerializeField] private byte id;
        [SerializeField] private string displayName = "Arma";
        [SerializeField] private WeaponCategory category;
        [SerializeField] private InventorySlot slot = InventorySlot.Primary;

        [Header("Dano")]
        [Min(0)] [SerializeField] private float damage = 20f;
        [Tooltip("Projeteis por disparo (espingarda > 1).")]
        [Min(1)] [SerializeField] private int pellets = 1;
        [Tooltip("Quantos alvos um disparo atravessa (1 = para no primeiro).")]
        [Min(1)] [SerializeField] private int penetration = 1;
        [Tooltip("Multiplicador no ponto fraco (cabeca, costas do boss).")]
        [Min(1)] [SerializeField] private float weakPointMultiplier = 1.5f;
        [Tooltip("Empurrao aplicado ao inimigo atingido, em metros.")]
        [Min(0)] [SerializeField] private float knockback;

        [Header("Disparo")]
        [Tooltip("Disparos (ou golpes) por segundo.")]
        [Min(0.1f)] [SerializeField] private float fireRate = 4f;
        [Min(0.5f)] [SerializeField] private float range = 25f;
        [Tooltip("Dispersao total do cone, em graus.")]
        [Min(0)] [SerializeField] private float spreadDegrees = 2f;
        [SerializeField] private bool automatic;

        [Header("Municao")]
        [SerializeField] private bool infiniteAmmo;
        [Min(1)] [SerializeField] private int magazineSize = 15;
        [Tooltip("Maximo de municao reserva carregada (fora do pente).")]
        [Min(0)] [SerializeField] private int maxReserveAmmo = 60;
        [Min(0)] [SerializeField] private float reloadTime = 1.5f;

        [Header("Som")]
        [Tooltip("Som do disparo/golpe. Vazio = som provisorio gerado pela categoria.")]
        [SerializeField] private AudioClip fireClip;

        [Header("Corpo a corpo")]
        [Tooltip("Golpes no combo (corpo a corpo).")]
        [Min(1)] [SerializeField] private int comboHits = 1;
        [Tooltip("Segundos entre o toque e o impacto do golpe (quando a animacao acerta): dano e efeito saem aqui.")]
        [Min(0)] [SerializeField] private float meleeImpactDelay = 0.55f;
        [Tooltip("Golpes ate quebrar (0 = nao quebra).")]
        [Min(0)] [SerializeField] private int durability;

        public byte Id => id;
        public string DisplayName => displayName;
        public WeaponCategory Category => category;
        public InventorySlot Slot => slot;
        public float Damage => damage;
        public int Pellets => pellets;
        public int Penetration => penetration;
        public float WeakPointMultiplier => weakPointMultiplier;
        public float Knockback => knockback;
        public float FireRate => fireRate;
        public float FireInterval => 1f / fireRate;
        public float Range => range;
        public float SpreadDegrees => spreadDegrees;
        public bool Automatic => automatic;
        public bool InfiniteAmmo => infiniteAmmo;
        public int MagazineSize => magazineSize;
        public int MaxReserveAmmo => maxReserveAmmo;
        public float ReloadTime => reloadTime;
        public int ComboHits => comboHits;
        public float MeleeImpactDelay => meleeImpactDelay;
        public int Durability => durability;
        public bool IsMelee => category == WeaponCategory.Melee;
        public AudioClip FireClip => fireClip;

#if UNITY_EDITOR
        /// <summary>Usado só pelo gerador de dados iniciais (Editor).</summary>
        public void EditorSetup(byte newId, string name, WeaponCategory cat, InventorySlot newSlot,
            float dmg, int pel, int pen, float weak, float push,
            float rate, float rng, float spread, bool auto,
            bool infinite, int mag, int reserve, float reload, int combo = 1, int dur = 0)
        {
            id = newId; displayName = name; category = cat; slot = newSlot;
            damage = dmg; pellets = pel; penetration = pen; weakPointMultiplier = weak; knockback = push;
            fireRate = rate; range = rng; spreadDegrees = spread; automatic = auto;
            infiniteAmmo = infinite; magazineSize = mag; maxReserveAmmo = reserve; reloadTime = reload;
            comboHits = combo; durability = dur;
        }
#endif
    }
}
