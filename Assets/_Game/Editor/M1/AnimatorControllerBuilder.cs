using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds AnimatorControllers from the animation clips embedded in the vendor FBX files.
    /// Clip mapping is by name keywords with logged fallbacks, so importing different packs stays robust.
    /// </summary>
    public static class AnimatorControllerBuilder
    {
        private const string KnightFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Knight_Male.fbx";
        private const string GoblinFbx = "Assets/_Vendors/Quaternius_UltimateAnimatedCharacters/Goblin_Male.fbx";
        private const string OutDir = "Assets/_Game/Animations";

        [MenuItem("Game/M1/3. Build Animator Controllers")]
        public static void Build()
        {
            System.IO.Directory.CreateDirectory(OutDir);

            var knightClips = LoadClips(KnightFbx);
            var goblinClips = LoadClips(GoblinFbx);

            BuildPlayerController(knightClips);
            BuildEnemyController(goblinClips);

            AssetDatabase.SaveAssets();
            Debug.Log($"[Anim] Clips knight: [{string.Join(", ", knightClips.Select(c => c.name))}]");
            Debug.Log($"[Anim] Clips goblin: [{string.Join(", ", goblinClips.Select(c => c.name))}]");
            Debug.Log("[Anim] Controllers built.");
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
            var attack = Find(clips, "Attack", "Punch");
            var death = Find(clips, "Defeat", "Death", "Die");
            var dodge = Find(clips, "Dodge", "Roll", "Jump");

            if (idle == null || attack == null || death == null)
            {
                Debug.LogError($"[Anim] Missing critical knight clips. idle={idle?.name} attack={attack?.name} death={death?.name}");
                return;
            }

            var controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath($"{OutDir}/PlayerController.controller");
            var root = controller.layers[0].stateMachine;

            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            var idleState = AddState(root, "Idle", idle, 0f);
            root.defaultState = idleState;

            var attackState = AddState(root, "Attack", attack, 0f);
            var deathState = AddState(root, "Death", death, 200f);

            // Locomotion blend tree (Idle → Walk → Run on MoveSpeed).
            var locomotionTree = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                useAutomaticThresholds = false,
                blendParameter = "MoveSpeed",
            };
            var children = new List<ChildMotion> { new ChildMotion { motion = idle, timeScale = 1f, position = Vector2.zero } };
            if (walk != null) children.Add(new ChildMotion { motion = walk, timeScale = 1f, threshold = 0.5f, position = new Vector2(0.5f, 0f) });
            if (run != null) children.Add(new ChildMotion { motion = run, timeScale = 1f, threshold = 1f, position = new Vector2(1f, 0f) });
            locomotionTree.children = children.ToArray();
            AssetDatabase.AddObjectToAsset(locomotionTree, controller);

            var locomotionState = root.AddState("Locomotion", new Vector3(300f, 0f, 0f));
            locomotionState.motion = locomotionTree;

            AddTransition(idleState, locomotionState, 0.08f, condition: Greater("MoveSpeed", 0.05f));
            AddTransition(locomotionState, idleState, 0.1f, condition: Greater("MoveSpeed", 0.05f), invertCondition: true);

            AddTransition(idleState, attackState, 0.05f, triggerName: "Attack");
            AddTransition(locomotionState, attackState, 0.05f, triggerName: "Attack");
            AddTransition(attackState, idleState, 0.05f, hasExitTime: true, exitTime: 1f);

            if (dodge != null)
            {
                var dodgeState = AddState(root, "Dodge", dodge, 100f);
                AddTransition(idleState, dodgeState, 0.02f, triggerName: "Dodge");
                AddTransition(locomotionState, dodgeState, 0.02f, triggerName: "Dodge");
                AddTransition(dodgeState, idleState, 0.02f, hasExitTime: true, exitTime: 0.95f);
            }
            else
            {
                Debug.LogWarning("[Anim] No dodge clip found — dodge has no animation state.");
            }

            AddTransition(idleState, deathState, 0.05f, triggerName: "Die");
            AddTransition(locomotionState, deathState, 0.05f, triggerName: "Die");
            AddTransition(attackState, deathState, 0.05f, triggerName: "Die");

            Debug.Log($"[Anim] Player controller built (dodge={(dodge != null ? dodge.name : "none")}).");
        }

        private static void BuildEnemyController(AnimationClip[] clips)
        {
            var idle = Find(clips, "Idle");
            var walk = Find(clips, "Walk", "Run");
            var attack = Find(clips, "Attack", "Punch");
            var death = Find(clips, "Defeat", "Death", "Die");

            if (idle == null || attack == null || death == null)
            {
                Debug.LogError($"[Anim] Missing critical goblin clips. idle={idle?.name} attack={attack?.name} death={death?.name}");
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
            var attackState = AddState(root, "Attack", attack, 100f);
            var deathState = AddState(root, "Death", death, 200f);

            if (walk != null)
            {
                var chaseState = AddState(root, "Chase", walk, 300f);
                AddTransition(idleState, chaseState, 0.1f, condition: Greater("MoveSpeed", 0.05f));
                AddTransition(chaseState, idleState, 0.1f, condition: Greater("MoveSpeed", 0.05f), invertCondition: true);
                AddTransition(chaseState, attackState, 0.05f, triggerName: "Telegraph");
                AddTransition(chaseState, deathState, 0.05f, triggerName: "Die");
            }

            AddTransition(idleState, attackState, 0.05f, triggerName: "Telegraph");
            AddTransition(attackState, attackState, 0.05f, triggerName: "Strike");
            AddTransition(attackState, idleState, 0.05f, hasExitTime: true, exitTime: 1f);
            AddTransition(idleState, deathState, 0.05f, triggerName: "Die");
            AddTransition(attackState, deathState, 0.05f, triggerName: "Die");

            Debug.Log("[Anim] Enemy controller built.");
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
