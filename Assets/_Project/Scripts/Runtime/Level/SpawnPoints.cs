using UnityEngine;

namespace DeadRoute.Level
{
    /// <summary>Pontos de nascimento dos 4 jogadores na safe room inicial.</summary>
    public class SpawnPoints : MonoBehaviour
    {
        private static SpawnPoints _instance;

        [SerializeField] private Transform[] points;

        private void Awake() => _instance = this;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public static Transform Get(int index)
        {
            if (_instance == null || _instance.points == null || _instance.points.Length == 0) return null;
            return _instance.points[Mathf.Abs(index) % _instance.points.Length];
        }

        private void OnDrawGizmos()
        {
            if (points == null) return;
            Gizmos.color = Color.cyan;
            foreach (var p in points)
            {
                if (p == null) continue;
                Gizmos.DrawWireSphere(p.position + Vector3.up * 0.9f, 0.45f);
                Gizmos.DrawLine(p.position + Vector3.up * 0.9f, p.position + Vector3.up * 0.9f + p.forward);
            }
        }
    }
}
