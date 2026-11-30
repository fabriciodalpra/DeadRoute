using UnityEngine;

namespace DeadRoute.CameraRig
{
    /// <summary>
    /// Camera top-down a ~55 graus que segue o jogador local.
    /// Ajusta a distancia pela proporcao da tela para celular (20:9) e tablet (4:3)
    /// verem mais ou menos a mesma area.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class TopDownCamera : MonoBehaviour
    {
        public static TopDownCamera Instance { get; private set; }

        [SerializeField] private Transform target;
        [SerializeField, Range(30f, 89f)] private float pitch = 55f;
        [SerializeField] private float yaw = 0f;
        [SerializeField] private float distance = 18f;
        [SerializeField] private float followSharpness = 8f;
        [SerializeField] private float referenceAspect = 16f / 9f;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1f, 0f);

        private Camera _cam;

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
        }

        public void SetTarget(Transform newTarget, bool snap = false)
        {
            target = newTarget;
            if (snap && target != null)
            {
                transform.SetPositionAndRotation(DesiredPosition(), Rotation);
            }
        }

        private Quaternion Rotation => Quaternion.Euler(pitch, yaw, 0f);

        private Vector3 DesiredPosition()
        {
            return target.position + targetOffset - Rotation * Vector3.forward * (distance * AspectFactor());
        }

        private float AspectFactor()
        {
            // Telas mais "quadradas" (tablet) afastam um pouco para nao perder area lateral.
            var ratio = referenceAspect / Mathf.Max(0.1f, _cam.aspect);
            return Mathf.Clamp(Mathf.Lerp(1f, ratio, 0.5f), 0.9f, 1.25f);
        }

        private void LateUpdate()
        {
            // Cena de fase carregada depois do spawn do jogador: procura o jogador local.
            if (target == null && Player.PlayerController.Local != null) SetTarget(Player.PlayerController.Local.transform, snap: true);
            if (target == null) return;

            var t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, DesiredPosition(), t);
            transform.rotation = Rotation;
        }
    }
}
