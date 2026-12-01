using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Game.Combat;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds the player, enemy and torch prefabs from vendor FBX models + generated materials.
    /// FBX embedded materials are Standard (Built-in) in HDRP projects — this builder clones them
    /// into HDRP/Lit materials (copying base color) so nothing renders pink.
    /// </summary>
    public static class PrefabBuilder
    {
        private const string KnightFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Knight_Male.fbx";
        private const string GoblinFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Goblin_Male.fbx";
        private const string SwordFbx = "Assets/_Vendors/KayKit_DungeonPack/Models/sword_rare.fbx";
        private const string TorchFbx = "Assets/_Vendors/KayKit_DungeonPack/Models/torchWall.fbx";

        private const string PrefabDir = "Assets/_Game/Prefabs";
        private const string MatDir = "Assets/_Game/Materials";

        [MenuItem("Game/M1/4. Build Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory($"{PrefabDir}/Player");
            Directory.CreateDirectory($"{PrefabDir}/Enemies");
            Directory.CreateDirectory($"{PrefabDir}/Environment");
            Directory.CreateDirectory($"{PrefabDir}/VFX");

            BuildPlayerPrefab();
            BuildEnemyPrefab();
            BuildTorchPrefab();

            AssetDatabase.SaveAssets();
            Debug.Log("[Prefabs] Prefabs built.");
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>
        /// Replaces Built-in Standard materials with HDRP/Lit clones (keeps base color,
        /// guesses smoothness/metal). Caches clones per embedded material name.
        /// </summary>
        private static readonly Dictionary<string, Material> _matCache = new();

        public static void FixRenderersPublic(GameObject root) => FixRenderers(root);

        public static Material ConvertMaterial(Material embedded)
        {
            if (embedded == null) return null;
            if (_matCache.TryGetValue(embedded.name, out var cached) && cached != null) return cached;

            var hdrp = new Material(Shader.Find("HDRP/Lit"));
            hdrp.name = embedded.name + "_HDRP";
            hdrp.SetColor("_BaseColor", embedded.HasProperty("_Color") ? embedded.color : Color.white);
            hdrp.SetFloat("_Smoothness", 0.35f);
            hdrp.SetFloat("_Metallic", embedded.name.ToLower().Contains("metal") ? 0.85f : 0f);

            Directory.CreateDirectory($"{MatDir}/Generated");
            AssetDatabase.CreateAsset(hdrp, $"{MatDir}/Generated/{Sanitize(embedded.name)}.mat");
            _matCache[embedded.name] = hdrp;
            return hdrp;
        }

        private static string Sanitize(string name) => string.Join("", name.Split(Path.GetInvalidFileNameChars()));

        private static void FixRenderers(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = renderer.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    shared[i] = ConvertMaterial(shared[i]);
                }
                renderer.sharedMaterials = shared;
            }
        }

        private static GameObject InstantiateModel(string fbxPath, Vector3 scale)
        {
            var model = (GameObject)AssetDatabase.LoadAssetAtPath(fbxPath, typeof(GameObject));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.localScale = scale;
            FixRenderers(instance);
            return instance;
        }

        private static AudioSource AddAudio(GameObject go, string clipPath, bool loop = false, bool playOnAwake = false)
        {
            var source = go.AddComponent<AudioSource>();
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip != null) source.clip = clip;
            source.loop = loop;
            source.playOnAwake = playOnAwake;
            source.spatialBlend = 1f;
            return source;
        }

        // ---------------------------------------------------------------- player

        private static void BuildPlayerPrefab()
        {
            var knight = InstantiateModel(KnightFbx, Vector3.one);

            // Measure and normalize height to 1.75 m.
            var renderers = knight.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0
                ? renderers[0].bounds
                : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float height = bounds.size.y;
            if (height > 0.01f)
                knight.transform.localScale = Vector3.one * (1.75f / height);

            // Animator + controller.
            var animator = knight.AddComponent<Animator>();
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Animations/PlayerController.controller");
            if (controller != null) animator.runtimeAnimatorController = controller;

            // Weapon hand bone. Rig naming differs per pack — log candidates so it stays debuggable.
            var handish = knight.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.ToLower().Contains("hand") || t.name.ToLower().Contains("arm"))
                .Select(t => t.name).Distinct().ToList();
            Debug.Log("[Prefabs] Hand/arm bone candidates: [" + string.Join(", ", handish.Take(20)) + "]");

            Transform hand = FindBone(knight.transform, "Fist.R", "Fist_R", "RightHand", "Hand_R", "Hand.R", "RHand", "RightWrist", "LowerArm.R", "LowerArm_R")
                             ?? knight.GetComponentsInChildren<Transform>(true)
                                 .FirstOrDefault(t => t.name.ToLower().Contains("hand")
                                                      && (t.name.ToLower().EndsWith("r") || t.name.ToLower().EndsWith("r1")
                                                          || t.name.ToLower().Contains("right")))
                             ?? knight.GetComponentsInChildren<Transform>(true)
                                 .FirstOrDefault(t => t.name.ToLower().Contains("hand"));
            Debug.Log("[Prefabs] Weapon hand bone: " + (hand != null ? hand.name : "NONE — sword at root"));

            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.4f;

            root.AddComponent<Health>();
            SetPrivate(root.GetComponent<Health>(), "maxHealth", 120f);
            root.AddComponent<Stamina>();
            root.AddComponent<Game.Player.GameInput>();
            root.AddComponent<Game.Player.PlayerController>();
            root.AddComponent<Game.Player.PlayerCombat>();
            root.AddComponent<Game.Audio.FootstepAudio>();
            root.AddComponent<Game.World.PauseController>();

            // Footstep audio source (2D-ish, low blend for armor steps).
            var steps = root.AddComponent<AudioSource>();
            steps.spatialBlend = 0.4f;
            var feet = root.GetComponent<Game.Audio.FootstepAudio>();
            SetPrivate((Object)feet, "source", steps);
            var footClips = new[]
            {
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/footsteps_stone/Fantozzi-StoneL1.ogg"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/footsteps_stone/Fantozzi-StoneR1.ogg"),
            };
            SetPrivate(feet, "walkClips", footClips);
            SetPrivate(feet, "sprintClips", footClips);

            knight.transform.SetParent(root.transform, false);
            knight.transform.localPosition = Vector3.zero;
            knight.name = "KnightModel";

            // Weapon: KayKit sword, rescaled, cursed material + trail.
            if (hand != null)
            {
                var sword = InstantiateModel(SwordFbx, Vector3.one);
                var swordRenderers = sword.GetComponentsInChildren<Renderer>(true);
                Bounds swordBounds = swordRenderers[0].bounds;
                foreach (var r in swordRenderers.Skip(1)) swordBounds.Encapsulate(r.bounds);
                float scale = 1.15f / Mathf.Max(0.05f, swordBounds.size.magnitude);
                sword.transform.localScale = Vector3.one * scale;

                // Dark cursed blade material + subtle glow.
                foreach (var r in swordRenderers)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var cursed = new Material(Shader.Find("HDRP/Lit"));
                        cursed.name = "CursedBladeGen";
                        cursed.SetColor("_BaseColor", new Color(0.10f, 0.10f, 0.13f));
                        cursed.SetFloat("_Smoothness", 0.6f);
                        cursed.SetFloat("_Metallic", 0.85f);
                        cursed.SetColor("_EmissiveColor", new Color(0.55f, 0.12f, 0.05f) * 1.5f);
                        AssetDatabase.CreateAsset(cursed, $"{MatDir}/Generated/CursedBlade_{i}.mat");
                        mats[i] = cursed;
                    }
                    r.sharedMaterials = mats;
                }

                // Trail along the blade.
                var trail = sword.AddComponent<TrailRenderer>();
                trail.time = 0.12f;
                trail.minVertexDistance = 0.06f;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.75f, 0.45f), 0f), new GradientColorKey(new Color(0.6f, 0.1f, 0.05f), 1f) },
                    new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = grad;
                trail.widthCurve = AnimationCurve.Constant(0f, 1f, 0.06f);
                var trailMat = new Material(Shader.Find("HDRP/Unlit"));
                trailMat.name = "TrailEmber";
                trailMat.SetColor("_UnlitColor", new Color(1f, 0.6f, 0.3f, 0.6f));
                AssetDatabase.CreateAsset(trailMat, $"{MatDir}/Generated/TrailEmber.mat");
                trail.material = trailMat;

                sword.transform.SetParent(hand, false);
                sword.transform.localPosition = Vector3.zero;
                sword.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                sword.name = "Sword";

                // MeleeWeapon on the sword root + hit center at the blade mid/tip.
                var melee = sword.AddComponent<Game.Combat.MeleeWeapon>();
                var hitCenter = new GameObject("HitCenter");
                hitCenter.transform.SetParent(sword.transform, false);
                hitCenter.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                var tipAudio = hitCenter.AddComponent<AudioSource>();
                tipAudio.spatialBlend = 1f;
                var swingClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/sword_attacks/sword.1.ogg");
                var impactClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/sword_clashes/sword_clash.1.ogg");
                var swingSrc = sword.AddComponent<AudioSource>();
                swingSrc.spatialBlend = 1f;
                if (swingClip != null) swingSrc.clip = swingClip;
                var impactSrc = tipAudio;
                if (impactClip != null) impactSrc.clip = impactClip;
                SetPrivate(melee, "swingAudio", swingSrc);
                SetPrivate(melee, "impactAudio", impactSrc);
                SetPrivate(melee, "hitCenter", hitCenter.transform);
                SetPrivate(melee, "damage", 34f);
                SetPrivate(melee, "hitRadius", 1.0f);
                SetPrivate(root.GetComponent<Game.Player.PlayerCombat>(), "weapon", melee);
                Game.Player.WeaponPresentation.FitLegacySword(root.transform, sword.transform, 0.88f, new Vector3(-90f, 0f, 0f), Vector3.zero);
                swingSrc.playOnAwake = false;
                impactSrc.playOnAwake = false;
                trail.emitting = false;
            }

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Player/PlayerKnight.prefab");
            Object.DestroyImmediate(root);
            Debug.Log("[Prefabs] PlayerKnight.prefab built.");
        }

        // ---------------------------------------------------------------- enemy

        private static void BuildEnemyPrefab()
        {
            var goblin = InstantiateModel(GoblinFbx, Vector3.one);

            var renderers = goblin.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float height = bounds.size.y;
            if (height > 0.01f)
                goblin.transform.localScale = Vector3.one * (1.45f / height);

            var animator = goblin.AddComponent<Animator>();
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Animations/EnemyController.controller");
            if (controller != null) animator.runtimeAnimatorController = controller;

            var root = new GameObject("EnemyGoblin");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.speed = 3.4f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 1.6f;
            agent.radius = 0.4f;
            agent.height = 1.45f;

            var health = root.AddComponent<Health>();
            SetPrivate(health, "maxHealth", 70f);

            root.AddComponent<Game.Enemies.EnemyController>();
            var cue = root.AddComponent<AudioSource>();
            cue.spatialBlend = 1f;
            var shade = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/enemy_cues/shade1.wav");
            if (shade != null) cue.clip = shade;
            cue.loop = false;
            cue.playOnAwake = false;

            goblin.transform.SetParent(root.transform, false);
            goblin.name = "GoblinModel";

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Enemies/EnemyGoblin.prefab");
            Object.DestroyImmediate(root);
            Debug.Log("[Prefabs] EnemyGoblin.prefab built.");
        }

        // ---------------------------------------------------------------- torch

        private static void BuildTorchPrefab()
        {
            var torch = InstantiateModel(TorchFbx, Vector3.one);
            var renderers = torch.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float scale = 1.1f / Mathf.Max(0.05f, bounds.size.y);
            torch.transform.localScale = Vector3.one * scale;

            var root = new GameObject("Torch");
            torch.transform.SetParent(root.transform, false);

            var lightGo = new GameObject("FlameLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.22f);
            light.intensity = 260f;  // HDRP point light unit: candela
            light.range = 9f;
            light.shadows = LightShadows.Soft;

            root.AddComponent<Game.World.TorchFlicker>();
            SetPrivate(root.GetComponent<Game.World.TorchFlicker>(), "torchLight", light);
            SetPrivate(root.GetComponent<Game.World.TorchFlicker>(), "baseIntensity", 320f);

            // Ember flame (small emissive quad is invisible-ish; a point light + flicker reads well enough).
            var audio = root.AddComponent<AudioSource>();
            audio.spatialBlend = 1f;
            audio.loop = true;
            var emberClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/ambience/wind_0.ogg");
            if (emberClip != null) audio.clip = emberClip;
            audio.volume = 0.25f;

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Environment/Torch.prefab");
            Object.DestroyImmediate(root);
            Debug.Log("[Prefabs] Torch.prefab built.");
        }

        // ---------------------------------------------------------------- utils

        public static Transform FindBone(Transform root, params string[] nameHints)
        {
            foreach (string hint in nameHints)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.Replace(" ", "").Replace("_", "").Equals(hint.Replace(" ", "").Replace("_", ""), System.StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            foreach (string hint in nameHints)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.ToLower().Contains(hint.ToLower()))
                        return t;
                }
            }
            return null;
        }

        private static void SetPrivate(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogWarning($"[Prefabs] Serialized field '{field}' not found on {target.GetType().Name}.");
                return;
            }
            switch (value)
            {
                case float f when prop.propertyType == SerializedPropertyType.Float: prop.floatValue = f; break;
                case int i when prop.propertyType == SerializedPropertyType.Integer: prop.intValue = i; break;
                case Object o when prop.propertyType == SerializedPropertyType.ObjectReference: prop.objectReferenceValue = o; break;
                case Object o when prop.propertyType == SerializedPropertyType.Generic && prop.type == "PPtr<$AudioClip>": prop.objectReferenceValue = o; break;
                default: Debug.LogWarning($"[Prefabs] Unsupported field type for '{field}'."); break;
            }
            so.ApplyModifiedProperties();
        }

        private static void SetPrivate(Game.Audio.FootstepAudio target, string field, AudioClip[] clips)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null || !prop.isArray)
            {
                Debug.LogWarning($"[Prefabs] Array field '{field}' not found.");
                return;
            }
            prop.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedProperties();
        }
    }
}
