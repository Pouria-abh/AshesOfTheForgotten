using Game.Combat;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Game.Player
{
    public enum ArsenalWeaponType { Longsword = 0, BattleAxe = 1, WarSpear = 2, RecurveBow = 3 }

    [RequireComponent(typeof(Stamina))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private float lightAttackStaminaCost = 20f;
        [SerializeField] private float attackLockSeconds = 0.85f;
        [SerializeField, Range(0f, 1f)] private float hitWindowOpenAt = 0.25f;
        [SerializeField, Range(0f, 1f)] private float hitWindowCloseAt = 0.75f;
        [SerializeField] private MeleeWeapon weapon;
        [SerializeField] private WeaponStyle selectedStyle;

        [Header("4-Weapon Arsenal (Blender FBX)")]
        [SerializeField] private MeleeWeapon arsenalLongsword;
        [SerializeField] private MeleeWeapon arsenalBattleAxe;
        [SerializeField] private MeleeWeapon arsenalWarSpear;
        [SerializeField] private GameObject arsenalRecurveBow;
        [SerializeField] private GameObject arrowVisualPrefab;

        [Header("Legacy sword fit (Quaternius / KayKit)")]
        [SerializeField] private bool fitLegacySword = false;
        [SerializeField, Range(0.55f, 1.25f)] private float swordLengthMeters = 0.88f;
        [SerializeField] private Vector3 gripEuler = new Vector3(-90f, 0f, 0f);
        [SerializeField] private Vector3 gripOffset = Vector3.zero;
        [SerializeField] private MeleeWeapon[] weaponVariants;

        public WeaponStyle SelectedStyle => selectedStyle;
        public ArsenalWeaponType ActiveArsenalWeapon { get; private set; } = ArsenalWeaponType.Longsword;
        public bool IsWeaponMenuOpen { get; private set; }
        public bool IsAttacking { get; private set; }
        public bool IsGuarding => !IsWeaponMenuOpen && ActiveArsenalWeapon != ArsenalWeaponType.RecurveBow
                                  && _input != null && _input.MouseLocked && _input.GuardHeld
                                  && Time.timeScale > 0f && !IsAttacking && _controller != null
                                  && !_controller.IsDodging && !_controller.ControlLocked
                                  && (_health == null || !_health.IsDead);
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
        private float _bowCooldown;
        private float _oldAnimatorSpeed = 1f;

        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int AttackState = Animator.StringToHash("Base Layer.Attack");

        // Cached textures for sleek dark-fantasy Weapon Menu UI
        private static Texture2D _bgTex, _cardTex, _cardActiveTex, _borderTex;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stamina = GetComponent<Stamina>();
            _health = GetComponent<Health>();
            _animator = GetComponentInChildren<Animator>();
            if (weapon == null) weapon = GetComponentInChildren<MeleeWeapon>(true);
            if (arsenalLongsword == null) arsenalLongsword = weapon;

            if (fitLegacySword && weapon != null && weapon.name == "Sword")
                WeaponPresentation.FitLegacySword(transform, weapon.transform, swordLengthMeters, gripEuler, gripOffset);
        }

        private void OnEnable()
        {
            _input = GetComponent<GameInput>();
            if (_input == null) _input = GameInput.Current;
            if (_input != null) _input.LightAttackPressed += RequestLight;
            if (_health != null) _health.Died += OnDied;
        }

        private void Start()
        {
            EquipArsenal(ArsenalWeaponType.Longsword);
        }

        private void OnDied()
        {
            CloseWeaponMenu();
            ResetState();
            if (_animator != null && _animator.runtimeAnimatorController != null && _animator.HasState(0, Animator.StringToHash("Base Layer.Death")))
                _animator.CrossFadeInFixedTime("Base Layer.Death", 0.08f);
        }

        public void ResetAfterRespawn()
        {
            CloseWeaponMenu();
            ResetState();
            if (_animator != null && _animator.runtimeAnimatorController != null && _animator.HasState(0, Animator.StringToHash("Base Layer.Idle")))
                _animator.Play("Base Layer.Idle", 0, 0f);
        }

        private void OnDisable()
        {
            if (_input != null) _input.LightAttackPressed -= RequestLight;
            if (_health != null) _health.Died -= OnDied;
            CloseWeaponMenu();
            ResetState();
        }

        private void RequestLight() => _lightRequested = true;

        public void EquipArsenal(ArsenalWeaponType type)
        {
            ActiveArsenalWeapon = type;

            // Map to legacy WeaponStyle so existing HUD/combat rules stay happy
            selectedStyle = type switch
            {
                ArsenalWeaponType.BattleAxe => WeaponStyle.Greatsword,
                ArsenalWeaponType.WarSpear => WeaponStyle.Katana,
                _ => WeaponStyle.Longsword
            };

            SetWeaponActive(arsenalLongsword, type == ArsenalWeaponType.Longsword);
            SetWeaponActive(arsenalBattleAxe, type == ArsenalWeaponType.BattleAxe);
            SetWeaponActive(arsenalWarSpear, type == ArsenalWeaponType.WarSpear);
            if (arsenalRecurveBow != null) arsenalRecurveBow.SetActive(type == ArsenalWeaponType.RecurveBow);

            _activeWeapon = type switch
            {
                ArsenalWeaponType.Longsword => arsenalLongsword != null ? arsenalLongsword : weapon,
                ArsenalWeaponType.BattleAxe => arsenalBattleAxe != null ? arsenalBattleAxe : weapon,
                ArsenalWeaponType.WarSpear => arsenalWarSpear != null ? arsenalWarSpear : weapon,
                ArsenalWeaponType.RecurveBow => null,
                _ => weapon
            };
        }

        private static void SetWeaponActive(MeleeWeapon w, bool active)
        {
            if (w == null) return;
            if (!active) w.CloseHitWindow();
            w.gameObject.SetActive(active);
        }

        private void ToggleWeaponMenu()
        {
            if (IsWeaponMenuOpen) CloseWeaponMenu();
            else OpenWeaponMenu();
        }

        private void OpenWeaponMenu()
        {
            if (_health != null && _health.IsDead) return;
            IsWeaponMenuOpen = true;
            Time.timeScale = 0.12f; // Tactical slow-motion while choosing weapon
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void CloseWeaponMenu()
        {
            if (!IsWeaponMenuOpen) return;
            IsWeaponMenuOpen = false;
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private bool WasTabPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Tab)) return true;
#endif
            return false;
        }

        private int GetDirectWeaponKey()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) return 1;
                if (Keyboard.current.digit2Key.wasPressedThisFrame) return 2;
                if (Keyboard.current.digit3Key.wasPressedThisFrame) return 3;
                if (Keyboard.current.digit4Key.wasPressedThisFrame) return 4;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Alpha1)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha2)) return 2;
            if (Input.GetKeyDown(KeyCode.Alpha3)) return 3;
            if (Input.GetKeyDown(KeyCode.Alpha4)) return 4;
