using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>
    /// Central input facade built on the Input System package.
    /// Actions are defined in code so the project needs no generated .inputactions asset.
    /// Other components query this facade instead of talking to devices directly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameInput : MonoBehaviour
    {
        public static GameInput Current { get; private set; }

        private InputAction _move;
        private InputAction _sprint;
        private InputAction _dodge;
        private InputAction _lightAttack;
        private InputAction _pause;
        private InputAction _look;
        private InputAction _zoom;

        /// <summary>Raw camera-relative movement vector (x = right, y = forward), clamped to 1.</summary>
        public Vector2 MoveVector { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool GuardHeld { get; private set; }
        public bool HeavyPressed { get; private set; }
        public bool LockPressed { get; private set; }
        public int WeaponSlotPressed { get; private set; }
        public bool MouseLocked { get; private set; } = true;

        /// <summary>Raised once per dodge press.</summary>
        public event Action DodgePressed;
        /// <summary>Raised once per light-attack press.</summary>
        public event Action LightAttackPressed;
        /// <summary>Raised once per pause press.</summary>
        public event Action PausePressed;

        private void Awake()
        {
            Current = this;

            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            _sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");

            _dodge = new InputAction("Dodge", InputActionType.Button, "<Keyboard>/space");

            _lightAttack = new InputAction("LightAttack", InputActionType.Button, "<Mouse>/leftButton");

            _pause = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");

            _look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");

            _move.Enable();
            _sprint.Enable();
            _dodge.Enable();
            _lightAttack.Enable();
            _pause.Enable();
            _look.Enable();
            _zoom = new InputAction("Zoom", InputActionType.Value, "<Mouse>/scroll/y");
            _zoom.Enable();

            _dodge.performed += OnDodgePerformed;
            _lightAttack.performed += OnLightAttackPerformed;
            _pause.performed += OnPausePerformed;
        }

        private void OnDestroy()
        {
            if (_dodge != null) _dodge.performed -= OnDodgePerformed;
            if (_lightAttack != null) _lightAttack.performed -= OnLightAttackPerformed;
            if (_pause != null) _pause.performed -= OnPausePerformed;

            _move?.Dispose();
            _sprint?.Dispose();
            _dodge?.Dispose();
            _lightAttack?.Dispose();
            _pause?.Dispose();
            _look?.Dispose();
            _zoom?.Dispose();

            if (Current == this) Current = null;
        }

        private void OnDodgePerformed(InputAction.CallbackContext ctx)
        {
            if (!MouseLocked || Time.timeScale <= 0f || !ctx.ReadValueAsButton()) return;
            MoveVector = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            var mouse = Mouse.current;
            GuardHeld = mouse != null && mouse.rightButton.isPressed;
            DodgePressed?.Invoke();
        }

        private void OnLightAttackPerformed(InputAction.CallbackContext ctx)
        {
            if (MouseLocked && Time.timeScale > 0f && ctx.ReadValueAsButton()) LightAttackPressed?.Invoke();
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            if (ctx.ReadValueAsButton()) PausePressed?.Invoke();
        }

        private void Update()
        {
            MoveVector = MouseLocked ? Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            SprintHeld = MouseLocked && _sprint.IsPressed();
            bool live = MouseLocked && Time.timeScale > 0f;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            GuardHeld = live && mouse != null && mouse.rightButton.isPressed;
            HeavyPressed = live && keyboard != null && keyboard.fKey.wasPressedThisFrame;
            LockPressed = live && ((keyboard != null && keyboard.qKey.wasPressedThisFrame) || (mouse != null && mouse.middleButton.wasPressedThisFrame));
            WeaponSlotPressed = 0;
            if (live && keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) WeaponSlotPressed = 1;
                else if (keyboard.digit2Key.wasPressedThisFrame) WeaponSlotPressed = 2;
                else if (keyboard.digit3Key.wasPressedThisFrame) WeaponSlotPressed = 3;
            }
        }

        /// <summary>Mouse look delta this frame in pixels.</summary>
        public Vector2 ReadLookDelta()
        {
            Vector2 delta = _look.ReadValue<Vector2>();
            return MouseLocked ? delta : Vector2.zero;
        }

        public float ReadZoomDelta()
        {
            return MouseLocked && _zoom != null ? _zoom.ReadValue<float>() : 0f;
        }

        public void SetMouseLocked(bool locked)
        {
            MouseLocked = locked;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                if (locked) Cursor.lockState = CursorLockMode.Locked;
                else Cursor.lockState = CursorLockMode.None;
                Cursor.visible = !locked;
            }
        }
    }
}
