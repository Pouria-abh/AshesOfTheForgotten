using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Game.Combat;

namespace Game.EditorTools
{
    public static class PrefabBuilder
    {
        private const string FallbackKnightFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Knight_Male.fbx";
        private const string FallbackGoblinFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Goblin_Male.fbx";
        private const string FallbackSwordFbx = "Assets/_Vendors/KayKit_DungeonPack/Models/sword_rare.fbx";
        private const string TorchFbx = "Assets/_Vendors/KayKit_DungeonPack/Models/torchWall.fbx";

        private const string CustomWeaponsDir = "Assets/_Game/Weapons";
        private const string PrefabDir = "Assets/_Game/Prefabs";
        private const string MatDir = "Assets/_Game/Materials";

        [MenuItem("Game/M1/4. Build Prefabs")]
        public static void Build()
        {
            _matCache.Clear();
            Directory.CreateDirectory($"{PrefabDir}/Player");
            Directory.CreateDirectory($"{PrefabDir}/Enemies");
            Directory.CreateDirectory($"{PrefabDir}/Environment");
            Directory.CreateDirectory($"{PrefabDir}/VFX");

            GameObject arrowPrefab = BuildArrowPrefab();
            BuildPlayerPrefab(arrowPrefab);
            BuildEnemyPrefab();
            BuildTorchPrefab();

            AssetDatabase.SaveAssets();
            Debug.Log("[Prefabs] Prefabs built with Mixamo Paladin + 3m Mixamo Demon.");
        }

        private static readonly Dictionary<string, Material> _matCache = new();
        public static void FixRenderersPublic(GameObject root) => FixRenderers(root);