#endif
            return 0;
        }

        private void TryFireBow(bool heavyShot)
        {
            if (_bowCooldown > 0f || _controller == null || _controller.IsDodging || _controller.ControlLocked) return;
            float cost = heavyShot ? 24f : 14f;
            if (!_stamina.TrySpend(cost)) return;

            _bowCooldown = heavyShot ? 0.70f : 0.42f;

            var target = ThirdPersonOrbitCamera.LockedTarget;
            var cam = ThirdPersonOrbitCamera.ActiveCamera;
            Vector3 aimDir = target != null
                ? ((target.transform.position + Vector3.up * 1.1f) - (transform.position + Vector3.up * 1.45f)).normalized
                : (cam != null ? cam.transform.forward : transform.forward);

            Vector3 flat = aimDir; flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);

            // Spawn cleanly ahead of the player so it never collides with the player's own body
            Vector3 origin = transform.position + Vector3.up * 1.45f + aimDir * 1.1f;

            float speed = heavyShot ? 42f : 30f;
            float dmg = heavyShot ? 48f : 30f;
            ArrowProjectile.Spawn(origin, aimDir, speed, dmg, transform, arrowVisualPrefab);
        }

        private bool StartAttack(bool heavy, int combo)
        {
            if (_controller == null || _controller.IsDodging || _controller.ControlLocked || (_health != null && _health.IsDead) || IsGuarding || _activeWeapon == null) return false;
            _attack = CombatRules.GetAttack(selectedStyle, heavy, combo);
            float stamina = _attack.Stamina;
            _duration = _attack.Duration;

            if (ActiveArsenalWeapon == ArsenalWeaponType.Longsword && !heavy)
            { stamina = Mathf.Max(0f, lightAttackStaminaCost); _duration = Mathf.Max(0.1f, attackLockSeconds); }
            else if (ActiveArsenalWeapon == ArsenalWeaponType.BattleAxe)
            { stamina *= 1.15f; _duration *= 1.12f; }
            else if (ActiveArsenalWeapon == ArsenalWeaponType.WarSpear)
            { stamina *= 0.95f; _duration *= 0.92f; }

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
            if (_bowCooldown > 0f) _bowCooldown -= Time.deltaTime;
            bool light = _lightRequested; _lightRequested = false;

            if (_health != null && _health.IsDead) return;

            if (WasTabPressed() && !IsAttacking)
            {
                ToggleWeaponMenu();
                return;
            }

            int quickKey = GetDirectWeaponKey();
            if (quickKey > 0 && !IsAttacking && (_controller == null || !_controller.ControlLocked))
            {
                EquipArsenal((ArsenalWeaponType)(quickKey - 1));
                if (IsWeaponMenuOpen) CloseWeaponMenu();
                return;
            }

            if (IsWeaponMenuOpen || _input == null || Time.timeScale <= 0f) return;
            if (!_input.MouseLocked) light = false;

            if (ActiveArsenalWeapon == ArsenalWeaponType.RecurveBow)
            {
                if (_input.MouseLocked)
                {
                    if (_input.HeavyPressed) TryFireBow(true);
                    else if (light) TryFireBow(false);
                }
                return;
            }

            if (!IsAttacking)
            {
                if (!_input.MouseLocked) return;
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

        // ---------------------------------------------------------------- Dark-Fantasy Weapon Menu UI

        private static Texture2D MakeTex(Color col)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, col);
            t.Apply();
            return t;
        }

        private void EnsureGuiTextures()
        {
            if (_bgTex == null) _bgTex = MakeTex(new Color(0.05f, 0.05f, 0.07f, 0.86f));
            if (_cardTex == null) _cardTex = MakeTex(new Color(0.11f, 0.11f, 0.14f, 0.92f));
            if (_cardActiveTex == null) _cardActiveTex = MakeTex(new Color(0.28f, 0.18f, 0.09f, 0.96f));
            if (_borderTex == null) _borderTex = MakeTex(new Color(0.78f, 0.56f, 0.24f, 0.9f));
        }

        private void OnGUI()
        {
            EnsureGuiTextures();

            // Always show sleek bottom-center active weapon bar
            float barW = 540f, barH = 34f;
            float barX = (Screen.width - barW) * 0.5f;
            float barY = Screen.height - 46f;
            GUI.DrawTexture(new Rect(barX, barY, barW, barH), _bgTex);

            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };

            string[] shortNames = { "[1] Longsword", "[2] Battle Axe", "[3] War Spear", "[4] Recurve Bow" };
            float slotW = barW / 4f;
            for (int i = 0; i < 4; i++)
            {
                bool active = (int)ActiveArsenalWeapon == i;
                var r = new Rect(barX + i * slotW + 3f, barY + 3f, slotW - 6f, barH - 6f);
                if (active) GUI.DrawTexture(r, _cardActiveTex);
                labelStyle.normal.textColor = active ? new Color(1f, 0.84f, 0.45f) : new Color(0.75f, 0.75f, 0.78f, 0.8f);
                GUI.Label(r, shortNames[i], labelStyle);
            }

            // Tab Weapon Menu overlay
            if (!IsWeaponMenuOpen) return;

            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _bgTex);

            float panelW = 680f, panelH = 260f;
            float px = (Screen.width - panelW) * 0.5f;
            float py = (Screen.height - panelH) * 0.5f;

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22,
                fontStyle = FontStyle.Bold
            };
            titleStyle.normal.textColor = new Color(0.95f, 0.82f, 0.55f);
            GUI.Label(new Rect(px, py - 46f, panelW, 38f), "ARSENAL  ·  CHOOSE YOUR WEAPON  (TAB TO CLOSE)", titleStyle);

            var weapons = new[]
            {
                (ArsenalWeaponType.Longsword, "1 · LONGSWORD", "Balanced Speed\nDamage: 34\nReach: Medium\nGuard Enabled"),
                (ArsenalWeaponType.BattleAxe, "2 · BATTLE AXE", "Heavy Cleave\nDamage: 52\nReach: Medium\nHigh Impact"),
                (ArsenalWeaponType.WarSpear,  "3 · WAR SPEAR",  "Long Reach\nDamage: 40\nReach: Long\nFast Thrusts"),
                (ArsenalWeaponType.RecurveBow,"4 · RECURVE BOW","Ranged Precision\nDamage: 30 / 48\nLMB: Quick Shot\nF: Power Shot"),
            };

            float cardW = (panelW - 36f) / 4f;
            var btnTitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 14, fontStyle = FontStyle.Bold };
            var btnDesc = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
            btnDesc.normal.textColor = new Color(0.84f, 0.84f, 0.86f);

            for (int i = 0; i < weapons.Length; i++)
            {
                var (wType, wTitle, wDesc) = weapons[i];
                bool selected = ActiveArsenalWeapon == wType;
                Rect card = new Rect(px + i * (cardW + 12f), py, cardW, panelH);

                if (selected) GUI.DrawTexture(new Rect(card.x - 2, card.y - 2, card.width + 4, card.height + 4), _borderTex);
                GUI.DrawTexture(card, selected ? _cardActiveTex : _cardTex);

                btnTitle.normal.textColor = selected ? new Color(1f, 0.86f, 0.45f) : Color.white;
                GUI.Label(new Rect(card.x + 6, card.y + 18, card.width - 12, 30), wTitle, btnTitle);
                GUI.Label(new Rect(card.x + 8, card.y + 56, card.width - 16, 120), wDesc, btnDesc);

                if (GUI.Button(new Rect(card.x + 16, card.y + panelH - 46, card.width - 32, 32), selected ? "EQUIPPED" : "EQUIP"))
                {
                    EquipArsenal(wType);
                    CloseWeaponMenu();
                }
            }
        }
    }

    /// <summary>
    /// Physical 3D arrow projectile fired by the Recurve Bow with gravity arc and sticking on impact.
    /// </summary>
    public sealed class ArrowProjectile : MonoBehaviour
    {
        private Vector3 _velocity;
        private float _damage;
        private Transform _shooter;
        private bool _stuck;
        private float _life = 5f;

        public static void Spawn(Vector3 origin, Vector3 dir, float speed, float damage, Transform shooter, GameObject visualPrefab)
        {
            GameObject go = visualPrefab != null
                ? Instantiate(visualPrefab, origin, Quaternion.LookRotation(dir))
                : new GameObject("ArrowProjectile");

            go.transform.position = origin;
            go.transform.rotation = Quaternion.LookRotation(dir);
            go.transform.localScale = Vector3.one * 1.45f;

            var arrow = go.AddComponent<ArrowProjectile>();
            arrow._velocity = dir.normalized * speed;
            arrow._damage = damage;
            arrow._shooter = shooter;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.35f);
            light.intensity = 450f;
            light.range = 6f;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.25f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.07f), new Keyframe(1f, 0f));
            trail.material = AshenFirebolt.GetSoftGlowMaterial();
        }

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f) { Destroy(gameObject); return; }
            if (_stuck) return;

            _velocity += Vector3.down * (9.8f * Time.deltaTime);
            Vector3 step = _velocity * Time.deltaTime;

            if (Physics.Raycast(transform.position, step.normalized, out RaycastHit hit, step.magnitude + 0.15f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (_shooter == null || (hit.transform != _shooter && !hit.transform.IsChildOf(_shooter)))
                {
                    var health = hit.collider.GetComponentInParent<Health>();
                    if (health != null && !health.IsDead)
                    {
                        health.TakeDamage(_damage);
                        Destroy(gameObject);
                        return;
                    }

                    // Stick into stone/ground
                    transform.position = hit.point;
                    _stuck = true;
                    _life = 4f;
                    return;
                }
            }

            transform.position += step;
            if (_velocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(_velocity.normalized);
        }
    }
}