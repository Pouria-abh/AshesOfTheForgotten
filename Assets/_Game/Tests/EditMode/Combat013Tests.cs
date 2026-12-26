using Game.Combat;
using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public class Combat013Tests
    {
        [Test]
        public void Styles_HaveDifferentSpeedDamageAndCost()
        {
            var fast = CombatRules.GetAttack(WeaponStyle.Katana, false, 0);
            var slow = CombatRules.GetAttack(WeaponStyle.Greatsword, false, 0);
            Assert.Less(fast.Duration, slow.Duration);
            Assert.Less(fast.Stamina, slow.Stamina);
            Assert.Less(fast.Damage, slow.Damage);
            var heavy = CombatRules.GetAttack(WeaponStyle.Longsword, true, 0);
            var light = CombatRules.GetAttack(WeaponStyle.Longsword, false, 0);
            Assert.Greater(heavy.Damage, light.Damage);
            Assert.Greater(heavy.Stamina, light.Stamina);
            Assert.Greater(CombatRules.GetAttack(WeaponStyle.Longsword, false, 2).Damage, light.Damage);
        }
        [Test]
        public void GuardAndDodge_RespectFacingAndTiming()
        {
            Assert.AreEqual(4f, CombatRules.GuardDamage(20f, true, true), 0.001f);
            Assert.AreEqual(20f, CombatRules.GuardDamage(20f, true, false), 0.001f);
            Assert.AreEqual(20f, CombatRules.GuardDamage(20f, false, true), 0.001f);
            Assert.AreEqual(16f, CombatRules.GuardCost(20f), 0.001f);
            Assert.IsFalse(CombatRules.InDodgeWindow(0f, 0.45f));
            Assert.IsTrue(CombatRules.InDodgeWindow(0.20f, 0.45f));
            Assert.IsFalse(CombatRules.InDodgeWindow(0.44f, 0.45f));
            Assert.IsTrue(CombatRules.Faces(Vector3.forward, Vector3.forward, 60f));
            Assert.IsFalse(CombatRules.Faces(Vector3.forward, Vector3.back, 60f));
        }
        [Test]
        public void LegacySword_FitsScaledFistAndIsIdempotent()
        {
            var player = new GameObject("Player");
            try
            {
                var arm = new GameObject("LowerArm.R").transform;
                arm.SetParent(player.transform, false);
                arm.localScale = new Vector3(3f, 5f, 7f);
                var fist = new GameObject("Fist.R").transform;
                fist.SetParent(arm, false);
                var sword = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                sword.name = "Sword";
                sword.SetParent(arm, false);
                // Mesh coordinates are one metre along each axis; use a child for a long sword.
                var model = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                model.SetParent(sword, false);
                model.localScale = new Vector3(.35f, 2f, .15f);
                Object.DestroyImmediate(sword.GetComponent<MeshFilter>());
                Object.DestroyImmediate(sword.GetComponent<MeshRenderer>());
                var euler = new Vector3(-90f, 0f, 0f);
                Assert.IsTrue(WeaponPresentation.FitLegacySword(player.transform, sword, .88f, euler, Vector3.zero));
                Assert.AreEqual(fist, sword.parent);
                Assert.IsTrue(WeaponPresentation.TryLocalBounds(sword, out Bounds bounds));
                Assert.AreEqual(.88f, sword.TransformVector(Vector3.up * bounds.size.y).magnitude, .001f);
                Assert.LessOrEqual(sword.TransformVector(Vector3.right * bounds.size.x).magnitude, .1601f);
                Vector3 grip = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * .075f, bounds.center.z);
                Assert.Less(Vector3.Distance(fist.position, sword.TransformPoint(grip)), .001f);
                Vector3 scale = sword.localScale;
                Assert.IsTrue(WeaponPresentation.FitLegacySword(player.transform, sword, .88f, euler, Vector3.zero));
                Assert.Less(Vector3.Distance(scale, sword.localScale), .001f);
            }
            finally { Object.DestroyImmediate(player); }
        }
        [Test]
        public void ProfiledHit_DoesNotHitBehindOrThroughWall()
        {
            var attacker = new GameObject("Attacker");
            var forward = new GameObject("Forward");
            var behind = new GameObject("Behind");
            var wall = new GameObject("Wall");
            try
            {
                var weapon = attacker.AddComponent<MeleeWeapon>();
                forward.transform.position = new Vector3(0, .8f, 1.4f);
                behind.transform.position = new Vector3(0, .8f, -1.4f);
                var a = forward.AddComponent<Health>();
                var c = behind.AddComponent<Health>();
                forward.AddComponent<BoxCollider>();
                behind.AddComponent<BoxCollider>();
                wall.transform.position = new Vector3(0, .9f, .65f);
                var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(1f, 2f, .1f);
                Physics.SyncTransforms();
                var spec = CombatRules.GetAttack(WeaponStyle.Longsword, false, 0);
                weapon.OpenHitWindow(spec, attacker.transform);
                Assert.AreEqual(100f, a.Current, .001f);
                Assert.AreEqual(100f, c.Current, .001f);
                weapon.CloseHitWindow();
                box.enabled = false; Physics.SyncTransforms();
                weapon.OpenHitWindow(spec, attacker.transform);
                weapon.SendMessage("Update");
                Assert.AreEqual(66f, a.Current, .001f);
                Assert.AreEqual(100f, c.Current, .001f);
            }
            finally { Object.DestroyImmediate(attacker); Object.DestroyImmediate(forward); Object.DestroyImmediate(behind); Object.DestroyImmediate(wall); }
        }
    }
}
