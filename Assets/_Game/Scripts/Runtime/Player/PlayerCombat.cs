using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(Stamina))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        // Keep serialized field names for all existing scenes/prefabs.
        [SerializeField] private float lightAttackStaminaCost = 20f;
        [SerializeField] private float attackLockSeconds = 0.85f;
        [SerializeField, Range(0f, 1f)] private float hitWindowOpenAt = 0.25f;
        [SerializeField, Range(0f, 1f)] private float hitWindowCloseAt = 0.75f;
        [SerializeField] private MeleeWeapon weapon;
        [SerializeField] private WeaponStyle selectedStyle;
        [Header("Legacy sword fit (Quaternius / KayKit)")]
        [SerializeField] private bool fitLegacySword = true;
        [SerializeField, Range(0.55f, 1.25f)] private float swordLengthMeters = 0.88f;
        [SerializeField] private Vector3 gripEuler = new Vector3(-90f, 0f, 0f);
        [SerializeField] private Vector3 gripOffset = Vector3.zero;
        // Optional authored variants, in Longsword / Greatsword / Katana order.
        [SerializeField] private MeleeWeapon[] weaponVariants;
        public WeaponStyle SelectedStyle => selectedStyle;
        public bool IsAttacking { get; private set; }
        public bool IsGuarding => _input != null && _input.MouseLocked && _input.GuardHeld && Time.timeScale > 0f && !IsAttacking && _controller != null && !_controller.IsDodging && !_controller.ControlLocked && (_health == null || !_health.IsDead);
        public int ComboStep => IsAttacking ? _combo + 1 : 0;
        public bool UsingHeavy { get; private set; }
        private GameInput _input;
        private PlayerController _controller;
        private Stamina _stamina;
        private Health _health;
        private Animator _animator;
        private MeleeWeapon _activeWeapon;
        private AttackSpec _attack;
        private float _elapsed, _duration;
        private int _combo;
        private bool _queued, _windowOpened, _windowClosed, _ownsLock, _lightRequested;
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int AttackState = Animator.StringToHash("Base Layer.Attack");
        private float _oldAnimatorSpeed = 1f;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stamina = GetComponent<Stamina>();
            _health = GetComponent<Health>();
            _animator = GetComponentInChildren<Animator>();
            if (weapon == null) weapon = GetComponentInChildren<MeleeWeapon>(true);
            if (fitLegacySword && weapon != null && weapon.name == "Sword")
            {
                if (!WeaponPresentation.FitLegacySword(transform, weapon.transform, swordLengthMeters, gripEuler, gripOffset))
                    Debug.LogWarning("[0.1.3] Legacy sword fit skipped: expected Fist.R and Y-longitudinal sword mesh. Check PlayerCombat grip settings.", this);
            }
        }
        private void OnEnable()
        {
            _input = GetComponent<GameInput>();
            if (_input == null) _input = GameInput.Current;
            if (_input != null) _input.LightAttackPressed += RequestLight;
            if (_health != null) _health.Died += OnDied;
        }
        private void Start() { Equip(selectedStyle); }
        private void OnDied()
        {
            ResetState();
            if (_animator != null && _animator.runtimeAnimatorController != null && _animator.HasState(0, Animator.StringToHash("Base Layer.Death")))
                _animator.CrossFadeInFixedTime("Base Layer.Death", 0.08f);
        }
        public void ResetAfterRespawn()
        {
            ResetState();
            if (_animator != null && _animator.runtimeAnimatorController != null && _animator.HasState(0, Animator.StringToHash("Base Layer.Idle")))
                _animator.Play("Base Layer.Idle", 0, 0f);
        }
        private void OnDisable()
        {
            if (_input != null) _input.LightAttackPressed -= RequestLight;
            if (_health != null) _health.Died -= OnDied;
            ResetState();
        }
        private void RequestLight() { _lightRequested = true; }
        private void Equip(WeaponStyle style)
        {
            selectedStyle = style;
            MeleeWeapon next = weapon;
            int index = (int)style;
            if (weaponVariants != null && index >= 0 && index < weaponVariants.Length && weaponVariants[index] != null) next = weaponVariants[index];
            if (weapon != null && weapon != next) { weapon.CloseHitWindow(); weapon.gameObject.SetActive(false); }
            if (weaponVariants != null)
                foreach (var variant in weaponVariants) if (variant != null && variant != next) { variant.CloseHitWindow(); variant.gameObject.SetActive(false); }
            _activeWeapon = next;
            if (_activeWeapon != null) _activeWeapon.gameObject.SetActive(true);
        }
        private bool StartAttack(bool heavy, int combo)
        {
            if (_controller == null || _controller.IsDodging || _controller.ControlLocked || (_health != null && _health.IsDead) || IsGuarding || _activeWeapon == null) return false;
            _attack = CombatRules.GetAttack(selectedStyle, heavy, combo);
            float stamina = _attack.Stamina;
            _duration = _attack.Duration;
            // Preserve scene-specific tuning for the original basic sword.
            if (selectedStyle == WeaponStyle.Longsword && !heavy) { stamina = Mathf.Max(0f, lightAttackStaminaCost); _duration = Mathf.Max(0.1f, attackLockSeconds); }
            if (!_stamina.TrySpend(stamina)) return false;
            IsAttacking = true; UsingHeavy = heavy; _combo = combo; _elapsed = 0; _queued = false; _windowOpened = false; _windowClosed = false;
            _controller.ControlLocked = true; _ownsLock = true;
            _controller.StopHorizontalMotion();
            var target = ThirdPersonOrbitCamera.LockedTarget;
            var cam = ThirdPersonOrbitCamera.ActiveCamera;
            Vector3 fwd = target != null ? target.transform.position - transform.position : cam != null ? cam.transform.forward : transform.forward;
            fwd.y = 0;
            if (fwd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _oldAnimatorSpeed = _animator.speed;
                _animator.speed = Mathf.Clamp(0.85f / _duration, 0.55f, 1.6f);
                if (_animator.HasState(0, AttackState)) _animator.CrossFadeInFixedTime(AttackState, 0.04f, 0, 0f);
                else _animator.SetTrigger(AttackHash);
            }
            return true;
        }
        private void Update()
        {
            bool light = _lightRequested; _lightRequested = false;
            if (_input == null || Time.timeScale <= 0f || (_health != null && _health.IsDead)) return;
            if (!_input.MouseLocked) light = false;
            if (!IsAttacking)
            {
                if (!_input.MouseLocked) return;
                if (_input.WeaponSlotPressed > 0 && _controller != null && !_controller.ControlLocked) Equip((WeaponStyle)(_input.WeaponSlotPressed - 1));
                if (_input.HeavyPressed) StartAttack(true, 0);
                else if (light) StartAttack(false, 0);
                return;
            }
            _elapsed += Time.deltaTime;
            if (light && !UsingHeavy && _combo < 2 && _elapsed >= _duration * 0.45f) _queued = true;
            float open = _duration * Mathf.Clamp01(UsingHeavy ? 0.48f : hitWindowOpenAt);
            float close = _duration * Mathf.Clamp01(Mathf.Max(UsingHeavy ? 0.75f : hitWindowCloseAt, open / _duration));
            if (!_windowOpened && _elapsed >= open)
            {
                _windowOpened = true;
                if (_activeWeapon != null) _activeWeapon.OpenHitWindow(_attack, transform);
            }
            if (!_windowClosed && _elapsed >= close)
            {
                _windowClosed = true;
                if (_activeWeapon != null) _activeWeapon.CloseHitWindow();
            }
            if (_elapsed >= _duration)
            {
                bool chain = _queued; int next = _combo + 1;
                ResetState();
                if (chain) StartAttack(false, next);
            }
        }
        public void ReceiveEnemyStrike(float amount, Transform source)
        {
            if (_health == null || _health.IsDead || amount <= 0f) return;
            if (_controller != null && _controller.DodgeInvulnerable) return;
            bool facing = source != null && CombatRules.Faces(transform.forward, source.position - transform.position, 70f);
            bool paid = false;
            if (IsGuarding && facing)
            {
                float cost = CombatRules.GuardCost(amount);
                paid = _stamina.TrySpend(cost);
                if (!paid) _stamina.TrySpend(_stamina.Current);
            }
            _health.TakeDamage(CombatRules.GuardDamage(amount, paid, facing));
        }
        public void ResetState()
        {
            if (_activeWeapon != null) _activeWeapon.CloseHitWindow();
            if (_ownsLock && _controller != null && !_controller.IsDodging) _controller.ControlLocked = false;
            if (IsAttacking && _animator != null) _animator.speed = _oldAnimatorSpeed;
            _ownsLock = false; IsAttacking = false; UsingHeavy = false; _combo = 0; _queued = false; _lightRequested = false;
        }
    }
}
