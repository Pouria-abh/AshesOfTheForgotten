using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Game.EditorTools
{
    // Explicit, repeatable editor action. Never modifies the original M1 scenes.
    public static class ArtPass011
    {
        private const string ScenePath = "Assets/DarkFantasy_ArtPass.unity";
        private const string Output = "Assets/DarkFantasy_ArtPass";
        private const string ProfilePath = Output + "/Atmosphere011.asset";
        private const string Materials = "Assets/_Game/Materials/";
        [MenuItem("Game/Art Pass/Apply 0.1.1 Atmosphere and Materials")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            { Debug.LogError("ArtPass scene is missing: " + ScenePath); return; }
            var skyCube = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/_Vendors/PolyHaven/hdri/misty_dawn_2k.hdr");
            var wallSource = AssetDatabase.LoadAssetAtPath<Material>(Materials + "MossyStoneWall.mat");
            var floorSource = AssetDatabase.LoadAssetAtPath<Material>(Materials + "MossyCobblestone.mat");
            if (skyCube == null || wallSource == null || floorSource == null)
            { Debug.LogError("ArtPass requires the existing HDRI cubemap and both PBR materials. Check imports."); return; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var sun = roots.FirstOrDefault(x => x.name == "Sun")?.GetComponent<Light>();
            var volume = roots.FirstOrDefault(x => x.name == "GlobalVolume")?.GetComponent<Volume>();
            var courtyard = roots.FirstOrDefault(x => x.name == "RuinedCourtyard");
            var ground = roots.FirstOrDefault(x => x.name == "Ground")?.GetComponent<Renderer>();
            if (sun == null || volume == null || courtyard == null || ground == null)
            { Debug.LogError("ArtPass scene roots differ from the supplied project. No changes applied."); return; }
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets", "DarkFantasy_ArtPass");
            Undo.RecordObject(sun, "ArtPass lighting");
            Undo.RecordObject(sun.transform, "ArtPass sun angle");
            sun.transform.rotation = Quaternion.Euler(24f, -35f, 0f);
            sun.useColorTemperature = false;
            sun.color = new Color(0.75f, 0.83f, 1f);
            sun.intensity = 3500f;
            sun.shadows = LightShadows.Soft;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            var visual = Get<VisualEnvironment>(profile);
            visual.skyType.Override(1); // HDRP HDRI sky unique ID
            var sky = Get<HDRISky>(profile);
            sky.hdriSky.Override(skyCube);
            sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
            sky.multiplier.Override(0.6f);
            sky.rotation.Override(120f);
            var exposure = Get<Exposure>(profile);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(9.5f);
            var fog = Get<Fog>(profile);
            fog.enabled.Override(true);
            fog.meanFreePath.Override(38f);
            fog.baseHeight.Override(-1f);
            fog.maximumHeight.Override(12f);
            fog.maxFogDistance.Override(100f);
            fog.color.Override(new Color(0.28f, 0.34f, 0.42f));
            // Optional HDRP fields are set through serialized properties to tolerate minor API differences.
            SetOptional(fog, "enableVolumetricFog", true);
            SetOptional(fog, "colorMode", 0); // constant color in HDRP
            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);
            var grade = Get<ColorAdjustments>(profile);
            grade.contrast.Override(12f);
            grade.saturation.Override(-22f);
            var bloom = Get<Bloom>(profile);
            bloom.intensity.Override(0.12f);
            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(0.18f);
            foreach (var component in profile.components) EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
            Undo.RecordObject(volume, "ArtPass volume");
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            volume.weight = 1f;
            var wall = Stone(wallSource, Output + "/Stone011.mat", 0.65f);
            var floor = Stone(floorSource, Output + "/Floor011.mat", 0.7f);
            Undo.RecordObject(ground, "ArtPass floor");
            ground.sharedMaterial = floor;
            int count = 0;
            foreach (var r in courtyard.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string name = m.name.ToLowerInvariant();
                    if (name.Contains("stone") || name.Contains("brick") || name.Contains("cobble"))
                    { mats[i] = wall; changed = true; }
                }
                if (changed) { Undo.RecordObject(r, "ArtPass stone"); r.sharedMaterials = mats; PrefabUtility.RecordPrefabInstancePropertyModifications(r); count++; }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            // Retain original build entries, but launch the art pass first.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(x => x.path != ScenePath)).ToArray();
            Debug.Log($"[ArtPass 0.1.1] Saved scene, profile and isolated stone materials. Updated {count} courtyard renderers. Test Game view and build before acceptance.");
        }
        private static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (p.TryGet<T>(out var c)) return c;
            c = p.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }
        private static void SetOptional(VolumeComponent c, string name, object value)
        {
            var so = new SerializedObject(c);
            var parameter = so.FindProperty(name);
            var v = parameter?.FindPropertyRelative("m_Value");
            var o = parameter?.FindPropertyRelative("m_OverrideState");
            if (v == null || o == null) { Debug.LogWarning("Optional HDRP parameter not found: " + name); return; }
            if (value is bool b) v.boolValue = b;
            else if (value is int i) v.intValue = i;
            o.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static Material Stone(Material source, string path, float worldScale)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(source);
            m.name = System.IO.Path.GetFileNameWithoutExtension(path);
            m.SetColor("_BaseColor", new Color(0.65f, 0.68f, 0.70f));
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.32f);
            if (m.HasProperty("_SmoothnessRemapMax")) m.SetFloat("_SmoothnessRemapMax", 0.55f);
            if (m.HasProperty("_UVBase") && m.HasProperty("_TexWorldScale"))
            {
                m.SetFloat("_UVBase", 5f); // HDRP Lit triplanar
                m.SetFloat("_TexWorldScale", worldScale);
                m.SetTextureScale("_BaseColorMap", Vector2.one);
                m.DisableKeyword("_MAPPING_PLANAR");
                m.EnableKeyword("_MAPPING_TRIPLANAR");
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
