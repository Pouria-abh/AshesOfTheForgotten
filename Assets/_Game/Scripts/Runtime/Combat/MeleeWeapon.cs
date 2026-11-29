using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Damage source attached to the weapon transform.
    /// The animation events drive Activate/Deactivate windows; hits are detected with an
    /// overlap sphere in front of the blade. A swing can damage each target only once
    /// (per-swing hit set), which prevents duplicate damage within a single swing.
    /// </summary>
    public sealed class MeleeWeapon : MonoBehaviour
    {
        [Header("Damage")]
        [SerializeField] private float damage = 34f;
        [SerializeField] private float hitRadius = 1.1f;
        [SerializeField] private Transform hitCenter;
        [SerializeField] private LayerMask targetMask = ~0;

        [Header("Optional feedback (may be null)")]
        [SerializeField] private AudioSource swingAudio;
        [SerializeField] private AudioSource impactAudio;
        [SerializeField] private GameObject impactVfxPrefab;

        public bool IsWindowOpen { get; private set; }

        private readonly HashSet<Collider> _hitThisSwing = new HashSet<Collider>();

        /// <summary>Raised when a target takes damage from this weapon (hit point passed).</summary>
        public event System.Action<Vector3> HitLanded;

        public void OpenHitWindow()
        {
            _hitThisSwing.Clear();
            IsWindowOpen = true;
            if (swingAudio != null) swingAudio.Play();
        }

        public void CloseHitWindow()
        {
            IsWindowOpen = false;
        }

        private void Update()
        {
            if (!IsWindowOpen) return;

            Vector3 center = hitCenter != null ? hitCenter.position : transform.position;
            Collider[] hits = Physics.OverlapSphere(center, hitRadius, targetMask, QueryTriggerInteraction.Ignore);

            foreach (Collider col in hits)
            {
                if (_hitThisSwing.Contains(col)) continue;
                // Ignore our own body (the weapon is parented to the attacker).
                if (col.transform.root == transform.root) continue;

                Health health = col.GetComponentInParent<Health>();
                if (health == null) continue;

                _hitThisSwing.Add(col);
                health.TakeDamage(damage);

                Vector3 hitPoint = col.ClosestPoint(center);
                if (impactAudio != null) impactAudio.Play();
                if (impactVfxPrefab != null)
                {
                    var fx = Instantiate(impactVfxPrefab, hitPoint, Quaternion.identity);
                    Destroy(fx, 2f);
                }
                HitLanded?.Invoke(hitPoint);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = hitCenter != null ? hitCenter.position : transform.position;
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.4f);
            Gizmos.DrawWireSphere(center, hitRadius);
        }
    }
}
