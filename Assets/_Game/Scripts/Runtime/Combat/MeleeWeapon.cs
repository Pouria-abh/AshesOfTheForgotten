using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Damage source attached to the weapon transform with safe hitstop
    /// and procedural impact sparks for weighty, modern melee feel.
    /// </summary>
    public sealed class MeleeWeapon : MonoBehaviour
    {
        [Header("Damage")]
        [SerializeField] private float damage = 34f;
        [SerializeField] private float hitRadius = 1.1f;
        [SerializeField] private Transform hitCenter;
        [SerializeField] private LayerMask targetMask = ~0;

        [Header("Combat Feel")]
        [SerializeField] private float hitstopSeconds = 0.03f;

        [Header("Optional feedback (may be null)")]
        [SerializeField] private AudioSource swingAudio;
        [SerializeField] private AudioSource impactAudio;
        [SerializeField] private GameObject impactVfxPrefab;

        public bool IsWindowOpen { get; private set; }
        private bool _profiled;
        private AttackSpec _spec;
        private Transform _attacker;
        private TrailRenderer[] _trails;
        private Coroutine _hitstopRoutine;
        private static bool _isHitstopping;
        private static Material _sparkMat;

        private readonly HashSet<Health> _hitThisSwing = new HashSet<Health>();

        /// <summary>Raised when a target takes damage from this weapon (hit point passed).</summary>
        public event System.Action<Vector3> HitLanded;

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
            ScanHits();
        }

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
            float reach = profiled ? Mathf.Max(_spec.Reach, 1.8f) : hitRadius;
            Collider[] hits = Physics.OverlapSphere(center, reach, targetMask, QueryTriggerInteraction.Ignore);

            foreach (Collider col in hits)
            {
                if (!profiled && col.transform.root == transform.root) continue;

                Health health = col.GetComponentInParent<Health>();
                if (health == null || health.IsDead || _hitThisSwing.Contains(health)) continue;

                if (profiled)
                {
                    if (health.transform == _attacker || health.transform.IsChildOf(_attacker)) continue;
                    if (!CombatRules.Faces(_attacker.forward, health.transform.position - _attacker.position, Mathf.Max(_spec.HalfAngle, 75f))) continue;
                    if ((col.ClosestPoint(center) - center).sqrMagnitude > reach * reach) continue;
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
                else
                {
                    SpawnProceduralSparks(hitPoint);
                }

                TriggerHitstop();
                HitLanded?.Invoke(hitPoint);
            }
        }

        private void TriggerHitstop()
        {
            if (hitstopSeconds <= 0f || !Application.isPlaying || _isHitstopping || Time.timeScale <= 0f) return;
            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(HitstopRoutine());
        }

        private IEnumerator HitstopRoutine()
        {
            _isHitstopping = true;
            Time.timeScale = 0.18f;
            yield return new WaitForSecondsRealtime(hitstopSeconds);
            // Restore to 1f unless the game was paused during hitstop.
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            _isHitstopping = false;
            _hitstopRoutine = null;
        }

        private static void SpawnProceduralSparks(Vector3 position)
        {
            var go = new GameObject("HitSparks");
            go.transform.position = position;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.3f, 0.08f));
            main.gravityModifier = 0.8f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            if (_sparkMat == null)
            {
                var shader = Shader.Find("HDRP/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _sparkMat = new Material(shader);
                if (_sparkMat.HasProperty("_UnlitColor"))
                    _sparkMat.SetColor("_UnlitColor", new Color(4f, 1.8f, 0.4f, 1f));
            }
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _sparkMat;

            ps.Play();
            Destroy(go, 0.8f);
        }

        private void OnDisable()
        {
            CloseHitWindow();
            if (_hitstopRoutine != null)
            {
                StopCoroutine(_hitstopRoutine);
                _hitstopRoutine = null;
            }
            if (_isHitstopping)
            {
                _isHitstopping = false;
                if (Time.timeScale > 0f) Time.timeScale = 1f;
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