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
            var weaponGo = new GameObject("Weapon");
            var enemy = new GameObject("Enemy");
            var other = new GameObject("Other");
            try
            {
                var weapon = weaponGo.AddComponent<MeleeWeapon>();
                enemy.transform.position = Vector3.forward * 0.5f;
                other.transform.position = Vector3.right * 0.5f;
                var health = enemy.AddComponent<Health>();
                var otherHealth = other.AddComponent<Health>();
                enemy.AddComponent<BoxCollider>();
                var child = new GameObject("SecondCollider", typeof(SphereCollider));
                child.transform.SetParent(enemy.transform, false);
                other.AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                weapon.OpenHitWindow();
                weapon.SendMessage("Update");
                weapon.SendMessage("Update");
                Assert.AreEqual(66f, health.Current, 0.01f);
                Assert.AreEqual(66f, otherHealth.Current, 0.01f);
                weapon.CloseHitWindow();
                weapon.SendMessage("Update");
                Assert.AreEqual(66f, health.Current, 0.01f);
                weapon.OpenHitWindow();
                weapon.SendMessage("Update");
                Assert.AreEqual(32f, health.Current, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(weaponGo);
                Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(other);
            }
        }
    }
}
