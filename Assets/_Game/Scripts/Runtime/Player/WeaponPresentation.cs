using UnityEngine;

namespace Game.Player
{
    // Runtime repair for the existing KayKit sword mounted on the Quaternius skeleton.
    // Mesh bounds are available even when imported meshes are not CPU-readable.
    public static class WeaponPresentation
    {
        public static bool TryLocalBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                Bounds local = filter.sharedMesh.bounds;
                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                        (i & 2) == 0 ? local.min.y : local.max.y,
                        (i & 4) == 0 ? local.min.z : local.max.z);
                    Vector3 p = toRoot.MultiplyPoint3x4(corner);
                    if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return found;
        }
        public static Transform FindRightFist(Transform player)
        {
            foreach (var t in player.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Fist.R" || t.name == "Fist_R" || t.name == "FistR") return t;
            }
            return null;
        }
        public static bool FitLegacySword(Transform player, Transform sword, float length, Vector3 gripEuler, Vector3 gripOffset)
        {
            if (player == null || sword == null || !TryLocalBounds(sword, out Bounds bounds)) return false;
            // Known source mesh is longitudinal in local Y, with grip close to its lower end.
            if (bounds.size.y < 0.001f || bounds.size.y < bounds.size.x || bounds.size.y < bounds.size.z) return false;
            Transform hand = FindRightFist(player);
            if (hand == null) return false; // Do not alter unrelated custom rigs.
            Quaternion rotation = Quaternion.Euler(gripEuler);
            Vector3 axisScale = new Vector3(hand.TransformVector(rotation * Vector3.right).magnitude,
                hand.TransformVector(rotation * Vector3.up).magnitude,
                hand.TransformVector(rotation * Vector3.forward).magnitude);
            if (axisScale.x < 0.00001f || axisScale.y < 0.00001f || axisScale.z < 0.00001f) return false;
            length = Mathf.Clamp(length, 0.55f, 1.25f);
            float nominal = length / bounds.size.y;
            // Preserve a slim silhouette even for the chunky vendor mesh.
            float width = Mathf.Min(nominal, 0.16f / Mathf.Max(0.001f, bounds.size.x));
            float depth = Mathf.Min(nominal, 0.055f / Mathf.Max(0.001f, bounds.size.z));
            Vector3 scale = new Vector3(width / axisScale.x, nominal / axisScale.y, depth / axisScale.z);
            Vector3 grip = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.075f, bounds.center.z);
            sword.SetParent(hand, false);
            sword.localRotation = rotation;
            sword.localScale = scale;
            Vector3 palm = Vector3.zero;
            foreach (Transform child in hand)
            {
                if (child.name.EndsWith("_end", System.StringComparison.OrdinalIgnoreCase))
                {
                    palm = child.localPosition * 0.45f;
                    break;
                }
            }
            sword.localPosition = palm + gripOffset - rotation * Vector3.Scale(scale, grip);
            foreach (var trail in sword.GetComponentsInChildren<TrailRenderer>(true))
            {
                trail.emitting = false;
                trail.Clear();
                trail.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
                trail.widthMultiplier = 0.035f;
            }
            // Keep materials shared, and suppress the old intense emission only on the player sword.
            var block = new MaterialPropertyBlock();
            foreach (var renderer in sword.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.GetPropertyBlock(block);
                block.SetColor("_EmissiveColor", Color.black);
                renderer.SetPropertyBlock(block);
                block.Clear();
            }
            return true;
        }
    }
}
