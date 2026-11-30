using System.Collections.Generic;
using UnityEngine;

namespace DeadRoute.CameraRig
{
    /// <summary>
    /// Na camera: a cada <c>interval</c>, lanca esferas da camera ate o jogador local e esconde os
    /// <see cref="CutawayTarget"/> no caminho; quem saiu do caminho volta. Só visual, local em cada aparelho.
    /// Buffers fixos (sem alocacao por frame).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CutawayController : MonoBehaviour
    {
        private const int MaxHits = 16;

        [SerializeField] private float interval = 0.1f;
        [SerializeField] private float radius = 0.9f;
        [SerializeField] private LayerMask mask = ~0;
        [Tooltip("Frames sem estar no caminho ate reaparecer (evita piscar).")]
        [SerializeField] private int releaseFrames = 6;

        private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
        private readonly List<CutawayTarget> _hidden = new();
        private float _next;

        private void LateUpdate()
        {
            if (Time.time < _next) return;
            _next = Time.time + interval;

            var local = Player.PlayerController.Local;
            if (local == null) return;

            var frame = Time.frameCount;
            // Dois alvos: cabeca e pes, para paredes baixas na frente tambem sumirem.
            Cast(local.transform.position + Vector3.up * 1.6f, frame);
            Cast(local.transform.position + Vector3.up * 0.3f, frame);

            for (var i = _hidden.Count - 1; i >= 0; i--)
            {
                var target = _hidden[i];
                if (target == null) { _hidden.RemoveAt(i); continue; }
                if (frame - target.LastHitFrame <= releaseFrames) continue;
                target.SetHidden(false);
                _hidden.RemoveAt(i);
            }
        }

        private void Cast(Vector3 point, int frame)
        {
            var origin = transform.position;
            var toPoint = point - origin;
            var distance = toPoint.magnitude - radius;
            if (distance <= 0f) return;

            var count = Physics.SphereCastNonAlloc(origin, radius, toPoint / toPoint.magnitude, _hits, distance, mask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var target = _hits[i].collider.GetComponentInParent<CutawayTarget>();
                if (target == null) continue;
                target.LastHitFrame = frame;
                if (_hidden.Contains(target)) continue;
                target.SetHidden(true);
                _hidden.Add(target);
            }
        }
    }
}
