using System.Collections.Generic;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Ponto de loot fixo do mapa (GDD seção 6). O conteudo é sorteado pelo diretor quando o grupo chega perto,
    /// conforme o estado do grupo (vida baixa = mais cura). Só marca o lugar; o item vem por <see cref="LootDrop"/>.
    /// </summary>
    public class LootSpot : MonoBehaviour
    {
        private static readonly List<LootSpot> Spots = new();

        public static IReadOnlyList<LootSpot> All => Spots;
        /// <summary>Host: ja foi preenchido nesta tentativa.</summary>
        public bool Filled { get; set; }

        private void OnEnable() => Spots.Add(this);
        private void OnDisable() => Spots.Remove(this);

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.3f, new Vector3(0.6f, 0.6f, 0.6f));
        }
    }
}
