using System;

namespace DeadRoute.Core
{
    /// <summary>
    /// Modos especiais escolhidos no menu (só no aparelho que hospeda). Vitrine de especiais: sem horda, especiais
    /// aparecem um por vez perto do jogador, com o nome na tela, e ninguem toma dano.
    /// </summary>
    public static class GameModes
    {
        public static bool SpecialsShowcase { get; set; }

        /// <summary>Nome do especial que acabou de aparecer na vitrine (HUD mostra em letras grandes).</summary>
        public static event Action<string> ShowcaseAnnounced;

        public static void Announce(string name) => ShowcaseAnnounced?.Invoke(name);
    }
}