        public static Material ConvertMaterial(Material embedded)
        {
            if (embedded == null) return null;
            if (_matCache.TryGetValue(embedded.name, out var cached) && cached != null) return cached;

            var hdrp = new Material(Shader.Find("HDRP/Lit"));
            hdrp.name = embedded.name + "_HDRP";

            Texture mainTex = embedded.HasProperty("_MainTex") ? embedded.GetTexture("_MainTex") : null;
            if (mainTex == null && embedded.HasProperty("_BaseColorMap")) mainTex = embedded.GetTexture("_BaseColorMap");
            if (mainTex != null) hdrp.SetTexture("_BaseColorMap", mainTex);

            Texture bumpTex = embedded.HasProperty("_BumpMap") ? embedded.GetTexture("_BumpMap") : null;
            if (bumpTex != null)
            {
                hdrp.SetTexture("_NormalMap", bumpTex);
                hdrp.EnableKeyword("_NORMALMAP");
            }

            Color baseCol = embedded.HasProperty("_Color") ? embedded.color : Color.white;
            string lower = embedded.name.ToLower();

            if (mainTex == null && !lower.StartsWith("wep_"))
                baseCol = Color.Lerp(baseCol, baseCol * 0.78f, 0.65f);
            baseCol.a = 1f;
            hdrp.SetColor("_BaseColor", baseCol);

            float metal = 0f;
            float smooth = 0.28f;

            if (lower.Contains("brightsteel") || lower.Contains("edge")) { metal = 0.95f; smooth = 0.78f; }
            else if (lower.Contains("metal") || lower.Contains("armor") || lower.Contains("steel") || lower.Contains("iron") || lower.Contains("paladin")) { metal = 0.75f; smooth = 0.58f; }
            else if (lower.Contains("gold")) { metal = 0.88f; smooth = 0.62f; }
            else if (lower.Contains("wood") || lower.Contains("brown") || lower.Contains("leather") || lower.Contains("grip")) { metal = 0f; smooth = 0.22f; }
            else if (lower.Contains("cloth") || lower.Contains("pants") || lower.Contains("red") || lower.Contains("blue") || lower.Contains("purple") || lower.Contains("string")) { metal = 0f; smooth = 0.14f; }
            else if (lower.Contains("stone")) { metal = 0f; smooth = 0.20f; }

            hdrp.SetFloat("_Smoothness", smooth);
            hdrp.SetFloat("_Metallic", metal);

            Directory.CreateDirectory($"{MatDir}/Generated");
            string path = $"{MatDir}/Generated/{Sanitize(embedded.name)}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(hdrp, path);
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

        private static GameObject InstantiateModel(string fbxPath, Vector3 scale, bool unpack = false)
        {
            var model = (GameObject)AssetDatabase.LoadAssetAtPath(fbxPath, typeof(GameObject));
            if (model == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            if (unpack && PrefabUtility.IsPartOfPrefabInstance(instance))
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.transform.localScale = scale;
            FixRenderers(instance);
            return instance;
        }

        private static GameObject BuildArrowPrefab()
        {
            string arrowPath = $"{CustomWeaponsDir}/Weapon_Arrow.fbx";
            var arrowRoot = new GameObject("ArrowProjectile");
            if (File.Exists(arrowPath))
            {
                var meshObj = InstantiateModel(arrowPath, Vector3.one, unpack: true);
                if (meshObj != null)
                {
                    meshObj.transform.SetParent(arrowRoot.transform, false);
                    meshObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }
            else
            {
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.transform.SetParent(arrowRoot.transform, false);
                cyl.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                cyl.transform.localScale = new Vector3(0.03f, 0.45f, 0.03f);
                Object.DestroyImmediate(cyl.GetComponent<Collider>());
            }

            string outPath = $"{PrefabDir}/VFX/ArrowProjectile.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(arrowRoot, outPath);
            Object.DestroyImmediate(arrowRoot);
            return saved;
        }

        private static void BuildPlayerPrefab(GameObject arrowPrefab)
        {
            string paladinPath = AnimatorControllerBuilder.FindPaladinModelPath();
            bool usingMixamo = !string.IsNullOrEmpty(paladinPath);
            string modelPath = usingMixamo ? paladinPath : FallbackKnightFbx;

            var knight = InstantiateModel(modelPath, Vector3.one, unpack: true);

            var renderers = knight.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float height = bounds.size.y;
            if (height > 0.01f)
            {
                float s = (usingMixamo ? 1.90f : 2.05f) / height;
                knight.transform.localScale = usingMixamo ? Vector3.one * s : new Vector3(s * 0.84f, s, s * 0.84f);
            }

            var animator = knight.GetComponent<Animator>();
            if (animator == null) animator = knight.AddComponent<Animator>();
            animator.applyRootMotion = false;
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Animations/PlayerController.controller");
            if (controller != null) animator.runtimeAnimatorController = controller;

            if (usingMixamo)
            {
                Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(paladinPath).OfType<Avatar>().FirstOrDefault();
                if (avatar != null) animator.avatar = avatar;
            }

            Transform hand = FindBone(knight.transform,
                "mixamorig:RightHand", "RightHand", "Hand_R", "Hand.R", "Fist.R", "Fist_R", "RHand", "RightWrist")
                ?? knight.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name.ToLower().Contains("hand")
                                         && (t.name.ToLower().Contains("right") || t.name.ToLower().EndsWith("r")));

            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.90f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.45f;

            root.AddComponent<Health>();
            SetPrivate(root.GetComponent<Health>(), "maxHealth", 120f);
            root.AddComponent<Stamina>();
            root.AddComponent<Game.Player.GameInput>();
            root.AddComponent<Game.Player.PlayerController>();
            var combat = root.AddComponent<Game.Player.PlayerCombat>();
            root.AddComponent<Game.Audio.FootstepAudio>();
            root.AddComponent<Game.World.PauseController>();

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
            knight.name = usingMixamo ? "PaladinModel" : "KnightModel";

            var trailMat = new Material(Shader.Find("HDRP/Unlit"));
            trailMat.name = "TrailEmber";
            trailMat.SetColor("_UnlitColor", new Color(2.5f, 1.1f, 0.35f, 0.85f));
            string trailPath = $"{MatDir}/Generated/TrailEmber.mat";
            AssetDatabase.DeleteAsset(trailPath);
            AssetDatabase.CreateAsset(trailMat, trailPath);

            var swingClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/sword_attacks/sword.1.ogg");
            var impactClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/sword_clashes/sword_clash.1.ogg");

            if (hand != null)
            {
                Vector3 handWorldScale = hand.lossyScale;
                Vector3 invScale = new Vector3(
                    1f / Mathf.Max(0.0001f, Mathf.Abs(handWorldScale.x)),
                    1f / Mathf.Max(0.0001f, Mathf.Abs(handWorldScale.y)),
                    1f / Mathf.Max(0.0001f, Mathf.Abs(handWorldScale.z)));

                var weaponMount = new GameObject("WeaponMount");
                weaponMount.transform.SetParent(hand, false);
                weaponMount.transform.localPosition = Vector3.zero;
                weaponMount.transform.localRotation = Quaternion.identity;
                weaponMount.transform.localScale = invScale;

                Vector3 meleeEuler = new Vector3(-90f, 0f, 0f);

                MeleeWeapon longsword = AttachMeleeWeapon(weaponMount.transform, $"{CustomWeaponsDir}/Weapon_Longsword.fbx", "Arsenal_Longsword",
                    targetLengthMeters: 1.18f, 34f, 1.3f, new Vector3(0f, 0.65f, 0f), meleeEuler, trailMat, swingClip, impactClip);

                MeleeWeapon battleAxe = AttachMeleeWeapon(weaponMount.transform, $"{CustomWeaponsDir}/Weapon_BattleAxe.fbx", "Arsenal_BattleAxe",
                    targetLengthMeters: 1.25f, 52f, 1.45f, new Vector3(0f, 0.85f, 0f), meleeEuler, trailMat, swingClip, impactClip);

                MeleeWeapon warSpear = AttachMeleeWeapon(weaponMount.transform, $"{CustomWeaponsDir}/Weapon_WarSpear.fbx", "Arsenal_WarSpear",
                    targetLengthMeters: 2.05f, 40f, 2.25f, new Vector3(0f, 1.65f, 0f), meleeEuler, trailMat, swingClip, impactClip);

                GameObject bowObj = AttachBowWeapon(weaponMount.transform, $"{CustomWeaponsDir}/Weapon_RecurveBow.fbx", "Arsenal_RecurveBow", 1.35f, usingMixamo);

                SetPrivate(combat, "fitLegacySword", false);
                SetPrivate(combat, "weapon", longsword);
                SetPrivate(combat, "arsenalLongsword", longsword);
                SetPrivate(combat, "arsenalBattleAxe", battleAxe);
                SetPrivate(combat, "arsenalWarSpear", warSpear);
                SetPrivate(combat, "arsenalRecurveBow", bowObj);
                SetPrivate(combat, "arrowVisualPrefab", arrowPrefab);
            }

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Player/PlayerKnight.prefab");
            Object.DestroyImmediate(root);
        }

        private static MeleeWeapon AttachMeleeWeapon(
            Transform mount, string fbxPath, string goName, float targetLengthMeters, float damage, float hitRadius,
            Vector3 tipOffset, Vector3 localEuler, Material trailMat, AudioClip swingClip, AudioClip impactClip)
        {
            string actualPath = File.Exists(fbxPath) ? fbxPath : FallbackSwordFbx;
            var wep = InstantiateModel(actualPath, Vector3.one, unpack: true);
            if (wep == null) return null;

            var rs = wep.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 0.0001f) wep.transform.localScale = Vector3.one * (targetLengthMeters / maxDim);
            }

            wep.name = goName;
            wep.transform.SetParent(mount, false);
            wep.transform.localPosition = Vector3.zero;
            wep.transform.localRotation = Quaternion.Euler(localEuler);

            var hitCenter = new GameObject("HitCenter");
            hitCenter.transform.SetParent(wep.transform, false);
            hitCenter.transform.localPosition = tipOffset;

            var trail = hitCenter.AddComponent<TrailRenderer>();
            trail.time = 0.14f;
            trail.minVertexDistance = 0.05f;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.78f, 0.35f), 0f), new GradientColorKey(new Color(0.8f, 0.12f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = grad;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.09f), new Keyframe(1f, 0f));
            trail.material = trailMat;
            trail.emitting = false;

