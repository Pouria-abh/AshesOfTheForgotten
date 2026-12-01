using UnityEngine;

namespace Game.Combat
{
    public enum WeaponStyle { Longsword, Greatsword, Katana }

    // Gameplay profiles, independent of the current placeholder mesh and animation rig.
    public readonly struct AttackSpec
    {
        public readonly float Damage, Stamina, Duration, Reach, HalfAngle;
        public AttackSpec(float damage, float stamina, float duration, float reach, float halfAngle)
        {
            Damage = damage; Stamina = stamina; Duration = duration; Reach = reach; HalfAngle = halfAngle;
        }
    }

    public static class CombatRules
    {
        public static AttackSpec GetAttack(WeaponStyle style, bool heavy, int combo)
        {
            float bonus = heavy ? 1f : 1f + Mathf.Clamp(combo, 0, 2) * 0.1f;
            switch (style)
            {
                case WeaponStyle.Greatsword:
                    return heavy ? new AttackSpec(72, 38, 1.45f, 2.10f, 65) : new AttackSpec(46 * bonus, 26, 1.05f, 1.90f, 70);
                case WeaponStyle.Katana:
                    return heavy ? new AttackSpec(44, 27, 0.95f, 1.75f, 45) : new AttackSpec(24 * bonus, 13, 0.60f, 1.55f, 55);
                default:
                    return heavy ? new AttackSpec(52, 32, 1.15f, 1.85f, 55) : new AttackSpec(34 * bonus, 20, 0.85f, 1.70f, 60);
            }
        }
        public static bool Faces(Vector3 forward, Vector3 delta, float halfAngle)
        {
            forward.y = 0; delta.y = 0;
            return delta.sqrMagnitude < 0.0001f || Vector3.Dot(forward.normalized, delta.normalized) >= Mathf.Cos(halfAngle * Mathf.Deg2Rad);
        }
        public static bool InDodgeWindow(float elapsed, float duration) => elapsed >= duration * 0.12f && elapsed <= duration * 0.72f && duration > 0f;
        public static float GuardCost(float incoming) => Mathf.Max(0f, incoming * 0.8f);
        public static float GuardDamage(float incoming, bool paid, bool facing) => paid && facing ? incoming * 0.2f : incoming;

        // Ignore attacker and destination bodies, but not intervening world geometry.
        public static bool ClearPath(Transform from, Transform to, Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < 0.001f) return true;
            foreach (var hit in Physics.RaycastAll(start, delta / length, length, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform t = hit.collider.transform;
                if (t == from || t.IsChildOf(from) || t == to || t.IsChildOf(to)) continue;
                return false;
            }
            return true;
        }
    }
}
