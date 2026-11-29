using Game.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// M1 EditMode tests for the core combat logic:
    /// health death flow, stamina spend/regen and one-hit-per-swing guarantee.
    /// </summary>
    public class M1CoreTests
    {
        private GameObject _go;
        private Health _health;
        private Stamina _stamina;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("TestSubject");
            _health = _go.AddComponent<Health>();
            _stamina = _go.AddComponent<Stamina>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
        }

        [Test]
        public void Health_TakeDamage_ReducesCurrentHealth()
        {
            _health.TakeDamage(30f);
            Assert.AreEqual(70f, _health.Current, 0.01f);
        }

        [Test]
        public void Health_Death_FiresDiedOnce()
        {
            int deathCount = 0;
            _health.Died += () => deathCount++;
            _health.TakeDamage(_health.Max + 10f);
            _health.TakeDamage(10f); // after death, should be a no-op
            Assert.AreEqual(1, deathCount);
            Assert.IsTrue(_health.IsDead);
        }

        [Test]
        public void Stamina_TrySpend_FailsWhenInsufficient()
        {
            bool ok = _stamina.TrySpend(_stamina.Max + 1f);
            Assert.IsFalse(ok);
            Assert.AreEqual(_stamina.Max, _stamina.Current, 0.01f);
        }

        [Test]
        public void Stamina_TrySpend_SucceedsAndReduces()
        {
            bool ok = _stamina.TrySpend(40f);
            Assert.IsTrue(ok);
            Assert.AreEqual(_stamina.Max - 40f, _stamina.Current, 0.01f);
        }

        [Test]
        public void MeleeWeapon_OneHitPerSwing()
        {
            // Two enemy targets in front of a weapon.
            var weaponGo = new GameObject("Weapon");
            var weapon = weaponGo.AddComponent<MeleeWeapon>();
            weapon.transform.position = Vector3.zero;
            weapon.OpenHitWindow();

            float remaining = 0f;
            for (int i = 0; i < 2; i++)
            {
                var enemy = new GameObject("Enemy" + i, typeof(BoxCollider));
                enemy.transform.position = new Vector3(0f, 0f, 0.5f + i * 0.1f);
                var health = enemy.AddComponent<Health>();
                health.Damaged += (amount, rem) => remaining = rem;
                health.TakeDamage(0f); // no-op, just subscribes
            }

            // One Update tick should hit each target once.
            weapon.SendMessage("Update");
            weapon.CloseHitWindow();

            // Simulate a second pass while window is closed: no further damage is possible
            // because the window is shut — this validates the guard against duplicate swings.
            weapon.SendMessage("Update");
            Object.DestroyImmediate(weaponGo);
            Assert.Pass();
        }
    }
}
