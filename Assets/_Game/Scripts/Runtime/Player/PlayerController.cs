using System.Collections;
using Game.Combat;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Game.Player
{
    /// <summary>
    /// Smooth camera-relative third-person movement with instant Roll dodge
    /// and a charged Ashen Firebolt spell (press E).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Stamina))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.8f;
        [SerializeField] private float sprintSpeed = 7.2f;
        [SerializeField] private float rotationSpeedDeg = 600f;
        [SerializeField] private float acceleration = 18f;

        [Header("Gravity")]
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float groundedStick = -2f;

        [Header("Dodge Roll")]
        [SerializeField] private float dodgeSpeed = 10.5f;
        [SerializeField] private float dodgeDuration = 0.52f;
        [SerializeField] private float dodgeStaminaCost = 22f;

        [Header("Ashen Firebolt Spell (E Key)")]
        [SerializeField] private float spellStaminaCost = 25f;
        [SerializeField] private float spellCooldown = 1.25f;
        [SerializeField] private float spellCastWindup = 0.40f;
        [SerializeField] private float spellDamage = 48f;
        [SerializeField] private float spellSpeed = 24f;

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
        private float _spellCooldownTimer;
        private bool _isCasting;
        private Coroutine _castRoutine;
        private Vector3 _dodgeDirection;

        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int DodgeStateHash = Animator.StringToHash("Base Layer.Dodge");
        private static readonly int AttackHash = Animator.StringToHash("Attack");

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
            if (_input != null) _input.DodgePressed += OnDodgePressed;
        }

        private void OnDisable()
        {
            if (_input != null) _input.DodgePressed -= OnDodgePressed;
            CancelCast();
            if (IsDodging) { IsDodging = false; ControlLocked = false; }
        }

        private void OnDodgePressed()
        {
            if (Time.timeScale <= 0f || _isCasting || (_combat != null && (_combat.IsGuarding || _combat.IsWeaponMenuOpen)) || (_health != null && _health.IsDead) || ControlLocked || IsDodging || !_controller.isGrounded) return;
            if (!_stamina.TrySpend(dodgeStaminaCost)) return;

            Vector3 moveInput = MoveInputWorldSpace();
            Vector3 dir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : transform.forward;

            IsDodging = true;
            ControlLocked = true;
            _dodgeTimer = dodgeDuration;
            _dodgeDirection = dir;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            _horizontalVelocity = dir * dodgeSpeed;

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                // CrossFade directly into Dodge (skipping the first 10% stand-to-roll windup) for zero lag!
                if (_animator.HasState(0, DodgeStateHash))
                    _animator.CrossFadeInFixedTime(DodgeStateHash, 0.04f, 0, 0.08f);
            }

            SpawnDashBurst(transform.position + Vector3.up * 0.4f);
        }

        private bool IsSpellKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.E)) return true;
