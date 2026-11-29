using System;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Minimal health component shared by player and enemies.
    /// Damage requests go through TakeDamage so invulnerability and death handling stay in one place.
    /// </summary>
    public sealed class Health : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private bool destroyOnDeath = false;

        private float _current = -1f;

        /// <summary>Current health; lazily initialized so EditMode tests and headless setups work without Awake.</summary>
        public float Current
        {
            get
            {
                if (_current < 0f) _current = maxHealth;
                return _current;
            }
            private set => _current = value;
        }

        public float Max => maxHealth;
        public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;
        public bool IsDead { get; private set; }

        /// <summary>Raised after damage is applied. Arguments: amount, remaining.</summary>
        public event Action<float, float> Damaged;
        /// <summary>Raised once when health reaches zero.</summary>
        public event Action Died;

        private void Awake()
        {
            Current = maxHealth;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;

            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount, Current);

            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
                if (destroyOnDeath) Destroy(gameObject);
            }
        }

        public void ResetToFull()
        {
            Current = maxHealth;
            IsDead = false;
        }
    }
}
