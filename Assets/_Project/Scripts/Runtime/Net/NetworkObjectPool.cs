using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Net
{
    /// <summary>
    /// Pool de NetworkObjects (zumbis, depois drops e projeteis). Registra um handler de prefab do NGO em todos os
    /// aparelhos, entao spawn/despawn reaproveitam instancias em vez de Instantiate/Destroy durante o combate.
    /// </summary>
    public class NetworkObjectPool : MonoBehaviour
    {
        [System.Serializable]
        public struct Entry
        {
            public GameObject prefab;
            [Min(0)] public int prewarm;
        }

        [SerializeField] private List<Entry> entries = new();

        public static NetworkObjectPool Instance { get; private set; }

        private readonly Dictionary<GameObject, Stack<NetworkObject>> _free = new();
        private readonly List<GameObject> _registered = new();

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            foreach (var entry in entries)
            {
                if (entry.prefab == null) continue;
                var stack = GetStack(entry.prefab);
                for (var i = 0; i < entry.prewarm; i++) stack.Push(CreateInstance(entry.prefab));

                nm.PrefabHandler.AddHandler(entry.prefab, new Handler(this, entry.prefab));
                _registered.Add(entry.prefab);
            }
        }

        private void OnDestroy()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                foreach (var prefab in _registered) nm.PrefabHandler.RemoveHandler(prefab);
            }
            if (Instance == this) Instance = null;
        }

        /// <summary>Host: pega uma instancia e faz spawn na rede.</summary>
        public NetworkObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var networkObject = Take(prefab, position, rotation);
            networkObject.Spawn(destroyWithScene: true);
            return networkObject;
        }

        private NetworkObject Take(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var stack = GetStack(prefab);
            var networkObject = stack.Count > 0 ? stack.Pop() : CreateInstance(prefab);
            networkObject.transform.SetPositionAndRotation(position, rotation);
            networkObject.gameObject.SetActive(true);
            return networkObject;
        }

        private void Return(GameObject prefab, NetworkObject networkObject)
        {
            networkObject.gameObject.SetActive(false);
            GetStack(prefab).Push(networkObject);
        }

        private NetworkObject CreateInstance(GameObject prefab)
        {
            // Fica na raiz da cena: o NGO reclama de NetworkObject reparentado fora do spawn.
            var go = Instantiate(prefab);
            go.SetActive(false);
            return go.GetComponent<NetworkObject>();
        }

        private Stack<NetworkObject> GetStack(GameObject prefab)
        {
            if (!_free.TryGetValue(prefab, out var stack))
            {
                stack = new Stack<NetworkObject>();
                _free[prefab] = stack;
            }
            return stack;
        }

        private sealed class Handler : INetworkPrefabInstanceHandler
        {
            private readonly NetworkObjectPool _pool;
            private readonly GameObject _prefab;

            public Handler(NetworkObjectPool pool, GameObject prefab)
            {
                _pool = pool;
                _prefab = prefab;
            }

            public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation)
                => _pool.Take(_prefab, position, rotation);

            public void Destroy(NetworkObject networkObject) => _pool.Return(_prefab, networkObject);
        }
    }
}