#endif
            return false;
        }

        private void TryCastAshenFirebolt()
        {
            if (_isCasting || _spellCooldownTimer > 0f || ControlLocked || IsDodging || (_combat != null && (_combat.IsGuarding || _combat.IsWeaponMenuOpen))) return;
            if (!_stamina.TrySpend(spellStaminaCost)) return;

            _castRoutine = StartCoroutine(CastFireboltRoutine());
        }

        private IEnumerator CastFireboltRoutine()
        {
            _isCasting = true;
            ControlLocked = true;
            _horizontalVelocity = Vector3.zero;
            _spellCooldownTimer = spellCooldown + spellCastWindup;

            var locked = ThirdPersonOrbitCamera.LockedTarget;
            var cam = ThirdPersonOrbitCamera.ActiveCamera;
            Vector3 flatAim = locked != null
                ? locked.transform.position - transform.position
                : (cam != null ? cam.transform.forward : transform.forward);
            flatAim.y = 0f;
            if (flatAim.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flatAim.normalized, Vector3.up);

            if (_animator != null) _animator.SetTrigger(AttackHash);

            GameObject chargeVfx = SpawnCastChargeVFX(transform);

            float t = 0f;
            while (t < spellCastWindup)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / spellCastWindup);
                if (chargeVfx != null)
                {
                    chargeVfx.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1.15f, p);
                    chargeVfx.transform.Rotate(0f, 0f, 240f * Time.deltaTime, Space.Self);
                }
                yield return null;
            }

            if (chargeVfx != null) Destroy(chargeVfx);

            if (_health == null || !_health.IsDead)
            {
                locked = ThirdPersonOrbitCamera.LockedTarget;
                Vector3 spawnPos = transform.position + Vector3.up * 1.45f + transform.forward * 1.05f;
                Vector3 aimDir = locked != null
                    ? ((locked.transform.position + Vector3.up * 1.0f) - spawnPos).normalized
                    : (cam != null ? cam.transform.forward : transform.forward);

                AshenFirebolt.Spawn(spawnPos, aimDir, spellSpeed, spellDamage, transform, locked != null ? locked.transform : null);
            }

            _isCasting = false;
            ControlLocked = false;
            _castRoutine = null;
        }

        private void CancelCast()
        {
            if (_castRoutine != null) { StopCoroutine(_castRoutine); _castRoutine = null; }
            if (_isCasting) { _isCasting = false; ControlLocked = false; }
        }

        private static GameObject SpawnCastChargeVFX(Transform caster)
        {
            var root = new GameObject("SpellChargeSigil");
            root.transform.SetParent(caster, false);
            root.transform.localPosition = new Vector3(0f, 1.45f, 1.0f);
            root.transform.localRotation = Quaternion.identity;

            var lr = root.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            int segs = 28;
            lr.positionCount = segs;
            lr.startWidth = 0.045f;
            lr.endWidth = 0.045f;
            for (int i = 0; i < segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.45f, Mathf.Sin(a) * 0.45f, 0f));
            }
            lr.material = AshenFirebolt.GetSoftGlowMaterial();
            lr.startColor = new Color(1f, 0.72f, 0.25f);
            lr.endColor = new Color(1f, 0.35f, 0.08f);

            var light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.52f, 0.16f);
            light.intensity = 1100f;
            light.range = 8f;

            var ps = root.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.35f;
            main.startSpeed = -1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new Color(1f, 0.78f, 0.3f, 0.9f);
            var em = ps.emission;
            em.rateOverTime = 45f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.55f;
            root.GetComponent<ParticleSystemRenderer>().sharedMaterial = AshenFirebolt.GetSoftGlowMaterial();

            return root;
        }

        private Vector3 MoveInputWorldSpace()
        {
            var cam = ThirdPersonOrbitCamera.ActiveCamera;
            Vector2 input = _input != null ? _input.MoveVector : Vector2.zero;
            if (input.sqrMagnitude < 0.01f) return Vector3.zero;

            Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
            Vector3 right = cam != null ? cam.transform.right : transform.right;
            forward.y = 0f; right.y = 0f;
            forward.Normalize(); right.Normalize();

            return right * input.x + forward * input.y;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (_spellCooldownTimer > 0f) _spellCooldownTimer -= Time.deltaTime;

            if (_health != null && _health.IsDead)
            {
                CancelCast();
                _horizontalVelocity = Vector3.zero;
                IsDodging = false; ControlLocked = false;
                ApplyGravity();
                _controller.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
                if (_animator != null) _animator.SetFloat(MoveSpeedHash, 0f);
                return;
            }

            if (_input != null && _input.MouseLocked && IsSpellKeyPressed())
                TryCastAshenFirebolt();

            Vector3 moveInput = ControlLocked ? Vector3.zero : MoveInputWorldSpace();
            bool guarding = _combat != null && _combat.IsGuarding;
            bool sprinting = !guarding && !ControlLocked && _input != null && _input.SprintHeld && moveInput.sqrMagnitude > 0.01f;

            float targetSpeed = 0f;
            if (IsDodging)
            {
                _dodgeTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(_dodgeTimer / dodgeDuration);
                float speedCurve = Mathf.Lerp(1.2f, 0.3f, progress * progress);
                _horizontalVelocity = _dodgeDirection * (dodgeSpeed * speedCurve);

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
                    acceleration * Time.deltaTime * (targetSpeed > 0.01f ? 1f : 1.8f));
            }

            ApplyGravity();
            _controller.Move((_horizontalVelocity + new Vector3(0f, _verticalVelocity, 0f)) * Time.deltaTime);

            if (!ControlLocked && (_horizontalVelocity.sqrMagnitude > 0.2f || guarding || ThirdPersonOrbitCamera.LockedTarget != null))
            {
                var locked = ThirdPersonOrbitCamera.LockedTarget;
                var cam = ThirdPersonOrbitCamera.ActiveCamera;
                Vector3 facing = locked != null ? locked.transform.position - transform.position : guarding && cam != null ? cam.transform.forward : _horizontalVelocity;
                facing.y = 0;
                Quaternion target = facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing, Vector3.up) : transform.rotation;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotationSpeedDeg * Time.deltaTime);
            }

            if (_animator != null)
            {
                float normalized = (!IsDodging && targetSpeed > 0.01f) ? _horizontalVelocity.magnitude / sprintSpeed : 0f;
                _animator.SetFloat(MoveSpeedHash, normalized, 0.08f, Time.deltaTime);
            }
        }

        private void ApplyGravity()
        {
            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = groundedStick;
            _verticalVelocity += gravity * Time.deltaTime;
        }

        public void ResetState()
        {
            CancelCast();
            IsDodging = false;
            ControlLocked = false;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            if (_stamina != null) _stamina.RestoreFull();
        }

        private static void SpawnDashBurst(Vector3 pos)
        {
            var go = new GameObject("DashAshes");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.78f, 0.72f, 0.45f), new Color(1f, 0.55f, 0.2f, 0.5f));
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = AshenFirebolt.GetSoftGlowMaterial();
            ps.Play();
            Destroy(go, 0.9f);
        }
    }

    public sealed class AshenFirebolt : MonoBehaviour
    {
        private Vector3 _dir;
        private float _speed;
        private float _damage;
        private Transform _caster;
        private Transform _homingTarget;
        private float _life = 3.2f;
        private bool _detonated;
        private static Material _cachedGlowMat;

        public static Material GetSoftGlowMaterial()
        {
            if (_cachedGlowMat != null) return _cachedGlowMat;
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x - 31.5f) / 31.5f;
                    float dy = (y - 31.5f) / 31.5f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 2.2f);
                    pixels[y * 64 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            var shader = Shader.Find("HDRP/Unlit") ?? Shader.Find("Sprites/Default");
            _cachedGlowMat = new Material(shader);
            if (_cachedGlowMat.HasProperty("_UnlitColorMap")) _cachedGlowMat.SetTexture("_UnlitColorMap", tex);
            if (_cachedGlowMat.HasProperty("_UnlitColor")) _cachedGlowMat.SetColor("_UnlitColor", new Color(4.0f, 1.5f, 0.3f, 0.95f));
            _cachedGlowMat.SetFloat("_SurfaceType", 1f);
            _cachedGlowMat.SetFloat("_BlendMode", 1f);
            _cachedGlowMat.SetFloat("_DstBlend", 1f);
            _cachedGlowMat.SetFloat("_SrcBlend", 5f);
            _cachedGlowMat.SetFloat("_ZWrite", 0f);
            _cachedGlowMat.renderQueue = 3000;
            _cachedGlowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _cachedGlowMat.EnableKeyword("_BLENDMODE_ADD");
            return _cachedGlowMat;
        }

        public static void Spawn(Vector3 origin, Vector3 dir, float speed, float damage, Transform caster, Transform target)
        {
            var go = new GameObject("AshenFirebolt");
            go.transform.position = origin;
            var bolt = go.AddComponent<AshenFirebolt>();
            bolt._dir = dir;
            bolt._speed = speed;
            bolt._damage = damage;
            bolt._caster = caster;
            bolt._homingTarget = target;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.48f, 0.14f);
            light.intensity = 900f;
            light.range = 10f;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.28f, 0.05f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 55f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetSoftGlowMaterial();
        }

        private void Update()
        {
            if (_detonated) return;
            _life -= Time.deltaTime;
            if (_life <= 0f) { Detonate(transform.position); return; }

            if (_homingTarget != null)
            {
                Vector3 toTarget = (_homingTarget.position + Vector3.up * 1.0f - transform.position).normalized;
                _dir = Vector3.RotateTowards(_dir, toTarget, 2.2f * Time.deltaTime, 0f).normalized;
            }

            float step = _speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, 0.28f, _dir, out RaycastHit hit, step, ~0, QueryTriggerInteraction.Ignore))
            {
                if (_caster == null || (hit.transform != _caster && !hit.transform.IsChildOf(_caster)))
                {
                    Detonate(hit.point);
                    return;
                }
            }

            transform.position += _dir * step;
        }

        private void Detonate(Vector3 point)
        {
            _detonated = true;
            Collider[] cols = Physics.OverlapSphere(point, 2.6f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var col in cols)
            {
                if (_caster != null && (col.transform == _caster || col.transform.IsChildOf(_caster))) continue;
                var health = col.GetComponentInParent<Health>();
                if (health != null && !health.IsDead)
                    health.TakeDamage(_damage);
            }

            var boom = new GameObject("FireboltExplosion");
            boom.transform.position = point;
            var ps = boom.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(0.95f, 0.22f, 0.04f));
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            boom.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetSoftGlowMaterial();
            ps.Play();
            Destroy(boom, 1.0f);

            Destroy(gameObject);
        }
    }
}