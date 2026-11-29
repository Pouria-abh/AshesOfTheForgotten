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
    public sealed class GameInput : MonoBehaviour
    {
        public static GameInput Current { get; private set; }

        private InputAction _move;
        private InputAction _sprint;
        private InputAction _dodge;
        private InputAction _lightAttack;
        private InputAction _pause;
        private InputAction _look;

        /// <summary>Raw camera-relative movement vector (x = right, y = forward), clamped to 1.</summary>
        public Vector2 MoveVector { get; private set; }
        public bool SprintHeld { get; private set; }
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

            _dodge.performed += OnDodgePerformed;
            _lightAttack.performed += OnLightAttackPerformed;
            _pause.performed += OnPausePerformed;
        }

        private void OnDestroy()
        {
            if (_dodge != null) _dodge.performed -= OnDodgePerformed;
            if (_lightAttack != null) _lightAttack.performed -= OnLightAttackPerformed;
            if (_pause != null) _pause.performed -= OnPausePerformed;

            _move?.Disable();
            _sprint?.Disable();
            _dodge?.Disable();
            _lightAttack?.Disable();
            _pause?.Disable();
            _look?.Disable();

            if (Current == this) Current = null;
        }

        private void OnDodgePerformed(InputAction.CallbackContext ctx)
        {
            if (ctx.ReadValueAsButton()) DodgePressed?.Invoke();
        }

        private void OnLightAttackPerformed(InputAction.CallbackContext ctx)
        {
            if (ctx.ReadValueAsButton()) LightAttackPressed?.Invoke();
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            if (ctx.ReadValueAsButton()) PausePressed?.Invoke();
        }

        private void Update()
        {
            MoveVector = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            SprintHeld = _sprint.IsPressed();
        }

        /// <summary>Mouse look delta this frame in pixels.</summary>
        public Vector2 ReadLookDelta()
        {
            Vector2 delta = _look.ReadValue<Vector2>();
            return MouseLocked ? delta : Vector2.zero;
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