            var swingSrc = wep.AddComponent<AudioSource>();
            swingSrc.spatialBlend = 1f;
            swingSrc.playOnAwake = false;
            if (swingClip != null) swingSrc.clip = swingClip;

            var impactSrc = hitCenter.AddComponent<AudioSource>();
            impactSrc.spatialBlend = 1f;
            impactSrc.playOnAwake = false;
            if (impactClip != null) impactSrc.clip = impactClip;

            var melee = wep.AddComponent<MeleeWeapon>();
            SetPrivate(melee, "swingAudio", swingSrc);
            SetPrivate(melee, "impactAudio", impactSrc);
            SetPrivate(melee, "hitCenter", hitCenter.transform);
            SetPrivate(melee, "damage", damage);
            SetPrivate(melee, "hitRadius", hitRadius);

            return melee;
        }

        private static GameObject AttachBowWeapon(Transform mount, string fbxPath, string goName, float targetLengthMeters, bool usingMixamo)
        {
            GameObject bow = File.Exists(fbxPath) ? InstantiateModel(fbxPath, Vector3.one, unpack: true) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            var rs = bow.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 0.0001f) bow.transform.localScale = Vector3.one * (targetLengthMeters / maxDim);
            }

            bow.name = goName;
            bow.transform.SetParent(mount, false);
            bow.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            bow.transform.localRotation = usingMixamo ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(0f, 90f, 0f);
            foreach (var col in bow.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            bow.SetActive(false);
            return bow;
        }

        private static void BuildEnemyPrefab()
        {
            string demonPath = AnimatorControllerBuilder.FindDemonModelPath();
            bool usingMixamoDemon = !string.IsNullOrEmpty(demonPath);
            string modelPath = usingMixamoDemon ? demonPath : FallbackGoblinFbx;

            var enemyModel = InstantiateModel(modelPath, Vector3.one, unpack: true);

            // Towering 3.0m Demon silhouette (much larger than the 1.90m Paladin)
            float targetHeight = usingMixamoDemon ? 3.0f : 1.85f;
            var renderers = enemyModel.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float height = bounds.size.y;
            if (height > 0.01f)
            {
                float s = targetHeight / height;
                enemyModel.transform.localScale = usingMixamoDemon ? Vector3.one * s : new Vector3(s * 0.88f, s, s * 0.88f);
            }

            var animator = enemyModel.GetComponent<Animator>();
            if (animator == null) animator = enemyModel.AddComponent<Animator>();
            animator.applyRootMotion = false;
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Animations/EnemyController.controller");
            if (controller != null) animator.runtimeAnimatorController = controller;

            if (usingMixamoDemon)
            {
                Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(demonPath).OfType<Avatar>().FirstOrDefault();
                if (avatar != null) animator.avatar = avatar;
            }

            var root = new GameObject("EnemyGoblin");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.speed = usingMixamoDemon ? 4.2f : 3.6f;
            agent.acceleration = 12f;
            agent.stoppingDistance = usingMixamoDemon ? 2.4f : 1.7f;
            agent.radius = usingMixamoDemon ? 0.72f : 0.42f;
            agent.height = targetHeight;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = usingMixamoDemon ? 0.78f : 0.45f;
            col.height = targetHeight;
            col.center = new Vector3(0f, targetHeight * 0.5f, 0f);

            var health = root.AddComponent<Health>();
            SetPrivate(health, "maxHealth", usingMixamoDemon ? 180f : 75f);

            root.AddComponent<Game.Enemies.EnemyController>();
            var cue = root.AddComponent<AudioSource>();
            cue.spatialBlend = 1f;
            var shade = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Vendors/OGA_Sounds/enemy_cues/shade1.wav");
            if (shade != null) cue.clip = shade;
            cue.loop = false;
            cue.playOnAwake = false;

            enemyModel.transform.SetParent(root.transform, false);
            enemyModel.name = usingMixamoDemon ? "DemonModel" : "GoblinModel";

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Enemies/EnemyGoblin.prefab");
            Object.DestroyImmediate(root);
        }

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
            lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0.25f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.48f, 0.14f);
            light.intensity = 650f;
            light.range = 12f;
            light.shadows = LightShadows.Soft;

            var flicker = root.AddComponent<Game.World.TorchFlicker>();
            SetPrivate(flicker, "torchLight", light);
            SetPrivate(flicker, "baseIntensity", 650f);

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Environment/Torch.prefab");
            Object.DestroyImmediate(root);
        }

        public static Transform FindBone(Transform root, params string[] nameHints)
        {
            foreach (string hint in nameHints)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.Replace(" ", "").Replace("_", "").Equals(hint.Replace(" ", "").Replace("_", ""), System.StringComparison.OrdinalIgnoreCase))
                        return t;
            foreach (string hint in nameHints)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.ToLower().Contains(hint.ToLower()))
                        return t;
            return null;
        }

        private static void SetPrivate(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) return;
            switch (value)
            {
                case bool b when prop.propertyType == SerializedPropertyType.Boolean: prop.boolValue = b; break;
                case float f when prop.propertyType == SerializedPropertyType.Float: prop.floatValue = f; break;
                case int i when prop.propertyType == SerializedPropertyType.Integer: prop.intValue = i; break;
                case Object o when prop.propertyType == SerializedPropertyType.ObjectReference: prop.objectReferenceValue = o; break;
                case Object o when prop.propertyType == SerializedPropertyType.Generic && prop.type == "PPtr<$AudioClip>": prop.objectReferenceValue = o; break;
            }
            so.ApplyModifiedProperties();
        }

        private static void SetPrivate(Game.Audio.FootstepAudio target, string field, AudioClip[] clips)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null || !prop.isArray) return;
            prop.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedProperties();
        }
    }
}