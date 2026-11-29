using System;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Simple stamina pool: actions spend, time regenerates.
    /// Serialized so tuning happens in the inspector, not in code.
    /// </summary>
    public sealed class Stamina : MonoBehaviour
    {
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float regenPerSecond = 22f;
        [SerializeField] private float regenDelaySeconds = 0.6f;

        private float _current = -1f;

        /// <summary>Current stamina; lazily initialized so EditMode tests work without Awake.</summary>
        public float Current
        {
            get
            {
                if (_current < 0f) _current = maxStamina;
                return _current;
            }
            private set => _current = value;
        }

        public float Max => maxStamina;
        public float Normalized => maxStamina > 0f ? Current / maxStamina : 0f;

        private float _lastSpendTime = -999f;

        public event Action Depleted;

        private void Awake()
        {
            Current = maxStamina;
        }

        public bool CanAfford(float amount) => Current >= amount;

        /// <summary>Attempts to spend stamina; returns false when not enough is left.</summary>
        public bool TrySpend(float amount)
        {
            if (Current < amount) return false;
            Current -= amount;
            _lastSpendTime = Time.time;
            if (Current <= 0.001f)
            {
                Current = 0f;
                Depleted?.Invoke();
            }
            return true;
        }

        private void Update()
        {
            if (Time.time - _lastSpendTime >= regenDelaySeconds && Current < maxStamina)
            {
                Current = Mathf.Min(maxStamina, Current + regenPerSecond * Time.deltaTime);
            }
        }

        public void RestoreFull()
        {
            Current = maxStamina;
        }
    }
}
