using System.Collections.Generic;

namespace DeadRoute.Level
{
    /// <summary>Estado de fase que volta ao inicio quando a tentativa recomeca (host).</summary>
    public interface IAttemptReset
    {
        void ServerResetForAttempt();
    }

    public static class AttemptResets
    {
        private static readonly List<IAttemptReset> Items = new();
        public static IReadOnlyList<IAttemptReset> All => Items;
        public static void Register(IAttemptReset item) { if (!Items.Contains(item)) Items.Add(item); }
        public static void Unregister(IAttemptReset item) => Items.Remove(item);
    }
}
