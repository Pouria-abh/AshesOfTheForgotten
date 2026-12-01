using UnityEngine;

namespace Game.Visual
{
    /// <summary>
    /// Runtime/editor-safe presentation filter that pushes the existing placeholder models
    /// away from bright toy-like colors and toward a darker semi-realistic palette.
    /// It uses material property blocks so imported vendor materials stay untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterVisualTuner : MonoBehaviour
    {
        public enum VisualRole
        {
            Knight,
            Enemy,
            Weapon
        }

        [SerializeField] private VisualRole role = VisualRole.Knight;
        [SerializeField] private bool includeInactiveChildren = true;
        [SerializeField, Range(0.5f, 1.2f)] private float valueMultiplier = 0.88f;
        [SerializeField, Range(0f, 1f)] private float saturationMultiplier = 0.65f;
        [SerializeField] private bool suppressEmission = true;

        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public VisualRole Role
        {
            get => role;
            set => role = value;
        }

        public void ApplyNow()
        {
            var renderers = GetComponentsInChildren<Renderer>(includeInactiveChildren);
            foreach (var renderer in renderers)
            {
                if (renderer == null || renderer is ParticleSystemRenderer || renderer is TrailRenderer)
                    continue;

                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = materials[i];
                    if (mat == null)
                        continue;

                    var source = GetSourceColor(mat);
                    var tuned = BuildTunedStyle(renderer.name, mat.name, source);

                    renderer.GetPropertyBlock(_block, i);
                    if (mat.HasProperty("_BaseColor")) _block.SetColor("_BaseColor", tuned.BaseColor);
                    if (mat.HasProperty("_Color")) _block.SetColor("_Color", tuned.BaseColor);
                    if (mat.HasProperty("_Metallic")) _block.SetFloat("_Metallic", tuned.Metallic);
                    if (mat.HasProperty("_Smoothness")) _block.SetFloat("_Smoothness", tuned.Smoothness);
                    if (suppressEmission)
                    {
                        if (mat.HasProperty("_EmissiveColor")) _block.SetColor("_EmissiveColor", Color.black);
                        if (mat.HasProperty("_EmissiveExposureWeight")) _block.SetFloat("_EmissiveExposureWeight", 0f);
                    }
                    renderer.SetPropertyBlock(_block, i);
                    _block.Clear();
                }
            }
        }

        private PresentationStyle BuildTunedStyle(string rendererName, string materialName, Color source)
        {
            string key = (rendererName + " " + materialName).ToLowerInvariant();
            var normalized = NormalizeColor(source);

            if (role == VisualRole.Weapon || ContainsAny(key, "sword", "blade", "weapon", "hilt", "guard", "pommel"))
                return new PresentationStyle(new Color(0.23f, 0.24f, 0.27f, 1f), 0.92f, 0.46f);

            switch (role)
            {
                case VisualRole.Knight:
                    if (ContainsAny(key, "cloth", "cape", "tabard", "scarf") || IsCloth(normalized))
                        return new PresentationStyle(new Color(0.24f, 0.08f, 0.08f, 1f), 0.02f, 0.27f);
                    if (ContainsAny(key, "belt", "boot", "glove", "strap", "leather") || IsLeather(normalized))
                        return new PresentationStyle(new Color(0.14f, 0.10f, 0.07f, 1f), 0.02f, 0.40f);
                    if (ContainsAny(key, "skin", "face", "head", "ear", "hand") || IsSkin(normalized))
                        return new PresentationStyle(new Color(0.57f, 0.50f, 0.44f, 1f), 0.0f, 0.30f);
                    if (ContainsAny(key, "hair", "beard"))
                        return new PresentationStyle(new Color(0.09f, 0.08f, 0.07f, 1f), 0.0f, 0.33f);
                    return normalized.grayscale < 0.32f
                        ? new PresentationStyle(new Color(0.16f, 0.17f, 0.19f, 1f), 0.85f, 0.37f)
                        : new PresentationStyle(new Color(0.39f, 0.41f, 0.45f, 1f), 0.92f, 0.46f);

                case VisualRole.Enemy:
                    if (ContainsAny(key, "cloth", "cape", "tabard") || IsCloth(normalized))
                        return new PresentationStyle(new Color(0.18f, 0.15f, 0.12f, 1f), 0.0f, 0.34f);
                    if (ContainsAny(key, "belt", "boot", "glove", "strap", "leather") || IsLeather(normalized))
                        return new PresentationStyle(new Color(0.13f, 0.10f, 0.08f, 1f), 0.0f, 0.40f);
                    if (ContainsAny(key, "skin", "face", "head", "ear", "hand") || IsEnemySkin(normalized))
                        return new PresentationStyle(new Color(0.31f, 0.36f, 0.29f, 1f), 0.0f, 0.25f);
                    return normalized.grayscale < 0.32f
                        ? new PresentationStyle(new Color(0.17f, 0.18f, 0.19f, 1f), 0.55f, 0.35f)
                        : new PresentationStyle(new Color(0.29f, 0.30f, 0.32f, 1f), 0.72f, 0.40f);

                default:
                    return new PresentationStyle(normalized, 0.0f, 0.35f);
            }
        }

        private Color NormalizeColor(Color source)
        {
            Color.RGBToHSV(source, out var h, out var s, out var v);
            s = Mathf.Clamp01(s * saturationMultiplier);
            v = Mathf.Clamp01(v * valueMultiplier);
            var c = Color.HSVToRGB(h, s, v);
            c.a = 1f;
            return c;
        }

        private static bool ContainsAny(string key, params string[] tokens)
        {
            foreach (var token in tokens)
            {
                if (key.Contains(token))
                    return true;
            }
            return false;
        }

        private static Color GetSourceColor(Material mat)
        {
            if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
            if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
            return new Color(0.5f, 0.5f, 0.5f, 1f);
        }

        private static bool IsCloth(Color c)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            return s > 0.35f && v < 0.45f && (h < 0.05f || h > 0.92f);
        }

        private static bool IsLeather(Color c)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            return h > 0.05f && h < 0.12f && s > 0.30f && v < 0.42f;
        }

        private static bool IsSkin(Color c)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            return h > 0.04f && h < 0.10f && s > 0.15f && s < 0.55f && v > 0.35f;
        }

        private static bool IsEnemySkin(Color c)
        {
            return c.g > c.r * 0.95f && c.g > c.b * 1.05f && c.grayscale > 0.18f;
        }

        private readonly struct PresentationStyle
        {
            public readonly Color BaseColor;
            public readonly float Metallic;
            public readonly float Smoothness;

            public PresentationStyle(Color baseColor, float metallic, float smoothness)
            {
                BaseColor = baseColor;
                Metallic = metallic;
                Smoothness = smoothness;
            }
        }
    }
}
