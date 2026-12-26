using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds the HDRP material library used by M1 scenes:
    /// - PBR materials from Poly Haven maps (mask map composed on CPU from the ARM jpg).
    /// - Flat color materials for characters/props with tuned metallic/smoothness.
    /// Re-running overwrites the generated assets deterministically.
    /// </summary>
    public static class MaterialLibraryBuilder
    {
        private const string OutDir = "Assets/_Game/Materials";
        private const string TexDir = "Assets/_Game/Environment/Textures";
        private const string VendorTex = "Assets/_Vendors/PolyHaven";

        private static readonly Color ArmorDark = new Color(0.14f, 0.15f, 0.18f, 1f);
        private static readonly Color ArmorSteel = new Color(0.42f, 0.45f, 0.50f, 1f);
        private static readonly Color ClothCrimson = new Color(0.32f, 0.07f, 0.07f, 1f);
        private static readonly Color SkinTone = new Color(0.80f, 0.63f, 0.51f, 1f);
        private static readonly Color GoblinSkin = new Color(0.36f, 0.45f, 0.28f, 1f);
        private static readonly Color GoblinCloth = new Color(0.22f, 0.17f, 0.12f, 1f);
        private static readonly Color CursedBlade = new Color(0.08f, 0.08f, 0.11f, 1f);
        private static readonly Color CursedGlow = new Color(0.95f, 0.22f, 0.06f, 1f);
        private static readonly Color TorchWood = new Color(0.20f, 0.12f, 0.07f, 1f);
        private static readonly Color Ember = new Color(1f, 0.52f, 0.12f, 1f);

        [MenuItem("Game/M1/2. Build Materials")]
        public static void Build()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(TexDir);

            // Damp cobblestone reflects warm torchlight; walls stay rougher with crisp normals.
            BuildPbrFromPolyHaven("MossyCobblestone", "mossy_cobblestone", tiling: 12f, normalScale: 1.45f, smoothMin: 0.18f, smoothMax: 0.68f);
            BuildPbrFromPolyHaven("CastleBrickBroken", "castle_brick_broken_06", tiling: 3.5f, normalScale: 1.4f, smoothMin: 0.08f, smoothMax: 0.45f);
            BuildPbrFromPolyHaven("MossyStoneWall", "mossy_stone_wall", tiling: 3f, normalScale: 1.35f, smoothMin: 0.1f, smoothMax: 0.5f);

            Flat("Char_ArmorDark", ArmorDark, smooth: 0.48f, metal: 0.78f);
            Flat("Char_ArmorSteel", ArmorSteel, smooth: 0.62f, metal: 0.88f);
            Flat("Char_ClothCrimson", ClothCrimson, smooth: 0.15f, metal: 0f);
            Flat("Char_Skin", SkinTone, smooth: 0.22f, metal: 0f);
            Flat("Char_GoblinSkin", GoblinSkin, smooth: 0.28f, metal: 0f);
            Flat("Char_GoblinCloth", GoblinCloth, smooth: 0.15f, metal: 0f);
            Flat("Prop_TorchWood", TorchWood, smooth: 0.18f, metal: 0f);
            Flat("Prop_Wood", new Color(0.30f, 0.20f, 0.12f, 1f), smooth: 0.22f, metal: 0f);
            Flat("Prop_MetalDark", new Color(0.18f, 0.19f, 0.22f, 1f), smooth: 0.55f, metal: 0.85f);
            Flat("Prop_StoneGrey", new Color(0.42f, 0.42f, 0.43f, 1f), smooth: 0.25f, metal: 0f);

            // Cursed greatsword: dark polished steel + glowing ember runes that catch HDRP Bloom.
            var blade = Flat("Weapon_CursedBlade", CursedBlade, smooth: 0.68f, metal: 0.9f);
            blade.SetColor("_EmissiveColor", CursedGlow * 3.2f);
            blade.SetFloat("_EmissiveIntensity", 3.2f);
            blade.EnableKeyword("_EMISSIVE_COLOR_MAP");

            var glow = Flat("VFX_Ember", Ember, smooth: 1f, metal: 0f);
            glow.SetColor("_EmissiveColor", Ember * 8f);
            glow.SetFloat("_EmissiveIntensity", 8f);

            AssetDatabase.SaveAssets();
            Debug.Log("[MatLib] Materials built.");
        }

        private static void BuildPbrFromPolyHaven(
            string matName, string id, float tiling,
            float normalScale = 1.3f, float smoothMin = 0.1f, float smoothMax = 0.6f)
        {
            string diffPath = $"{VendorTex}/{id}/{id}_diff_2k.jpg";
            string norPath = $"{VendorTex}/{id}/{id}_nor_gl_2k.jpg";
            string armPath = $"{VendorTex}/{id}/{id}_arm_2k.jpg";
            string roughPath = $"{VendorTex}/{id}/{id}_rough_2k.jpg";

            if (!File.Exists(diffPath))
            {
                Debug.LogWarning($"[MatLib] Missing textures for {id} — skipping.");
                return;
            }

            Texture2D diff = ImportTexture(diffPath, srgb: true, smoothNormal: false);
            Texture2D nor = File.Exists(norPath) ? ImportTexture(norPath, srgb: false, smoothNormal: true) : null;
            Texture2D mask = File.Exists(armPath) ? ComposeMaskMap(armPath, $"{TexDir}/{id}_mask_512.png") : null;

            var mat = new Material(Shader.Find("HDRP/Lit"));
            mat.name = matName;
            mat.SetColor("_BaseColor", new Color(0.82f, 0.84f, 0.88f, 1f)); // slight cool tint for dark-fantasy mood
            mat.SetTexture("_BaseColorMap", diff);
            mat.SetVector("_BaseColorMap_ST", new Vector4(tiling, tiling, 0f, 0f));

            if (nor != null)
            {
                mat.SetTexture("_NormalMap", nor);
                mat.SetFloat("_NormalScale", normalScale);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
            }

            if (mask != null)
            {
                mat.SetTexture("_MaskMap", mask);
                mat.EnableKeyword("_MASKMAP");
                mat.SetFloat("_SmoothnessRemapMin", smoothMin);
                mat.SetFloat("_SmoothnessRemapMax", smoothMax);
                mat.SetFloat("_AORemapMin", 0.25f);
                mat.SetFloat("_AORemapMax", 1.0f);
            }
            else if (File.Exists(roughPath))
            {
                mat.SetFloat("_Smoothness", 0.35f);
            }

            SaveMaterial(mat, $"{OutDir}/{matName}.mat");
        }

        /// <summary>Compose an HDRP mask map PNG from the ARM jpg: R=metal(B), G=AO(R), B=0, A=1-rough(G).</summary>
        private static Texture2D ComposeMaskMap(string armPath, string outPath)
        {
            var arm = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!arm.LoadImage(File.ReadAllBytes(armPath))) return null;

            const int target = 512;
            var mask = new Texture2D(target, target, TextureFormat.RGBA32, false, true);
            Color[] src = arm.GetPixels();
            int sw = arm.width, sh = arm.height;
            Color[] dst = new Color[target * target];
            for (int y = 0; y < target; y++)
            {
                for (int x = 0; x < target; x++)
                {
                    int sx = Mathf.Clamp(x * sw / target, 0, sw - 1);
                    int sy = Mathf.Clamp(y * sh / target, 0, sh - 1);
                    Color c = src[sy * sw + sx];
                    dst[y * target + x] = new Color(c.b, c.r, 0f, 1f - c.g);
                }
            }
            mask.SetPixels(dst);
            mask.Apply();
            File.WriteAllBytes(outPath, mask.EncodeToPNG());
            Object.DestroyImmediate(arm);
            Object.DestroyImmediate(mask);

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(outPath);
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return imported;
        }

        private static Texture2D ImportTexture(string path, bool srgb, bool smoothNormal)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                bool changed = false;
                if (importer.sRGBTexture != srgb) { importer.sRGBTexture = srgb; changed = true; }
                if (smoothNormal && importer.textureType != TextureImporterType.NormalMap)
                { importer.textureType = TextureImporterType.NormalMap; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Flat(string name, Color color, float smooth, float metal)
        {
            var mat = new Material(Shader.Find("HDRP/Lit"));
            mat.name = name;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", metal);
            SaveMaterial(mat, $"{OutDir}/{name}.mat");
            return mat;
        }

        private static void SaveMaterial(Material mat, string path)
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
        }
    }
}