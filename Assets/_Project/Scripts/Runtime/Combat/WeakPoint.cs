using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>
    /// Marca um colisor como ponto fraco (tanques do Colosso, saco de acido do Cuspidor, costas blindadas).
    /// Precisa ficar na altura do tiro (cerca de 0,8 a 1,6 m): as balas saem na horizontal a 1,2 m.
    /// Acertos usam WeaponData.WeakPointMultiplier. Ver decisao D13.
    /// </summary>
    public class WeakPoint : MonoBehaviour
    {
    }
}
