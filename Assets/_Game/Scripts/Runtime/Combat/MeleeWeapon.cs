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
        private bool _profiled;
        private AttackSpec _spec;
        private Transform _attacker;
        private TrailRenderer[] _trails;
        private void Awake()
        {
            _trails = GetComponentsInChildren<TrailRenderer>(true);
            CloseHitWindow();
            if (swingAudio != null) { swingAudio.playOnAwake = false; swingAudio.Stop(); }
            if (impactAudio != null) { impactAudio.playOnAwake = false; impactAudio.Stop(); }
        }
        public void OpenHitWindow(AttackSpec spec, Transform attacker)
        {
            if (IsWindowOpen) return;
            _profiled = true; _spec = spec; _attacker = attacker;
            BeginWindow();
            ScanHits(); // Even if a slow frame spans the full window, evaluate once.
        }

        private readonly HashSet<Health> _hitThisSwing = new HashSet<Health>();

        /// <summary>Raised when a target takes damage from this weapon (hit point passed).</summary>
        public event System.Action<Vector3> HitLanded;

        public void OpenHitWindow()
        {
            if (IsWindowOpen) return;
            _profiled = false; _attacker = null;
            BeginWindow();
        }
        private void BeginWindow()
        {
            _hitThisSwing.Clear();
            IsWindowOpen = true;
            if (_trails != null) foreach (var trail in _trails) if (trail != null) { trail.Clear(); trail.emitting = true; }
            if (swingAudio != null) swingAudio.Play();
        }

        public void CloseHitWindow()
        {
            IsWindowOpen = false;
            if (_trails != null) foreach (var trail in _trails) if (trail != null) trail.emitting = false;
        }

        private void Update()
        {
            if (!IsWindowOpen || Time.timeScale <= 0f) return;

            ScanHits();
        }
        private void ScanHits()
        {
            if (!IsWindowOpen || Time.timeScale <= 0f) return;
            bool profiled = _profiled && _attacker != null;
            Vector3 center = profiled ? _attacker.position + Vector3.up : hitCenter != null ? hitCenter.position : transform.position;
            Collider[] hits = Physics.OverlapSphere(center, profiled ? _spec.Reach : hitRadius, targetMask, QueryTriggerInteraction.Ignore);

            foreach (Collider col in hits)
            {
                // Ignore our own body (the weapon is parented to the attacker).
                if (!profiled && col.transform.root == transform.root) continue;

                Health health = col.GetComponentInParent<Health>();
                if (health == null || health.IsDead || _hitThisSwing.Contains(health)) continue;
                if (profiled)
                {
                    if (health.transform == _attacker || health.transform.IsChildOf(_attacker) || !CombatRules.Faces(_attacker.forward, health.transform.position - _attacker.position, _spec.HalfAngle)) continue;
                    if ((col.ClosestPoint(center) - center).sqrMagnitude > _spec.Reach * _spec.Reach) continue;
                    if (!CombatRules.ClearPath(_attacker, health.transform, center, health.transform.position + Vector3.up * 0.8f)) continue;
                }
                _hitThisSwing.Add(health);
                health.TakeDamage(profiled ? _spec.Damage : damage);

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

        private void OnDisable() => CloseHitWindow();

        private void OnDrawGizmosSelected()
        {
            Vector3 center = hitCenter != null ? hitCenter.position : transform.position;
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.4f);
            Gizmos.DrawWireSphere(center, hitRadius);
        }
    }
}
