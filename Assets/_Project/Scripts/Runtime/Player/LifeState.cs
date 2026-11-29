namespace DeadRoute.Player
{
    public enum LifeState : byte
    {
        Alive,
        /// <summary>Caido, sangrando; so atira com a pistola e espera reviver.</summary>
        Downed,
        Dead,
    }
}
