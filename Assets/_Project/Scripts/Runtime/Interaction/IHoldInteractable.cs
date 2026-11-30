using System.Collections.Generic;
using DeadRoute.Player;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Algo que o jogador usa segurando Interagir (armario de resgate, obstaculos co-op). O dono avisa o host a cada
    /// frame enquanto segura (<see cref="PlayerRevive"/>); o host decide.
    /// </summary>
    public interface IHoldInteractable
    {
        ulong NetworkObjectId { get; }
        Vector3 InteractPosition { get; }
        float InteractRange { get; }
        /// <summary>Checagem local (estado replicado) para o dono decidir se vale pedir.</summary>
        bool CanBeHeldBy(PlayerHealth player);
        /// <summary>Host: o jogador esta segurando neste frame.</summary>
        void ServerHold(PlayerHealth player);
    }

    /// <summary>Registro dos interativos de segurar ativos na cena (sem Find).</summary>
    public static class HoldInteractables
    {
        private static readonly List<IHoldInteractable> Items = new();

        public static void Register(IHoldInteractable item)
        {
            if (!Items.Contains(item)) Items.Add(item);
        }

        public static void Unregister(IHoldInteractable item) => Items.Remove(item);

        /// <summary>O mais perto ao alcance que aceita este jogador, ou null.</summary>
        public static IHoldInteractable FindNearest(PlayerHealth player)
        {
            if (player == null) return null;
            var position = player.transform.position;
            IHoldInteractable best = null;
            var bestSqr = float.MaxValue;
            for (var i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                var sqr = (item.InteractPosition - position).sqrMagnitude;
                if (sqr > item.InteractRange * item.InteractRange || sqr >= bestSqr) continue;
                if (!item.CanBeHeldBy(player)) continue;
                bestSqr = sqr;
                best = item;
            }
            return best;
        }
    }
}
