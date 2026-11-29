using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Player attack controller. M1 scope: single light attack with stamina cost,
    /// driven by animation events on the weapon (hit window) — no attack chains yet (M2).
    /// Locks movement control during the swing.
    /// </summary>
    [RequireComponent(typeof(Stamina))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private float lightAttackStaminaCost = 20f;
        [SerializeField] private float attackLockSeconds = 0.85f;
        [Header("Hit window timing (fraction of attackLockSeconds)")]
        [SerializeField, Range(0f, 1f)] private float hitWindowOpenAt = 0.25f;
        [SerializeField, Range(0f, 1f)] private float hitWindowCloseAt = 0.75f;
        [SerializeField] private MeleeWeapon weapon;

        private System.Collections.IEnumerator _hitWindowRoutine;

        public bool IsAttacking { get; private set; }

        private PlayerController _controller;
        private Stamina _stamina;
        private Health _health;
        private Animator _animator;
        private float _lockTimer;
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stamina = GetComponent<Stamina>();
            _health = GetComponent<Health>();
            _animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            var input = GameInput.Current != null ? GameInput.Current : GetComponent<GameInput>();
            if (input != null) input.LightAttackPressed += OnLightAttackPressed;
        }

        private void OnDisable()
        {
            var input = GameInput.Current != null ? GameInput.Current : GetComponent<GameInput>();
            if (input != null) input.LightAttackPressed -= OnLightAttackPressed;
        }

        private void OnLightAttackPressed()
        {
            if (IsAttacking || _controller.IsDodging || _controller.ControlLocked) return;
            if (_health != null && _health.IsDead) return;
            if (!_stamina.TrySpend(lightAttackStaminaCost)) return;

            IsAttacking = true;
            _controller.ControlLocked = true;
            _lockTimer = attackLockSeconds;

            // Face the camera forward direction for readable swings.
            var cam = ThirdPersonOrbitCamera.ActiveCamera;
            if (cam != null)
            {
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            }

            if (_animator != null) _animator.SetTrigger(AttackHash);

            // Timed hit window — decoupled from animation events so it works with any clip.
            if (weapon != null && _hitWindowRoutine != null) StopCoroutine(_hitWindowRoutine);
            if (weapon != null)
            {
                _hitWindowRoutine = HitWindowRoutine();
                StartCoroutine(_hitWindowRoutine);
            }
        }

        private System.Collections.IEnumerator HitWindowRoutine()
        {
            yield return new WaitForSeconds(attackLockSeconds * hitWindowOpenAt);
            weapon.OpenHitWindow();
            yield return new WaitForSeconds(attackLockSeconds * (hitWindowCloseAt - hitWindowOpenAt));
            weapon.CloseHitWindow();
        }

        private void Update()
        {
            if (!IsAttacking) return;
            _lockTimer -= Time.deltaTime;
            if (_lockTimer <= 0f)
            {
                IsAttacking = false;
                _controller.ControlLocked = false;
            }
        }

        /// <summary>Called by RestartManager.</summary>
        public void ResetState()
        {
            IsAttacking = false;
            _controller.ControlLocked = false;
            if (weapon != null) weapon.CloseHitWindow();
        }
    }
}
