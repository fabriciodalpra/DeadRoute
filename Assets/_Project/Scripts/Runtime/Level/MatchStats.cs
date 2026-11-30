using System.Collections.Generic;

namespace DeadRoute.Level
{
    /// <summary>Host: numeros da fase por jogador para a tela de resultados (GDD seção 14).</summary>
    public static class MatchStats
    {
        public class Entry
        {
            public int Kills;
            public int Damage;
            public int Revives;
            public int FriendlyFire;
        }

        private static readonly Dictionary<ulong, Entry> Entries = new();

        public static IReadOnlyDictionary<ulong, Entry> All => Entries;

        public static void Reset() => Entries.Clear();

        public static Entry Get(ulong clientId)
        {
            if (!Entries.TryGetValue(clientId, out var entry))
            {
                entry = new Entry();
                Entries[clientId] = entry;
            }
            return entry;
        }

        public static void AddKill(ulong clientId) => Get(clientId).Kills++;
        public static void AddDamage(ulong clientId, float amount) => Get(clientId).Damage += UnityEngine.Mathf.RoundToInt(amount);
        public static void AddRevive(ulong clientId) => Get(clientId).Revives++;
        public static void AddFriendlyFire(ulong clientId, float amount) => Get(clientId).FriendlyFire += UnityEngine.Mathf.RoundToInt(amount);
    }
}
