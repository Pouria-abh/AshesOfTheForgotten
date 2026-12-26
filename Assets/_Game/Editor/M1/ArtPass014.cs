using System.IO;
using System.Linq;
using Game.Enemies;
using Game.Player;
using Game.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Safe art-direction pass focused on atmosphere and current placeholder characters.
    /// It edits the currently open scene only and never rebuilds or deletes existing scenes.
    /// </summary>
    public static class ArtPass014
    {
        private const string OutputRoot = "Assets/_Game/VisualPass014";
        private const string ProfilePath = OutputRoot + "/Atmosphere014.asset";
        private const string SkyPath = "Assets/_Vendors/PolyHaven/hdri/misty_dawn_2k.hdr";

        [MenuItem("Game/Art Pass/Apply 0.1.4 Atmosphere + Character Polish")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[0.1.4] No open scene. Open your gameplay scene first.");
                return;
            }

            EnsureFolders();

            var sun = FindSun(scene);
            if (sun != null) ConfigureSun(sun);
            else Debug.LogWarning("[0.1.4] No directional light found. Atmosphere pass skipped the sun setup.");

            var volume = FindOrCreateGlobalVolume(scene);
            var profile = EnsureProfile();
            ConfigureProfile(profile);
            volume.isGlobal = true;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);

            int torches = ConfigureTorches(scene);
            int knightCount = ApplyCharacters<PlayerController>(scene, CharacterVisualTuner.VisualRole.Knight, true);
            int enemyCount = ApplyCharacters<EnemyController>(scene, CharacterVisualTuner.VisualRole.Enemy, false);
            int weaponCount = ApplyWeapons(scene);
            int cameraTweaks = ConfigureCamera(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            SceneView.RepaintAll();

            Debug.Log($"[0.1.4] Atmosphere and character polish applied to '{scene.name}'. " +
                      $"Sun={(sun != null ? 1 : 0)}, torches={torches}, players={knightCount}, enemies={enemyCount}, weapons={weaponCount}, cameras={cameraTweaks}. " +
                      "Open Game view and press Play to review the darker art direction.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game")) return;
            if (!AssetDatabase.IsValidFolder(OutputRoot))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Game/VisualPass014"))
                    AssetDatabase.CreateFolder("Assets/_Game", "VisualPass014");
            }
        }

        private static Light FindSun(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var sunByName = root.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Directional && l.name == "Sun");
                if (sunByName != null) return sunByName;
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                var first = root.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Directional);
                if (first != null) return first;
            }
            return null;
        }

        private static void ConfigureSun(Light sun)
        {
            Undo.RecordObject(sun, "0.1.4 sun");
            Undo.RecordObject(sun.transform, "0.1.4 sun transform");
            sun.transform.rotation = Quaternion.Euler(18f, -28f, 0f);
            sun.useColorTemperature = false;
            sun.color = new Color(0.70f, 0.78f, 0.92f, 1f);
            sun.intensity = 2800f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            EditorUtility.SetDirty(sun);
        }

        private static Volume FindOrCreateGlobalVolume(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var existing = root.GetComponentsInChildren<Volume>(true).FirstOrDefault(v => v.isGlobal || v.name == "GlobalVolume");
                if (existing != null) return existing;
            }

            var go = new GameObject("GlobalVolume");
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.AddComponent<Volume>();
        }

        private static VolumeProfile EnsureProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            return profile;
        }

        private static void ConfigureProfile(VolumeProfile profile)
        {
            var skyCube = AssetDatabase.LoadAssetAtPath<Cubemap>(SkyPath);

            var visual = GetOrAdd<VisualEnvironment>(profile);
            visual.skyType.Override(1);

            var sky = GetOrAdd<HDRISky>(profile);
            if (skyCube != null) sky.hdriSky.Override(skyCube);
            sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
            sky.multiplier.Override(0.50f);
            sky.rotation.Override(115f);

            var exposure = GetOrAdd<Exposure>(profile);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(9.15f);

            var fog = GetOrAdd<Fog>(profile);
            fog.enabled.Override(true);
            fog.meanFreePath.Override(31f);
            fog.baseHeight.Override(-1f);
            fog.maximumHeight.Override(16f);
            fog.maxFogDistance.Override(75f);
            fog.color.Override(new Color(0.24f, 0.28f, 0.33f, 1f));
            OptionalBool(fog, "enableVolumetricFog", true);
            OptionalEnumConstant(fog, "colorMode");

            var tone = GetOrAdd<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            var grade = GetOrAdd<ColorAdjustments>(profile);
            grade.postExposure.Override(-0.05f);
            grade.contrast.Override(18f);
            grade.saturation.Override(-30f);

            var white = GetOrAdd<WhiteBalance>(profile);
            white.temperature.Override(-14f);
            white.tint.Override(-2f);

            var bloom = GetOrAdd<Bloom>(profile);
            bloom.intensity.Override(0.09f);
            bloom.threshold.Override(1.15f);

            var vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.23f);
            vignette.smoothness.Override(0.55f);
            vignette.rounded.Override(true);

            foreach (var component in profile.components)
                EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
        }

        private static int ConfigureTorches(Scene scene)
        {
            int changed = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                var lights = root.GetComponentsInChildren<Light>(true)
                    .Where(l => l.type == LightType.Point && l.name.ToLowerInvariant().Contains("torch"));
                foreach (var light in lights)
                {
                    Undo.RecordObject(light, "0.1.4 torch");
                    light.color = new Color(1f, 0.63f, 0.28f, 1f);
                    light.intensity = 620f;
                    light.range = Mathf.Max(light.range, 7f);
                    light.shadows = LightShadows.Soft;
                    if (light.GetComponent<Game.World.TorchFlicker>() == null)
                        light.gameObject.AddComponent<Game.World.TorchFlicker>();
                    EditorUtility.SetDirty(light);
                    changed++;
                }
            }
            return changed;
        }

        private static int ApplyCharacters<T>(Scene scene, CharacterVisualTuner.VisualRole role, bool configureChildren) where T : Component
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var marker in root.GetComponentsInChildren<T>(true))
                {
                    var owner = marker.gameObject;
                    var tuner = owner.GetComponent<CharacterVisualTuner>();
                    if (tuner == null) tuner = Undo.AddComponent<CharacterVisualTuner>(owner);
                    tuner.Role = role;
                    tuner.ApplyNow();
                    EditorUtility.SetDirty(tuner);
                    count++;

                    if (configureChildren && marker is PlayerController)
                    {
                        var combat = owner.GetComponent<PlayerCombat>();
                        if (combat != null) EditorUtility.SetDirty(combat);
                    }
                }
            }
            return count;
        }

        private static int ApplyWeapons(Scene scene)
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var weapon in root.GetComponentsInChildren<Game.Combat.MeleeWeapon>(true))
                {
                    var tuner = weapon.GetComponent<CharacterVisualTuner>();
                    if (tuner == null) tuner = Undo.AddComponent<CharacterVisualTuner>(weapon.gameObject);
                    tuner.Role = CharacterVisualTuner.VisualRole.Weapon;
                    tuner.ApplyNow();
                    EditorUtility.SetDirty(tuner);
                    count++;
                }
            }
            return count;
        }

        private static int ConfigureCamera(Scene scene)
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var cam in root.GetComponentsInChildren<ThirdPersonOrbitCamera>(true))
                {
                    var so = new SerializedObject(cam);
                    SetFloat(so, "distance", 4.6f);
                    SetFloat(so, "yawSpeedDegPerPx", 0.17f);
                    SetFloat(so, "pitchSpeedDegPerPx", 0.13f);
                    SetFloat(so, "minPitch", -28f);
                    SetFloat(so, "maxPitch", 54f);
                    SetVector3(so, "targetOffset", new Vector3(0f, 1.6f, 0f));
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(cam);
                    count++;
                }
            }
            return count;
        }

        private static void SetFloat(SerializedObject so, string fieldName, float value)
        {
            var prop = so.FindProperty(fieldName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Float)
                prop.floatValue = value;
        }

        private static void SetVector3(SerializedObject so, string fieldName, Vector3 value)
        {
            var prop = so.FindProperty(fieldName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Vector3)
                prop.vector3Value = value;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var component)) return component;
            component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void OptionalBool(VolumeComponent component, string fieldName, bool value)
        {
            var so = new SerializedObject(component);
            var property = so.FindProperty(fieldName);
            var valueProperty = property?.FindPropertyRelative("m_Value");
            var overrideProperty = property?.FindPropertyRelative("m_OverrideState");
            if (valueProperty == null || overrideProperty == null)
                return;
            valueProperty.boolValue = value;
            overrideProperty.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void OptionalEnumConstant(VolumeComponent component, string fieldName)
        {
            var so = new SerializedObject(component);
            var property = so.FindProperty(fieldName);
            var valueProperty = property?.FindPropertyRelative("m_Value");
            var overrideProperty = property?.FindPropertyRelative("m_OverrideState");
            if (valueProperty == null || overrideProperty == null || valueProperty.propertyType != SerializedPropertyType.Enum)
                return;
            for (int i = 0; i < valueProperty.enumNames.Length; i++)
            {
                if (valueProperty.enumNames[i].ToLowerInvariant().Contains("constant"))
                {
                    valueProperty.enumValueIndex = i;
                    overrideProperty.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    return;
                }
            }
        }
    }
}
