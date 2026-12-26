using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    public static class AnimatorControllerBuilder
    {
        private const string MixamoPlayerDir = "Assets/_Game/Characters/Player";
        private const string MixamoEnemyDir = "Assets/_Game/Characters/Enemy";
        private const string FallbackKnightFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Knight_Male.fbx";
        private const string FallbackGoblinFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Goblin_Male.fbx";
        private const string OutDir = "Assets/_Game/Animations";

        [MenuItem("Game/M1/3. Build Animator Controllers")]
        public static void Build()
        {
            Directory.CreateDirectory(OutDir);

            // 1. Player (Mixamo Paladin)
            string paladinPath = FindPaladinModelPath();
            if (!string.IsNullOrEmpty(paladinPath))
            {
                var mixamoClips = SetupMixamoClips(MixamoPlayerDir, paladinPath);
                BuildPlayerController(mixamoClips);
                Debug.Log($"[Anim] Mixamo Paladin clips: [{string.Join(", ", mixamoClips.Select(c => c.name))}]");
            }
            else
            {
                EnsureLoopingClips(FallbackKnightFbx);
                BuildPlayerController(LoadClips(FallbackKnightFbx));
            }

            // 2. Enemy (Mixamo Demon)
            string demonPath = FindDemonModelPath();
            if (!string.IsNullOrEmpty(demonPath))
            {
                var demonClips = SetupMixamoClips(MixamoEnemyDir, demonPath);
                BuildEnemyController(demonClips);
                Debug.Log($"[Anim] Mixamo Demon clips: [{string.Join(", ", demonClips.Select(c => c.name))}]");
            }
            else
            {
                EnsureLoopingClips(FallbackGoblinFbx);
                BuildEnemyController(LoadClips(FallbackGoblinFbx));
                Debug.LogWarning("[Anim] Demon.fbx not found in Assets/_Game/Characters/Enemy — used fallback Goblin.");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Anim] Controllers built.");
        }

        public static string FindPaladinModelPath() => FindModelInDir(MixamoPlayerDir, "paladin");
        public static string FindDemonModelPath() => FindModelInDir(MixamoEnemyDir, "demon", "mutant", "warrok", "maw");

        private static string FindModelInDir(string dir, params string[] preferredKeywords)
        {
            if (!Directory.Exists(dir)) return null;
            var fbxs = Directory.GetFiles(dir, "*.fbx", SearchOption.TopDirectoryOnly)
                .Select(p => p.Replace("\\", "/"))
                .ToArray();

            foreach (string kw in preferredKeywords)
            {
                var match = fbxs.FirstOrDefault(p =>
                    Path.GetFileNameWithoutExtension(p).ToLower().Contains(kw) && HasSkinnedMesh(p));
                if (!string.IsNullOrEmpty(match)) return match;
            }
            return fbxs.FirstOrDefault(p => HasSkinnedMesh(p));
        }

        private static bool HasSkinnedMesh(string fbxPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            return go != null && go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        }

        private static AnimationClip[] SetupMixamoClips(string dir, string modelPath)
        {
            var modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (modelImporter != null)
            {
                bool dirty = false;
                if (modelImporter.animationType != ModelImporterAnimationType.Human)
                {
                    modelImporter.animationType = ModelImporterAnimationType.Human;
                    dirty = true;
                }
                if (modelImporter.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                {
                    modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    dirty = true;
                }
                if (dirty) modelImporter.SaveAndReimport();
            }

            Avatar modelAvatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();

            var collected = new List<AnimationClip>();
            var allFbxs = Directory.GetFiles(dir, "*.fbx", SearchOption.TopDirectoryOnly)
                .Select(p => p.Replace("\\", "/"));

            foreach (string fbxPath in allFbxs)
            {
                if (fbxPath.Equals(modelPath, System.StringComparison.OrdinalIgnoreCase)) continue;

                var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null) continue;

                string fileName = Path.GetFileNameWithoutExtension(fbxPath);
                string lower = fileName.ToLower();
                bool shouldLoop = lower.Contains("idle") || lower.Contains("walk") || lower.Contains("run") || lower.Contains("sprint");

                importer.animationType = ModelImporterAnimationType.Human;
                if (modelAvatar != null)
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = modelAvatar;
                }

                var clipDefs = importer.clipAnimations;
                if (clipDefs == null || clipDefs.Length == 0)
                    clipDefs = importer.defaultClipAnimations;

                if (clipDefs != null && clipDefs.Length > 0)
                {
                    for (int i = 0; i < clipDefs.Length; i++)
                    {
                        clipDefs[i].name = fileName;
                        clipDefs[i].loopTime = shouldLoop;
                        clipDefs[i].lockRootPositionXZ = false;
                        clipDefs[i].lockRootRotation = true;
                        clipDefs[i].lockRootHeightY = true;
                        clipDefs[i].keepOriginalOrientation = true;
                        clipDefs[i].keepOriginalPositionY = true;
                        clipDefs[i].keepOriginalPositionXZ = false;
                    }
                    importer.clipAnimations = clipDefs;
                }

                importer.SaveAndReimport();
                collected.AddRange(LoadClips(fbxPath));
            }

            return collected.ToArray();
        }

        private static void EnsureLoopingClips(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            bool changed = false;
            for (int i = 0; i < clips.Length; i++)
            {
                string lower = clips[i].name.ToLower();
                bool shouldLoop = lower.Contains("idle") || lower.Contains("walk") || lower.Contains("run") || lower.Contains("sprint");
                if (clips[i].loopTime != shouldLoop)
                {
                    clips[i].loopTime = shouldLoop;
                    changed = true;
                }
            }

            if (changed || importer.clipAnimations == null || importer.clipAnimations.Length == 0)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static AnimationClip[] LoadClips(string fbxPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .OrderBy(c => c.name)
                .ToArray();
        }

        private static AnimationClip Find(IEnumerable<AnimationClip> clips, params string[] keywords)
        {
            foreach (string kw in keywords)
            {
                var exact = clips.FirstOrDefault(c => c.name.Equals(kw, System.StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
                var contains = clips.FirstOrDefault(c => c.name.ToLower().Contains(kw.ToLower()));
                if (contains != null) return contains;
            }
            return null;
        }

        private static AnimatorState AddState(AnimatorStateMachine root, string name, Motion motion, float x)
        {
            var state = root.AddState(name, new Vector3(x, 0f, 0f));
            state.motion = motion;
            return state;
        }

        private static AnimatorCondition Greater(string param, float v) => new AnimatorCondition
        {
            mode = AnimatorConditionMode.Greater,
            parameter = param,
            threshold = v
        };

        private static void BuildPlayerController(AnimationClip[] clips)
        {
            var idle = Find(clips, "Idle");
            var walk = Find(clips, "Walk");
            var run = Find(clips, "Run", "Sprint");
            var attack = Find(clips, "Slash", "Attack", "Punch");
            var death = Find(clips, "Death", "Defeat", "Die");
            var dodge = Find(clips, "Roll", "Dodge", "Jump") ?? run;

            if (idle == null || attack == null || death == null)
            {
                Debug.LogError($"[Anim] Missing critical player clips. idle={idle?.name} attack={attack?.name} death={death?.name}");
                return;
            }

            var controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath($"{OutDir}/PlayerController.controller");
            var root = controller.layers[0].stateMachine;

            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            var locomotionTree = new BlendTree
            {
                name = "LocomotionTree",
                blendType = BlendTreeType.Simple1D,
                useAutomaticThresholds = false,
                blendParameter = "MoveSpeed",
            };
            var children = new List<ChildMotion> { new ChildMotion { motion = idle, timeScale = 1f, threshold = 0f, position = Vector2.zero } };
            if (walk != null) children.Add(new ChildMotion { motion = walk, timeScale = 1.15f, threshold = 0.45f, position = new Vector2(0.45f, 0f) });
            if (run != null) children.Add(new ChildMotion { motion = run, timeScale = 1.15f, threshold = 1f, position = new Vector2(1f, 0f) });
            locomotionTree.children = children.ToArray();
            AssetDatabase.AddObjectToAsset(locomotionTree, controller);

            var locomotionState = AddState(root, "Idle", locomotionTree, 0f);
            root.defaultState = locomotionState;

            var attackState = AddState(root, "Attack", attack, 240f);
            var deathState = AddState(root, "Death", death, 240f);

            AddTransition(locomotionState, attackState, 0.06f, triggerName: "Attack");
            AddTransition(attackState, locomotionState, 0.08f, hasExitTime: true, exitTime: 0.90f);

            if (dodge != null)
            {
                var dodgeState = AddState(root, "Dodge", dodge, 120f);
                dodgeState.speed = 1.8f;
                AddTransition(locomotionState, dodgeState, 0.04f, triggerName: "Dodge");
                AddTransition(dodgeState, locomotionState, 0.08f, hasExitTime: true, exitTime: 0.85f);
            }

            AddTransition(locomotionState, deathState, 0.06f, triggerName: "Die");
            AddTransition(attackState, deathState, 0.06f, triggerName: "Die");
        }

        private static void BuildEnemyController(AnimationClip[] clips)
        {
            var idle = Find(clips, "Idle");
            var run = Find(clips, "Run", "Walk");
            var attack = Find(clips, "Swiping", "Swipe", "Attack", "Slash", "Punch");
            var death = Find(clips, "Dying", "Death", "Defeat", "Die");

            if (idle == null || attack == null || death == null)
            {
                Debug.LogError($"[Anim] Missing critical enemy clips. idle={idle?.name} attack={attack?.name} death={death?.name}");
                return;
            }

            var controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath($"{OutDir}/EnemyController.controller");
            var root = controller.layers[0].stateMachine;

            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Telegraph", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Strike", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            var idleState = AddState(root, "Idle", idle, 0f);
            root.defaultState = idleState;
            var attackState = AddState(root, "Attack", attack, 150f);
            var deathState = AddState(root, "Death", death, 300f);

            if (run != null)
            {
                var chaseState = AddState(root, "Chase", run, 150f);
                AddTransition(idleState, chaseState, 0.10f, condition: Greater("MoveSpeed", 0.05f));
                AddTransition(chaseState, idleState, 0.12f, condition: Greater("MoveSpeed", 0.05f), invertCondition: true);
                AddTransition(chaseState, attackState, 0.06f, triggerName: "Telegraph");
                AddTransition(chaseState, deathState, 0.06f, triggerName: "Die");
            }

            AddTransition(idleState, attackState, 0.06f, triggerName: "Telegraph");
            AddTransition(attackState, attackState, 0.06f, triggerName: "Strike");
            AddTransition(attackState, idleState, 0.08f, hasExitTime: true, exitTime: 0.92f);
            AddTransition(idleState, deathState, 0.06f, triggerName: "Die");
            AddTransition(attackState, deathState, 0.06f, triggerName: "Die");
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, float duration,
            bool hasExitTime = false, float exitTime = 0f,
            AnimatorCondition condition = default, bool invertCondition = false, string triggerName = null)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = hasExitTime;
            t.exitTime = exitTime;
            t.duration = duration;
            t.hasFixedDuration = true;

            if (triggerName != null)
                t.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
            else if (condition.parameter != null)
                t.AddCondition(invertCondition ? AnimatorConditionMode.Less : AnimatorConditionMode.Greater,
                    condition.threshold, condition.parameter);
        }
    }
}