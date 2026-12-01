using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Camera-relative third-person movement with sprint and dodge roll.
    /// Movement is CharacterController based so slopes/steps behave uniformly.
    /// Animator parameters (when an Animator is attached):
    ///   MoveSpeed  float  — normalized locomotion speed
    ///   Dodge      trigger
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Stamina))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float sprintSpeed = 6.4f;
        [SerializeField] private float rotationSpeedDeg = 540f;
        [SerializeField] private float acceleration = 14f;

        [Header("Gravity")]
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float groundedStick = -2f;

        [Header("Dodge")]
        [SerializeField] private float dodgeSpeed = 9.5f;
        [SerializeField] private float dodgeDuration = 0.45f;
        [SerializeField] private float dodgeStaminaCost = 25f;

        [Header("Stamina costs")]
        [SerializeField] private float sprintDrainPerSecond = 14f;

        public bool IsDodging { get; private set; }
        public bool DodgeInvulnerable => IsDodging && CombatRules.InDodgeWindow(dodgeDuration - _dodgeTimer, dodgeDuration);
        public void StopHorizontalMotion() { _horizontalVelocity = Vector3.zero; }
        public bool ControlLocked { get; set; }

        private CharacterController _controller;
        private Stamina _stamina;
        private Health _health;
        private GameInput _input;
        private Animator _animator;
        private PlayerCombat _combat;

        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _dodgeTimer;
        private Vector3 _dodgeDirection;
        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int DodgeHash = Animator.StringToHash("Dodge");

        public Vector3 HorizontalVelocity => _horizontalVelocity;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _stamina = GetComponent<Stamina>();
            _health = GetComponent<Health>();
            _animator = GetComponentInChildren<Animator>();
            _combat = GetComponent<PlayerCombat>();
        }

        private void OnEnable()
        {
            _input = GameInput.Current != null ? GameInput.Current : GetComponent<GameInput>();
            if (_input != null)
            {
                _input.DodgePressed += OnDodgePressed;
            }
        }

        private void OnDisable()
        {
            if (_input != null) _input.DodgePressed -= OnDodgePressed;
            if (IsDodging) { IsDodging = false; ControlLocked = false; }
        }

        private void OnDodgePressed()
        {
            if (Time.timeScale <= 0f || (_combat != null && _combat.IsGuarding) || (_health != null && _health.IsDead) || ControlLocked || IsDodging || !_controller.isGrounded) return;
            if (!_stamina.TrySpend(dodgeStaminaCost)) return;

            Vector3 moveInput = MoveInputWorldSpace();
            Vector3 dir = moveInput.sqrMagnitude > 0.01f
                ? moveInput.normalized
                : transform.forward;

            IsDodging = true;
            ControlLocked = true;
            _dodgeTimer = dodgeDuration;
            _dodgeDirection = dir;
            _horizontalVelocity = dir * dodgeSpeed;

            if (_animator != null) _animator.SetTrigger(DodgeHash);
        }

        /// <summary>Converts the input vector into world space using the current camera basis.</summary>
        private Vector3 MoveInputWorldSpace()
        {
            var cam = ThirdPersonOrbitCamera.ActiveCamera;
            Vector2 input = _input != null ? _input.MoveVector : Vector2.zero;
            if (input.sqrMagnitude < 0.01f) return Vector3.zero;

            Vector3 forward, right;
            if (cam != null)
            {
                forward = cam.transform.forward;
                right = cam.transform.right;
            }
            else
            {
                forward = transform.forward;
                right = transform.right;
            }
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            return right * input.x + forward * input.y;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (_health != null && _health.IsDead)
            {
                _horizontalVelocity = Vector3.zero;
                IsDodging = false; ControlLocked = false;
                // Dead: only keep gravity so the body settles.
                ApplyGravity();
                _controller.Move(_horizontalVelocity * Time.deltaTime + new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
                if (_animator != null) _animator.SetFloat(MoveSpeedHash, 0f);
                return;
            }

            Vector3 moveInput = ControlLocked ? Vector3.zero : MoveInputWorldSpace();
            bool guarding = _combat != null && _combat.IsGuarding;
            bool sprinting = !guarding && !ControlLocked && _input != null && _input.SprintHeld
                             && moveInput.sqrMagnitude > 0.01f;

            float targetSpeed = 0f;
            if (IsDodging)
            {
                _dodgeTimer -= Time.deltaTime;
                _horizontalVelocity = _dodgeDirection * dodgeSpeed;
                if (_dodgeTimer <= 0f)
                {
                    _horizontalVelocity = Vector3.zero;
                    IsDodging = false;
                    ControlLocked = false;
                }
            }
            else
            {
                if (sprinting && !_stamina.TrySpend(sprintDrainPerSecond * Time.deltaTime))
                    sprinting = false;

                targetSpeed = guarding ? walkSpeed * 0.55f : sprinting ? sprintSpeed : walkSpeed;
                if (moveInput.sqrMagnitude < 0.01f) targetSpeed = 0f;
                Vector3 targetVelocity = moveInput.normalized * targetSpeed;
                _horizontalVelocity = Vector3.MoveTowards(
                    _horizontalVelocity, targetVelocity,
                    acceleration * Time.deltaTime * (targetSpeed > 0.01f ? 1f : 1.6f));
            }

            ApplyGravity();

            Vector3 motion = _horizontalVelocity * Time.deltaTime
                             + new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime;
            _controller.Move(motion);

            // Face movement direction while not locked in an action.
            if (!ControlLocked && (_horizontalVelocity.sqrMagnitude > 0.2f || guarding || ThirdPersonOrbitCamera.LockedTarget != null))
            {
                var locked = ThirdPersonOrbitCamera.LockedTarget;
                var cam = ThirdPersonOrbitCamera.ActiveCamera;
                Vector3 facing = locked != null ? locked.transform.position - transform.position : guarding && cam != null ? cam.transform.forward : _horizontalVelocity;
                facing.y = 0;
                Quaternion target = facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing, Vector3.up) : transform.rotation;
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, target, rotationSpeedDeg * Time.deltaTime);
            }

            if (_animator != null)
            {
                float normalized = targetSpeed > 0.01f
                    ? _horizontalVelocity.magnitude / sprintSpeed
                    : 0f;
                _animator.SetFloat(MoveSpeedHash, normalized, 0.1f, Time.deltaTime);
            }
        }

        private void ApplyGravity()
        {
            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = groundedStick;
            _verticalVelocity += gravity * Time.deltaTime;
        }

        /// <summary>Used by RestartManager to reset the body after death.</summary>
        public void ResetState()
        {
            IsDodging = false;
            ControlLocked = false;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            if (_stamina != null) _stamina.RestoreFull();
        }
    }
}
